---
Title: Implementation Plan - Penggunaan Jam Mulai Praktek Real (fs_jam_mulai_real) pada Pembentukan Payload EmrAntrianOutbound
Code: ADMISI-EMR-ANTRIAN-JAM-MULAI-REAL
Artifact: IMPLEMENTATION-PLAN
Version: 1.0
LastUpdated: 2026-12-01
Status: COMPLETED
Execution Approval: APPROVED
---

# 1. Objective

Merealisasikan translasi jam mulai praktek dokter (`JamJadwal` / `jamJadwal`) dari jam mulai kunci (`fs_jam_mulai`) menjadi jam mulai praktek real (`fs_jam_mulai_real`) dari tabel `ta_jadwal_dokter` secara terpusat pada `EmrAntrianOutboundEnqueueService` untuk seluruh jalur enqueue `EmrAntrianOutbound` (`TryEnqueueAddReg`, `EnqueueOrUpdateAddReg`, dan `TryEnqueueAddBooking`), tanpa mengubah data jam mulai kunci pada transaksi registrasi, booking, maupun antrian internal Bilreg.

Referenced artifacts:

- ISSUE: [ADMISI-EMR-ANTRIAN-JAM-MULAI-REAL-ISSUE.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-EMR-ANTRIAN-JAM-MULAI-REAL-ISSUE.md)
- FEASIBILITY-ASSESSMENT: [ADMISI-EMR-ANTRIAN-JAM-MULAI-REAL-FEASIBILITY-ASSESSMENT.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-EMR-ANTRIAN-JAM-MULAI-REAL-FEASIBILITY-ASSESSMENT.md) (`Status: READY-FOR-PLANNING`)
- ARCHITECTURE: [ADMISI-EMR-ANTRIAN-JAM-MULAI-REAL-ARCHITECTURE.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-EMR-ANTRIAN-JAM-MULAI-REAL-ARCHITECTURE.md)

Architecture Applicability: ARCHITECTURE-REQUIRED

---

# 2. Planning Scope

Ruang lingkup implementasi dibatasi penuh pada repository **`b09-bilreg-api`** (branch aktif `arf_admRajal`):
1. Penambahan kontrak dan implementasi lookup `GetJamMulaiReal` pada layer Infrastructure (`IJadwalFoDal`, `JadwalFoDal`, `JadwalPraktekRepo`) dan layer Application (`IJadwalPraktekRepo`).
2. Pembaruan `EmrAntrianOutboundEnqueueService` agar menerima dependensi opsional `IJadwalPraktekRepo? jadwalPraktekRepo = null` dan menerjemahkan `JamJadwal` / `jamJadwal` ke `fs_jam_mulai_real` dengan fallback aman sebelum serialisasi `PayloadJson`.
3. Penambahan unit test pada `EmrAntrianOutboundEnqueueServiceTest` dan verifikasi kelulusan test suite `Bilreg.Test`.

Di luar cakupan: perubahan handler registrasi/booking, perubahan skema database, perubahan kontrak DTO, dan perubahan repository lain.

---

# 3. Dependencies

External dependencies:
- Tidak ada dependensi eksternal baru maupun perubahan skema database. Tabel `ta_jadwal_dokter` (kolom `fs_jam_mulai`, `fs_jam_mulai_real`, `fs_kd_dokter`, `fn_hari`, `fs_kd_layanan`) sudah tersedia.

For slice dependencies:

- `Depends On` declares implementation prerequisites.
- Dependencies reference Slice IDs only.
- Dependency satisfaction requires the referenced slice to have implementation status `IMPLEMENTED`.
- Dependency satisfaction does not require review status `GO`.
- Dependencies must represent real implementation prerequisites.

---

# 4. Progress Summary

| Phase | Implementation Status | Review Status | Progress |
|-------|-----------------------|---------------|----------|
| P1 | IMPLEMENTED | GO | 1/1 |
| P2 | IMPLEMENTED | GO | 2/2 |

---

# 5. Phases

## P1 - Data Access & Repository Lookup

Implementation Status: IMPLEMENTED
Review Status: GO

### P1-S01

Title: Tambah Lookup `GetJamMulaiReal` pada `JadwalFoDal` dan `IJadwalPraktekRepo`

Implementation Status: IMPLEMENTED
Review Status: GO

Objective:
Menambahkan method read-only `GetJamMulaiReal(string dokterId, int fnHari, string jamMulai, string layananId = "")` pada `IJadwalFoDal`, `JadwalFoDal`, `IJadwalPraktekRepo`, dan `JadwalPraktekRepo` untuk mengambil nilai `fs_jam_mulai_real` dari tabel `ta_jadwal_dokter` berdasarkan `fs_kd_dokter`, `fn_hari`, dan `fs_jam_mulai` dengan prioritas kecocokan `fs_kd_layanan` dan fallback tanpa `fs_kd_layanan` dalam satu query Dapper.

Depends On: None

Repository: b09-bilreg-api

Completion Criteria:
- `IJadwalFoDal` ([JadwalFoDal.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Infrastructure/AdmisiContext/JadwalPraktekFeature/JadwalFoDal.cs)) mendeklarasikan `string GetJamMulaiReal(string dokterId, int fnHari, string jamMulai, string layananId = "");`.
- `JadwalFoDal.GetJamMulaiReal` mengeksekusi query `SELECT TOP 1 fs_jam_mulai_real FROM ta_jadwal_dokter` dengan filter `fs_kd_dokter = @dokterId`, `fn_hari = @fnHari`, `fs_jam_mulai = @jamMulai`, `NULLIF(LTRIM(RTRIM(ISNULL(fs_jam_mulai_real, ''))), '') IS NOT NULL`, serta `ORDER BY CASE WHEN fs_kd_layanan = @layananId THEN 0 ELSE 1 END`, menggunakan Dapper `ExecuteScalar<string>` dan mengembalikan `result?.Trim() ?? string.Empty`.
- `IJadwalPraktekRepo` ([IJadwalPraktekRepo.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/JadwalPraktekFeature/IJadwalPraktekRepo.cs)) mendeklarasikan `string GetJamMulaiReal(string dokterId, int fnHari, string jamMulai, string layananId = "");`.
- `JadwalPraktekRepo` ([JadwalPraktekRepo.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Infrastructure/AdmisiContext/JadwalPraktekFeature/JadwalPraktekRepo.cs)) mendelegasikan `GetJamMulaiReal` ke `_jadwalFoDal.GetJamMulaiReal(...)`.
- Method eksisting `GetJamMulaiFromReal` tidak diubah.
- Solusi `b09-bilreg-api` berhasil di-build tanpa error.

Notes:
Pastikan menggunakan `ConnStringHelper.Get(_opt)` dan `DynamicParameters` konsisten dengan `GetJamMulaiFromReal`.

---

## P2 - Outbound Enqueue Translation & Unit Verification

Implementation Status: IMPLEMENTED
Review Status: GO

### P2-S02

Title: Terapkan Translasi `JamJadwal` ke `fs_jam_mulai_real` di `EmrAntrianOutboundEnqueueService`

Implementation Status: IMPLEMENTED
Review Status: GO

Objective:
Memperbarui `EmrAntrianOutboundEnqueueService` untuk menerima dependensi `IJadwalPraktekRepo? jadwalPraktekRepo = null` dan menerjemahkan `JamJadwal` (`AddAntrianEmrByRegCommand`) serta `jamJadwal` (`AddAntrianEmrByBookingCmd`) ke `fs_jam_mulai_real` sebelum serialisasi JSON pada `TryEnqueueAddReg`, `EnqueueOrUpdateAddReg`, dan `TryEnqueueAddBooking`, dengan fallback aman ke nilai jam asli.

Depends On: P1-S01

Repository: b09-bilreg-api

Completion Criteria:
- Constructor `EmrAntrianOutboundEnqueueService` ([EmrAntrianOutboundEnqueueService.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/EmrAntrianOutboundFeature/EmrAntrianOutboundEnqueueService.cs)) menerima `(IEmrAntrianOutboundQueueRepo queueRepo, IJadwalPraktekRepo? jadwalPraktekRepo = null)`.
- Helper private `ResolveJamJadwalReal(string dokterId, string layananId, string tglBerobat, string jamJadwal)`:
  - Mengembalikan `jamJadwal` asli jika `_jadwalPraktekRepo is null`, atau salah satu input wajib kosong/whitespace, atau `tglBerobat` gagal di-parse ke `DateOnly`.
  - Menghitung `fnHari = (int)tgl.DayOfWeek + 1` (VB6 1-based).
  - Memanggil `_jadwalPraktekRepo.GetJamMulaiReal(dokterId, fnHari, jamJadwal, layananId)`.
  - Mengembalikan hasil ter-`Trim()` jika tidak kosong/whitespace, atau fallback ke `jamJadwal` asli jika kosong.
- `TryEnqueueAddReg`, `EnqueueOrUpdateAddReg`, dan `TryEnqueueAddBooking` menserialisasi DTO hasil resolusi (`with { JamJadwal = ... }` / `with { jamJadwal = ... }`).
- Pada `TryEnqueueAddReg` dan `TryEnqueueAddBooking`, lookup hanya dipanggil setelah lolos pengecekan idempotensi `FindActiveBySource(...)`.
- Tidak ada perubahan pada handler registrasi/booking maupun registrasi DI di `InfrastructureService.cs`.
- Solusi `b09-bilreg-api` berhasil di-build tanpa error.

Notes:
Pastikan parsing `tglBerobat` mendukung `"yyyy-MM-dd"` dengan `CultureInfo.InvariantCulture`.

---

### P2-S03

Title: Tambah Unit Test Translasi `fs_jam_mulai_real` dan Verifikasi Regresi

Implementation Status: IMPLEMENTED
Review Status: GO

Objective:
Menambahkan unit test pada `EmrAntrianOutboundEnqueueServiceTest` untuk memverifikasi perilaku translasi `fs_jam_mulai_real` dan skenario fallback pada `TryEnqueueAddReg`, `EnqueueOrUpdateAddReg`, dan `TryEnqueueAddBooking`, serta memastikan seluruh test terkait lulus.

Depends On: P2-S02

Repository: b09-bilreg-api

Completion Criteria:
- [EmrAntrianOutboundEnqueueServiceTest.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Test/AdmisiContext/EmrAntrianOutboundFeature/EmrAntrianOutboundEnqueueServiceTest.cs) memiliki unit test untuk:
  1. `TryEnqueueAddReg`: ketika `GetJamMulaiReal` mengembalikan jam real (misal `"08:30"` untuk input `"08:00"`), `PayloadJson` yang disimpan (di-deserialize via `EmrAntrianOutboundPayloadBuilder.DeserializeReg`) berisi `JamJadwal == "08:30"`, dengan `fnHari` dan `layananId` yang benar.
  2. `TryEnqueueAddReg`: ketika `GetJamMulaiReal` mengembalikan string kosong/whitespace, `PayloadJson` fallback mempertahankan `JamJadwal` asli (`"08:00"`).
  3. `EnqueueOrUpdateAddReg`: `PayloadJson` yang di-update/di-insert berisi `JamJadwal` hasil translasi `fs_jam_mulai_real`.
  4. `TryEnqueueAddBooking`: ketika `GetJamMulaiReal` mengembalikan jam real, `PayloadJson` (di-deserialize via `EmrAntrianOutboundPayloadBuilder.DeserializeBooking`) berisi `jamJadwal` hasil translasi; dan fallback ke jam asli saat kosong.
  5. `TryEnqueueAddReg` / `TryEnqueueAddBooking` saat active row sudah ada tidak memanggil `GetJamMulaiReal`.
- Menjalankan `dotnet test` pada test project `Bilreg.Test` (minimal filter `EmrAntrianOutbound` dan `RegFeature`/`BookingFeature`) lulus tanpa failure.

Notes:
Unit test existing pada `RegJalanCreateHandlerTest`, `RegJalanByBookingHandlerTest`, `RegJalanUbahKunjunganHandlerTest`, dan `BookingCreateSoftDuplicateHandlerTest` harus tetap lulus tanpa error kompilasi maupun regresi.

---

# 6. Change Log

- v1.0 (2026-12-01): Initial implementation plan covering `JadwalFoDal` / `IJadwalPraktekRepo` lookup (`P1-S01`), centralized translation in `EmrAntrianOutboundEnqueueService` (`P2-S02`), and unit test verification (`P2-S03`).
