---
Title: Target Architecture - Penggunaan Jam Mulai Praktek Real (fs_jam_mulai_real) pada Pembentukan Payload EmrAntrianOutbound
Code: ADMISI-EMR-ANTRIAN-JAM-MULAI-REAL
Artifact: ARCHITECTURE
Version: 1.0
LastUpdated: 2026-12-01
---

# 1. Overview

Arsitektur ini mendefinisikan realisasi teknis dari permintaan perubahan (`ISSUE-BILREG-EMR-ANTRIAN-JAM-MULAI-REAL-001`) agar khusus pada saat pembentukan payload antrian outbound EMR (`EmrAntrianOutbound`) untuk disimpan ke tabel `BILRG_EmrAntrianOutboundQueue`, nilai `JamJadwal` diterjemahkan dari jam mulai kunci (`fs_jam_mulai`) menjadi jam mulai praktek real (`fs_jam_mulai_real`) yang bersumber dari tabel master jadwal legacy `ta_jadwal_dokter`.

Translasi dilakukan secara terpusat di dalam `EmrAntrianOutboundEnqueueService` untuk seluruh jalur enqueue outbound (`TryEnqueueAddReg`, `EnqueueOrUpdateAddReg`, dan `TryEnqueueAddBooking`), tanpa mengubah nilai jam mulai kunci pada transaksi registrasi, booking, maupun antrian internal Bilreg.

Referenced ISSUE: [ADMISI-EMR-ANTRIAN-JAM-MULAI-REAL-ISSUE.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-EMR-ANTRIAN-JAM-MULAI-REAL-ISSUE.md)

# 2. Architectural Basis

## Business Context

- DOMAIN: [admisi-rajal-domain.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi-rajal/admisi-rajal-domain.md)
- ISSUE: [ADMISI-EMR-ANTRIAN-JAM-MULAI-REAL-ISSUE.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-EMR-ANTRIAN-JAM-MULAI-REAL-ISSUE.md)

## Analysis Input

- FEASIBILITY-ASSESSMENT: [ADMISI-EMR-ANTRIAN-JAM-MULAI-REAL-FEASIBILITY-ASSESSMENT.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-EMR-ANTRIAN-JAM-MULAI-REAL-FEASIBILITY-ASSESSMENT.md) (`Version: 1.1`, `Status: READY-FOR-PLANNING`)

Keputusan analisis yang direalisasikan:
- **GAP-001 & OQ-002**: Penambahan lookup `fs_jam_mulai_real` pada `ta_jadwal_dokter` dengan parameter `dokterId`, `fnHari`, `jamMulai`, dan `layananId` (prioritas kecocokan `fs_kd_layanan` dengan fallback tanpa `fs_kd_layanan`).
- **GAP-002**: Penerapan **Option A** — translasi terpusat di `EmrAntrianOutboundEnqueueService` tepat sebelum serialisasi `PayloadJson`, dengan fallback ke `JamJadwal` asli bila tidak ditemukan/kosong.
- **GAP-003 & OQ-001**: Cakupan berlaku untuk semua jalur enqueue `EmrAntrianOutbound`: `TryEnqueueAddReg`, `EnqueueOrUpdateAddReg`, dan `TryEnqueueAddBooking`.
- **GAP-004**: Penambahan unit test di `EmrAntrianOutboundEnqueueServiceTest` untuk skenario translasi berhasil dan fallback.

# 3. Scope

## Included

1. Penambahan kontrak dan implementasi lookup `GetJamMulaiReal(string dokterId, int fnHari, string jamMulai, string layananId = "")` pada `IJadwalFoDal`, `JadwalFoDal`, `IJadwalPraktekRepo`, dan `JadwalPraktekRepo` di `b09-bilreg-api`.
2. Pembaruan `EmrAntrianOutboundEnqueueService` untuk menerima dependensi `IJadwalPraktekRepo` dan menerjemahkan `JamJadwal` (`AddAntrianEmrByRegCommand`) serta `jamJadwal` (`AddAntrianEmrByBookingCmd`) ke `fs_jam_mulai_real` sebelum serialisasi JSON pada `TryEnqueueAddReg`, `EnqueueOrUpdateAddReg`, dan `TryEnqueueAddBooking`.
3. Penambahan dan pembaruan unit test pada `Bilreg.Test` (`EmrAntrianOutboundEnqueueServiceTest`).

## Excluded

1. Modifikasi handler registrasi maupun booking (`RegJalanWalkInCommand`, `RegJalanByBookingCmd`, `RegJalanUbahKunjunganCmd`, `BookingCreateCmd`, `BookingCreateFromHidokCommand`, `RegDaruratCreateCmd`).
2. Modifikasi nilai jam pada tabel `BILRG_JadwalPraktek`, tabel transaksi registrasi, booking, dan antrian internal (`ta_no_antrian_map`).
3. Modifikasi kontrak DTO (`AddAntrianEmrByRegCommand`, `AddAntrianEmrByBookingCmd`), serialisasi JSON (`EmrAntrianOutboundPayloadBuilder`), maupun background processor (`EmrAntrianOutboundProcessor`).
4. Modifikasi skema database fisik atau perubahan pada repository lain di luar `b09-bilreg-api` (termasuk `a054_emr25_api`).

# 4. Technical Decisions

1. **Lookup Query pada `JadwalFoDal.GetJamMulaiReal`**:
   - Menggunakan Dapper (`ExecuteScalar<string>`) pada koneksi `DatabaseOptions` yang sama dengan `JadwalFoDal.GetJamMulaiFromReal`.
   - Query ke `ta_jadwal_dokter` memfilter `fs_kd_dokter = @dokterId AND fn_hari = @fnHari AND fs_jam_mulai = @jamMulai` serta memfilter hanya baris dengan `fs_jam_mulai_real` yang tidak kosong (`NULLIF(LTRIM(RTRIM(ISNULL(fs_jam_mulai_real, ''))), '') IS NOT NULL`).
   - Prioritas kecocokan layanan diterapkan dalam satu query tunggal menggunakan `ORDER BY CASE WHEN fs_kd_layanan = @layananId THEN 0 ELSE 1 END` dengan `SELECT TOP 1 fs_jam_mulai_real`. Dengan demikian, bila ada baris dengan `fs_kd_layanan` cocok maka baris tersebut terpilih pertama; bila tidak cocok (atau `@layananId` kosong), baris lain untuk dokter, hari, dan `fs_jam_mulai` yang sama otomatis menjadi fallback dalam 1 round-trip database.
   - Hasil query di-`Trim()` dan dikembalikan sebagai `string.Empty` bila `null` atau tidak ditemukan.

2. **Resolusi Terpusat di `EmrAntrianOutboundEnqueueService`**:
   - Constructor diperbarui menjadi:
     `public EmrAntrianOutboundEnqueueService(IEmrAntrianOutboundQueueRepo queueRepo, IJadwalPraktekRepo? jadwalPraktekRepo = null)`
   - Registrasi DI existing (`.AddScoped<EmrAntrianOutboundEnqueueService>()` di `InfrastructureService.cs`) otomatis meng-inject `IJadwalPraktekRepo` saat runtime tanpa perubahan konfigurasi DI, sementara unit test existing yang hanya mengoper `IEmrAntrianOutboundQueueRepo` tetap kompatibel.
   - Menambahkan helper private `ResolveJamJadwalReal(string dokterId, string layananId, string tglBerobat, string jamJadwal)`:
     - Jika `_jadwalPraktekRepo is null`, atau `dokterId` / `tglBerobat` / `jamJadwal` kosong/whitespace → kembalikan `jamJadwal` asli.
     - Parse `tglBerobat` dengan `DateOnly.TryParseExact(tglBerobat, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var tgl)` (fallback `DateOnly.TryParse`). Jika gagal parse → kembalikan `jamJadwal` asli.
     - Hitung `fnHari = (int)tgl.DayOfWeek + 1` (konvensi 1-based VB6 `ta_jadwal_dokter`).
     - Panggil `_jadwalPraktekRepo.GetJamMulaiReal(dokterId, fnHari, jamJadwal, layananId)`.
     - Jika hasilnya tidak kosong/whitespace → kembalikan hasil yang sudah di-`Trim()`; selain itu fallback kembalikan `jamJadwal` asli.
   - Sebelum `SerializeReg` / `SerializeBooking`:
     - Pada `TryEnqueueAddReg` dan `EnqueueOrUpdateAddReg`: `var resolvedCmd = cmd with { JamJadwal = ResolveJamJadwalReal(cmd.DokterId, cmd.LayananId, cmd.TglBerobat, cmd.JamJadwal) };`
     - Pada `TryEnqueueAddBooking`: `var resolvedCmd = cmd with { jamJadwal = ResolveJamJadwalReal(cmd.DokterId, cmd.LayananId, cmd.TglBerobat, cmd.jamJadwal) };`
   - Pada `TryEnqueueAddReg` dan `TryEnqueueAddBooking`, lookup dilakukan setelah pengecekan idempotensi `FindActiveBySource(...)` agar tidak menjalankan query database yang tidak perlu bila antrian aktif sudah ada.

# 5. Component Responsibilities

| Component | Responsibility |
|-----------|---------------|
| `IJadwalFoDal` / `JadwalFoDal` (`Bilreg.Infrastructure`) | Mengeksekusi query read-only ke `ta_jadwal_dokter` untuk mencari `fs_jam_mulai_real` berdasarkan `dokterId`, `fnHari`, `jamMulai`, dan prioritas `layananId`. |
| `IJadwalPraktekRepo` / `JadwalPraktekRepo` (`Bilreg.Application` / `Bilreg.Infrastructure`) | Mengekspos kontrak `GetJamMulaiReal` pada layer Application dan mendelegasikannya ke `IJadwalFoDal`. |
| `EmrAntrianOutboundEnqueueService` (`Bilreg.Application`) | Menerjemahkan `JamJadwal` / `jamJadwal` ke `fs_jam_mulai_real` (dengan fallback ke jam asli) sebelum menserialisasi payload dan menyimpannya ke `IEmrAntrianOutboundQueueRepo`. |
| `EmrAntrianOutboundPayloadBuilder` (`Bilreg.Application`) | Tidak berubah; menserialisasi DTO `AddAntrianEmrByRegCommand` dan `AddAntrianEmrByBookingCmd` yang sudah ter-resolve menjadi JSON. |
| `EmrAntrianOutboundEnqueueServiceTest` (`Bilreg.Test`) | Memverifikasi perilaku translasi `fs_jam_mulai_real` dan fallback untuk `TryEnqueueAddReg`, `EnqueueOrUpdateAddReg`, dan `TryEnqueueAddBooking`. |

# 6. Integration Design

| Source | Target | Purpose |
|--------|--------|---------|
| `RegJalanWalkInCommand` / `RegJalanByBookingCmd` | `EmrAntrianOutboundEnqueueService.TryEnqueueAddReg` | Mengirim DTO registrasi dengan jam kunci (`fs_jam_mulai`) untuk ditranslasikan dan di-enqueue ke outbox EMR. |
| `RegJalanUbahKunjunganCmd` | `EmrAntrianOutboundEnqueueService.EnqueueOrUpdateAddReg` | Mengirim DTO registrasi hasil ubah kunjungan dengan jam kunci (`fs_jam_mulai`) untuk ditranslasikan dan di-enqueue/diperbarui pada outbox EMR. |
| `BookingCreateCmd` | `EmrAntrianOutboundEnqueueService.TryEnqueueAddBooking` | Mengirim DTO booking dengan jam kunci (`fs_jam_mulai`) untuk ditranslasikan dan di-enqueue ke outbox EMR. |
| `EmrAntrianOutboundEnqueueService` | `IJadwalPraktekRepo.GetJamMulaiReal` | Menerjemahkan jam kunci (`fs_jam_mulai`) ke jam real (`fs_jam_mulai_real`) berdasarkan `(DokterId, fnHari, JamJadwal, LayananId)`. |
| `JadwalPraktekRepo` | `IJadwalFoDal.GetJamMulaiReal` | Mendelegasikan pembacaan `fs_jam_mulai_real` dari tabel `ta_jadwal_dokter`. |
| `EmrAntrianOutboundEnqueueService` | `IEmrAntrianOutboundQueueRepo.SaveChanges` | Menyimpan record outbox dengan `PayloadJson` yang telah memuat `JamJadwal` ter-resolve ke `BILRG_EmrAntrianOutboundQueue`. |

# 7. Data Ownership

| Data | Owner |
|------|-------|
| Master jam formal (`fs_jam_mulai`) & jam real (`fs_jam_mulai_real`) | Legacy FO table `ta_jadwal_dokter` (dibaca read-only oleh `JadwalFoDal`). |
| Jadwal praktek kunci registrasi & antrian internal | Admisi Context (`BILRG_JadwalPraktek`, `RegModel`, `BookingModel`, `AntrianModel`) — tetap menyimpan `fs_jam_mulai`. |
| Payload antrian outbound EMR (`PayloadJson`) | `EmrAntrianOutboundFeature` (`BILRG_EmrAntrianOutboundQueue`) — menyimpan `JamJadwal` hasil translasi `fs_jam_mulai_real` (atau fallback). |

# 8. Database Design

## New Tables

| Table | Purpose |
|-------|---------|
| *(None)* | Tidak ada tabel baru yang diperlukan. |

## Modified Tables

| Table | Change |
|-------|--------|
| *(None)* | Tidak ada modifikasi kolom/DDL pada `ta_jadwal_dokter` maupun `BILRG_EmrAntrianOutboundQueue`. |

## Relationships

Tidak ada perubahan relasi antar-tabel. `JadwalFoDal` hanya menambahkan akses baca (read-only) terhadap kolom eksisting `fs_jam_mulai_real` pada tabel `ta_jadwal_dokter`.

## Migration Considerations

- Tidak ada migrasi skema database maupun backfill data outbox historis yang diperlukan.
- Perubahan bersifat backward-compatible penuh untuk record `BILRG_EmrAntrianOutboundQueue` yang sudah ada maupun yang baru dibuat.

# 9. Cross-Cutting Concerns

- **Performance**: Lookup `GetJamMulaiReal` dieksekusi dalam 1 query `SELECT TOP 1` ringan ke tabel master `ta_jadwal_dokter` dan hanya dijalankan setelah lolos pengecekan idempotensi `FindActiveBySource` pada `TryEnqueueAddReg` / `TryEnqueueAddBooking`.
- **Transaction Safety**: Query dijalankan menggunakan koneksi database yang sama (`ConnStringHelper.Get(_opt)`) dengan transaksi registrasi/booking di dalam `TransHelper.NewScope()` sehingga tidak memicu eskalasi transaksi lintas koneksi yang berbeda.
- **Resilience / Fallback**: Bila `fs_jam_mulai_real` kosong, `NULL`, baris jadwal tidak ditemukan (jadwal sintetis), atau `TglBerobat` tidak valid, sistem secara aman fallback ke nilai `JamJadwal` asli tanpa melempar exception yang menggagalkan transaksi registrasi/booking.

# 10. Implementation Constraints

- Hanya memodifikasi repository `b09-bilreg-api` pada branch kerja aktif `arf_admRajal`.
- Wajib menggunakan Dapper dan `ConnStringHelper.Get(_opt)` pada `JadwalFoDal` mengikuti pola eksisting `GetJamMulaiFromReal`.
- Tidak mengubah signature maupun perilaku method `GetJamMulaiFromReal` yang digunakan oleh `BookingCreateFromHidokCommand`.
- Tidak mengubah handler registrasi/booking maupun data `JamMulai`/`JamPraktek` yang tersimpan pada transaksi registrasi, booking, dan antrian internal.
- Constructor `EmrAntrianOutboundEnqueueService` wajib menjaga kompatibilitas dengan unit test existing (parameter `IJadwalPraktekRepo? jadwalPraktekRepo = null`) sekaligus otomatis ter-inject oleh ASP.NET Core DI container di runtime.
- Konversi hari ke `fn_hari` wajib menggunakan formula VB6 1-based: `(int)tgl.DayOfWeek + 1`.

# 11. Acceptance Conditions

1. `IJadwalFoDal`, `JadwalFoDal`, `IJadwalPraktekRepo`, dan `JadwalPraktekRepo` menyediakan `GetJamMulaiReal(string dokterId, int fnHari, string jamMulai, string layananId = "")` yang memprioritaskan kecocokan `fs_kd_layanan` dengan fallback tanpa `fs_kd_layanan`, dan mengembalikan hasil ter-`Trim()` (atau `string.Empty` bila kosong/tidak ditemukan).
2. `EmrAntrianOutboundEnqueueService` menerjemahkan `JamJadwal` ke `fs_jam_mulai_real` sebelum serialisasi pada `TryEnqueueAddReg`, `EnqueueOrUpdateAddReg`, dan `TryEnqueueAddBooking`.
3. Ketika `fs_jam_mulai_real` kosong/null/tidak ditemukan atau `IJadwalPraktekRepo` tidak tersedia, `EmrAntrianOutboundEnqueueService` fallback ke nilai `JamJadwal` asli tanpa error.
4. Tidak ada perubahan pada data registrasi, booking, maupun antrian internal (tetap menyimpan `fs_jam_mulai`).
5. Seluruh unit test existing dan unit test baru pada `Bilreg.Test` lulus (`dotnet test`).
