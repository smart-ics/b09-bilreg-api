---
Title: Feasibility Assessment - Penggunaan Jam Mulai Praktek Real (fs_jam_mulai_real) pada Pembentukan Payload EmrAntrianOutbound
Code: ADMISI-EMR-ANTRIAN-JAM-MULAI-REAL
Artifact: FEASIBILITY-ASSESSMENT
Version: 1.1
LastUpdated: 2026-12-01
Status: READY-FOR-PLANNING
---

# 1. Request Summary

Penilaian kelayakan terhadap permintaan perubahan (`CHANGE-REQUEST`) agar pada saat pembentukan payload antrian outbound EMR (`EmrAntrianOutbound`) untuk disimpan ke tabel `BILRG_EmrAntrianOutboundQueue`, nilai jam mulai praktek dokter (`JamJadwal`) menggunakan nilai `fs_jam_mulai_real` dari tabel master jadwal dokter (`ta_jadwal_dokter`) berdasarkan jam mulai kunci (`fs_jam_mulai`) yang dipakai pada proses registrasi Rawat Jalan (Walk-In maupun By Booking).

Perubahan ini dibatasi khusus pada pembentukan payload `EmrAntrianOutbound` di repository `b09-bilreg-api`, tanpa mengubah nilai jam mulai kunci (`fs_jam_mulai`) pada data transaksi registrasi, booking, maupun antrian internal Bilreg.

Referenced artifacts:

- ISSUE: [ADMISI-EMR-ANTRIAN-JAM-MULAI-REAL-ISSUE.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-EMR-ANTRIAN-JAM-MULAI-REAL-ISSUE.md) (`ISSUE-BILREG-EMR-ANTRIAN-JAM-MULAI-REAL-001`)
- DOMAIN: [admisi-rajal-domain.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi-rajal/admisi-rajal-domain.md)
- Related Investigation: [BOOKING-HIDOK-SCHEDULE-MISMATCH-BUG-INVESTIGATION.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/BOOKING-HIDOK-SCHEDULE-MISMATCH-BUG-INVESTIGATION.md)

## Objective

Menilai kelayakan fungsional dan operasional atas translasi `fs_jam_mulai` ke `fs_jam_mulai_real` khusus saat pembentukan `EmrAntrianOutbound`, memetakan kondisi kode saat ini, mengidentifikasi kesenjangan (gaps), pertanyaan terbuka (open questions), asumsi, risiko, serta opsi rekomendasi sebelum masuk ke tahap keputusan arsitektur dan perencanaan.

---

# 2. Current State

Fakta kondisi sistem saat ini berdasarkan artefak dan kode sumber pada branch `arf_admRajal` di `b09-bilreg-api`:

## Existing Behavior

1. **Struktur Master Jadwal Legacy (`ta_jadwal_dokter`)**:
   - Tabel `ta_jadwal_dokter` memiliki dua kolom jam: `fs_jam_mulai` (jam formal/administrasi yang digunakan sebagai kunci alokasi antrian & dimigrasikan ke `BILRG_JadwalPraktek`) dan `fs_jam_mulai_real` (jam operasional nyata dokter mulai praktek).
   - Kolom hari `fn_hari` menggunakan konvensi 1-based VB6 (`Sunday = 1` hingga `Saturday = 7`), sedangkan `System.DayOfWeek` di C# bersifat 0-based (`Sunday = 0` hingga `Saturday = 6`), sehingga pemetaannya adalah `fn_hari = (int)tglBerobat.DayOfWeek + 1`.
2. **Translasi Arah Masuk (`fs_jam_mulai_real` → `fs_jam_mulai`)**:
   - [JadwalFoDal.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Infrastructure/AdmisiContext/JadwalPraktekFeature/JadwalFoDal.cs#L25-L43) sudah menyediakan method `GetJamMulaiFromReal(string dokterId, int fnHari, string jamMulaiReal)` yang diekspos melalui [IJadwalPraktekRepo.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/JadwalPraktekFeature/IJadwalPraktekRepo.cs#L19).
   - Method tersebut hanya dipanggil oleh [BookingCreateFromHidokCommand.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/BookingFeature/UseCases/BookingCreateFromHidokCommand.cs#L76-L80) untuk menerjemahkan jam real dari HiDok menjadi jam formal (`fs_jam_mulai`) sebelum disimpan ke `booking.JamPraktek`.
   - Belum ada method kebalikannya (translasi `fs_jam_mulai` → `fs_jam_mulai_real`) pada `IJadwalFoDal` maupun `IJadwalPraktekRepo`.
3. **Pembentukan Payload `EmrAntrianOutbound` pada Proses Registrasi**:
   - **Walk-In** ([RegJalanWalkInCommand.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanWalkInCommand.cs#L365-L372)): Membentuk `AddAntrianEmrByRegCommand` dengan `JamJadwal = schedule.LegacyJadwal.JamMulai.ToString("HH:mm", CultureInfo.InvariantCulture)` lalu memanggil `_emrOutboundEnqueue.TryEnqueueAddReg(emrPayload, occurredAt)`.
   - **By Booking** ([RegJalanByBookingCmd.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanByBookingCmd.cs#L354-L361)): Membentuk `AddAntrianEmrByRegCommand` dengan `JamJadwal = booking.JamPraktek.ToString("HH:mm", CultureInfo.InvariantCulture)` lalu memanggil `_emrOutboundEnqueue.TryEnqueueAddReg(emrPayload, occurredAt)`.
   - **Ubah Kunjungan** ([RegJalanUbahKunjunganCmd.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanUbahKunjunganCmd.cs#L221-L237)): Membentuk `AddAntrianEmrByRegCommand` dengan `JamJadwal = schedule.LegacyJadwal.JamMulai.ToString("HH:mm", CultureInfo.InvariantCulture)` lalu memanggil `_emrOutboundEnqueue.EnqueueOrUpdateAddReg(emrPayload, occurredAt)`.
   - **Rawat Darurat (IGD)** ([RegDaruratCreateCmd.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegDaruratCreateCmd.cs#L301-L312)): Tidak menggunakan `EmrAntrianOutboundEnqueueService`, melainkan memanggil `_addAntrianEmrByRegService.Execute(payload)` secara langsung dengan `JamJadwal = "00:00"`.
4. **Pembentukan Payload `EmrAntrianOutbound` pada Proses Booking**:
   - [EmrAntrianOutboundEnqueueService.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/EmrAntrianOutboundFeature/EmrAntrianOutboundEnqueueService.cs#L19-L32) juga menyediakan `TryEnqueueAddBooking(AddAntrianEmrByBookingCmd cmd, DateTime createdAt)` yang dipanggil oleh `BookingCreateCmd` dan membawa field `jamJadwal` ([IAddAntrianEmrByBookingService.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/BookingFeature/IAddAntrianEmrByBookingService.cs#L11-L12)).
5. **Layanan Enqueue Outbound (`EmrAntrianOutboundEnqueueService`)**:
   - Saat ini hanya bergantung pada `IEmrAntrianOutboundQueueRepo` ([EmrAntrianOutboundEnqueueService.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/EmrAntrianOutboundFeature/EmrAntrianOutboundEnqueueService.cs#L7-L14)).
   - Langsung menserialisasi `AddAntrianEmrByRegCommand` atau `AddAntrianEmrByBookingCmd` menjadi `PayloadJson` dan menyimpannya ke tabel `BILRG_EmrAntrianOutboundQueue`.

## Existing Constraints

1. Data `fs_jam_mulai` pada tabel `BILRG_JadwalPraktek`, transaksi registrasi, booking, dan antrian internal (`ta_no_antrian_map`) **tidak boleh diubah** ke `fs_jam_mulai_real` demi menjaga kompatibilitas dengan FO Desktop dan integrasi antrian internal.
2. Tidak diperlukan perubahan skema tabel database fisik (`BILRG_EmrAntrianOutboundQueue` menyimpan payload sebagai `PayloadJson NVARCHAR(MAX)`).
3. Perubahan dibatasi hanya pada repository `b09-bilreg-api` (branch aktif `arf_admRajal`).
4. Tidak semua baris pada `ta_jadwal_dokter` dijamin memiliki nilai `fs_jam_mulai_real` yang terisi (dapat bernilai `NULL` atau string kosong), serta terdapat jadwal sintetis ketika jadwal master tidak ditemukan.

---

# 3. Gap Analysis

| ID | Severity | Gap |
|----|----------|-----|
| GAP-001 | CRITICAL | Belum tersedia mekanisme lookup pada `IJadwalFoDal` / `IJadwalPraktekRepo` untuk menerjemahkan `fs_jam_mulai` (jam kunci) menjadi `fs_jam_mulai_real` pada tabel `ta_jadwal_dokter`. |
| GAP-002 | CRITICAL | Pembentukan payload `EmrAntrianOutbound` untuk registrasi (`TryEnqueueAddReg` pada Walk-In dan By Booking, serta `EnqueueOrUpdateAddReg` pada Ubah Kunjungan) masih langsung menyimpan jam formal (`fs_jam_mulai`) tanpa melakukan translasi ke `fs_jam_mulai_real` dengan fallback. |
| GAP-003 | MAJOR | Belum ada kejelasan apakah cakupan translasi `fs_jam_mulai_real` juga berlaku untuk `TryEnqueueAddBooking` (`AddAntrianEmrByBookingCmd`) dan `EnqueueOrUpdateAddReg` (`RegJalanUbahKunjunganCmd`), atau hanya `TryEnqueueAddReg` pada registrasi baru. |
| GAP-004 | MINOR | Unit test pada `EmrAntrianOutboundEnqueueServiceTest` dan handler registrasi (`RegJalanCreateHandlerTest`, `RegJalanByBookingHandlerTest`, `RegJalanUbahKunjunganHandlerTest`) belum mencakup verifikasi translasi `fs_jam_mulai` → `fs_jam_mulai_real` serta perilaku fallback ketika `fs_jam_mulai_real` kosong. |

---

# 4. Open Questions

| ID | Question | Impact |
|----|----------|--------|
| OQ-001 | Apakah translasi `JamJadwal` ke `fs_jam_mulai_real` juga harus diterapkan pada `TryEnqueueAddBooking` (`BookingCreateCmd` / `AddAntrianEmrByBookingCmd`) dan `EnqueueOrUpdateAddReg` (`RegJalanUbahKunjunganCmd`), atau khusus `TryEnqueueAddReg` pada registrasi Walk-In dan By Booking saja? | Menentukan seluruh entry point outbound EMR yang wajib menerjemahkan `JamJadwal` agar konsisten dengan ekspektasi dashboard EMR. |
| OQ-002 | Apakah lookup `fs_jam_mulai_real` di `ta_jadwal_dokter` perlu menyertakan filter `fs_kd_layanan` (selain `fs_kd_dokter`, `fn_hari`, dan `fs_jam_mulai`), atau cukup disamakan dengan pola `GetJamMulaiFromReal` tanpa `fs_kd_layanan`? | Jika satu dokter memiliki lebih dari satu baris jadwal pada hari & `fs_jam_mulai` yang sama di layanan berbeda dengan `fs_jam_mulai_real` berbeda, ketiadaan filter `fs_kd_layanan` dapat menghasilkan `TOP 1` yang kurang presisi. |

---

# 5. Assumptions

| ID | Assumption |
|----|------------|
| ASM-001 | Format nilai kolom `fs_jam_mulai_real` pada `ta_jadwal_dokter` setelah di-`Trim()` kompatibel dengan format `"HH:mm"` yang diharapkan oleh penerima EMR25 (`POST api/Dashboard/addReg`). |
| ASM-002 | Jam mulai yang masuk ke proses pembentukan `EmrAntrianOutbound` dari alur registrasi (Walk-In maupun By Booking) selalu merepresentasikan jam formal kunci (`fs_jam_mulai`). |
| ASM-003 | Jika `fs_jam_mulai_real` bernilai `NULL`, kosong/whitespace, atau baris jadwal tidak ditemukan di `ta_jadwal_dokter` (misalnya jadwal sintetis atau saat `UseResolver = true` tanpa padanan di `ta_jadwal_dokter`), fallback menggunakan `JamJadwal` asli dari proses registrasi adalah perilaku yang diharapkan. |
| ASM-004 | Proses registrasi IGD (`RegDaruratCreateCmd`) tidak menggunakan `EmrAntrianOutboundEnqueueService` dan tetap mengirimkan `"00:00"` tanpa terpengaruh perubahan ini. |

---

# 6. Risks

| ID | Risk | Impact | Mitigation |
|----|------|--------|------------|
| RISK-001 | Kolom `fs_jam_mulai_real` di `ta_jadwal_dokter` bernilai `NULL`, string kosong, atau mengandung spasi berlebih (`CHAR` padding). | Payload outbound EMR berpotensi menerima string kosong atau format jam tidak valid yang ditolak EMR25. | Lakukan `Trim()` pada hasil query dan pastikan fallback otomatis ke `JamJadwal` asli jika hasil kosong/whitespace. |
| RISK-002 | Terdapat lebih dari satu baris di `ta_jadwal_dokter` untuk kombinasi `(fs_kd_dokter, fn_hari, fs_jam_mulai)` yang sama di layanan berbeda. | Query `SELECT TOP 1` tanpa filter layanan dapat mengambil `fs_jam_mulai_real` milik layanan lain. | Konfirmasi melalui `OQ-002` apakah filter `fs_kd_layanan` perlu disertakan (dengan fallback tanpa layanan jika diperlukan). |
| RISK-003 | Penambahan dependensi `IJadwalPraktekRepo` pada `EmrAntrianOutboundEnqueueService` (jika memilih Opsi A) dapat mematahkan kompilasi unit test existing yang meng-instantiate service secara langsung. | Test suite gagal kompilasi jika signature constructor berubah tanpa default value. | Pertimbangkan parameter opsional/nullable pada constructor atau perbarui seluruh test constructor terkait saat tahap implementasi. |
| RISK-004 | Lookup database tambahan ke `ta_jadwal_dokter` dijalankan di dalam scope transaksi registrasi (`TransHelper.NewScope()`). | Sedikit tambahan latensi I/O per registrasi (setara 1 query `SELECT TOP 1` ringan). | Query bersifat read-only sederhana ke tabel master berukuran kecil; dampaknya minimal namun tetap perlu dipastikan tidak memicu eskalasi transaksi/MSDTC jika koneksi berbeda (gunakan koneksi database yang sama seperti `JadwalFoDal`). |

---

# 7. Recommendations

Dua pendekatan alternatif untuk mengatasi `GAP-001` dan `GAP-002` (belum merupakan keputusan final):

## Option A: Translasi Terpusat di `EmrAntrianOutboundEnqueueService`

Menambahkan method lookup `GetJamMulaiReal` pada `IJadwalFoDal` / `IJadwalPraktekRepo`, lalu memanggilnya di dalam `EmrAntrianOutboundEnqueueService` tepat sebelum serialisasi payload ke `BILRG_EmrAntrianOutboundQueue`.

### Advantages

- Sepenuhnya terisolasi pada batas pembentukan `EmrAntrianOutbound` saja; handler registrasi (`RegJalanWalkInCommand`, `RegJalanByBookingCmd`, `RegJalanUbahKunjunganCmd`) tidak perlu diubah.
- Konsisten di semua jalur yang masuk ke `EmrAntrianOutboundEnqueueService` tanpa duplikasi kode lookup.
- `AddAntrianEmrByRegCommand` (dan `AddAntrianEmrByBookingCmd`) sudah membawa seluruh parameter lookup yang dibutuhkan (`DokterId`, `LayananId`, `TglBerobat`, `JamJadwal`).

### Disadvantages

- Menambahkan dependensi baru (`IJadwalPraktekRepo`) pada `EmrAntrianOutboundEnqueueService` yang sebelumnya hanya bergantung pada `IEmrAntrianOutboundQueueRepo`.
- Memerlukan pembaruan/penyesuaian pada unit test `EmrAntrianOutboundEnqueueServiceTest` (dan/atau parameter opsional di constructor).

## Option B: Translasi di Masing-Masing Handler Registrasi

Menambahkan method lookup `GetJamMulaiReal` pada `IJadwalFoDal` / `IJadwalPraktekRepo`, lalu memanggilnya secara eksplisit di masing-masing handler (`RegJalanWalkInCommand`, `RegJalanByBookingCmd`, dan bila diperlukan `RegJalanUbahKunjunganCmd`) tepat saat membentuk `new AddAntrianEmrByRegCommand(...)`.

### Advantages

- `EmrAntrianOutboundEnqueueService` tetap murni sebagai serializer + queue writer tanpa dependensi ke repository jadwal.
- Masing-masing handler sudah memiliki inject `IJadwalPraktekRepo` (`_jadwalPraktekRepo` / `_jadwalRepo`).

### Disadvantages

- Logika translasi (`fnHari` calculation + lookup + fallback) terduplikasi di beberapa handler registrasi.
- Berisiko terlupakan pada handler lain atau fitur registrasi baru di masa depan yang juga memanggil `EmrAntrianOutboundEnqueueService`.

---

# 8. Gap Closure

## GAP-001

Status: CLOSED

### Decision

Menambahkan kapabilitas lookup `fs_jam_mulai_real` dari tabel `ta_jadwal_dokter` pada `IJadwalFoDal` / `JadwalFoDal` dan mengeksposnya melalui `IJadwalPraktekRepo`, menggunakan parameter `dokterId`, `fnHari`, `jamMulai`, dan `layananId` (dengan prioritas kecocokan `fs_kd_layanan` serta fallback tanpa `fs_kd_layanan` bila tidak ditemukan, dan mengembalikan string kosong jika `fs_jam_mulai_real` null/kosong).

### Rationale

Mengikuti pola yang sudah terbukti pada `GetJamMulaiFromReal` namun dengan arah kebalikan (`fs_jam_mulai` → `fs_jam_mulai_real`) serta lebih presisi karena memanfaatkan `LayananId` yang sudah tersedia pada payload outbound EMR.

### Impact

Menambah satu method read-only baru pada `IJadwalFoDal`, `JadwalFoDal`, `IJadwalPraktekRepo`, dan `JadwalPraktekRepo` tanpa mengubah query maupun perilaku `GetJamMulaiFromReal` yang sudah ada.

### Architecture Impact

Perluasan kontrak interface internal `IJadwalFoDal` dan `IJadwalPraktekRepo` di repository `b09-bilreg-api`; tidak ada perubahan skema database maupun kontrak API eksternal.

### Resolved By

User & Analyst (`ica-analyst`)

### Resolved Date

2026-12-01

---

## GAP-002

Status: CLOSED

### Decision

Memilih **Option A**: menerapkan translasi `JamJadwal` dari jam kunci (`fs_jam_mulai`) ke `fs_jam_mulai_real` secara terpusat di dalam `EmrAntrianOutboundEnqueueService` tepat sebelum serialisasi `PayloadJson` ke `BILRG_EmrAntrianOutboundQueue`, dengan fallback ke `JamJadwal` asli apabila hasil lookup kosong/tidak ditemukan atau `TglBerobat` tidak dapat di-parse.

### Rationale

Memastikan perubahan terisolasi khusus pada pembentukan `EmrAntrianOutbound` tanpa menyentuh logika transaksi registrasi, booking, maupun antrian internal, serta menghindari duplikasi kode di 4 handler berbeda (`RegJalanWalkInCommand`, `RegJalanByBookingCmd`, `RegJalanUbahKunjunganCmd`, dan `BookingCreateCmd`).

### Impact

Seluruh jalur enqueue `EmrAntrianOutbound` secara konsisten menyimpan `fs_jam_mulai_real` (atau fallback `JamJadwal` asli) pada `PayloadJson` di tabel `BILRG_EmrAntrianOutboundQueue`, sementara data registrasi/booking/antrian tetap menggunakan `fs_jam_mulai`.

### Architecture Impact

`EmrAntrianOutboundEnqueueService` menambah dependensi ke `IJadwalPraktekRepo` (dapat dibuat opsional/nullable di constructor untuk menjaga kompatibilitas unit test existing).

### Resolved By

User & Analyst (`ica-analyst`)

### Resolved Date

2026-12-01

---

## GAP-003

Status: CLOSED

### Decision

Translasi `JamJadwal` ke `fs_jam_mulai_real` berlaku untuk **semua jalur `EmrAntrianOutbound`**: `TryEnqueueAddReg` (Walk-In & By Booking), `EnqueueOrUpdateAddReg` (Ubah Kunjungan), dan `TryEnqueueAddBooking` (Booking).

### Rationale

Hasil pengecekan `a054_emr25_api` menunjukkan baik `AddBookingCommand` maupun `AddRegCommand` sama-sama memakai kombinasi `(LayananId, DokterId, TglBerobat + JamJadwal)` untuk `LoadOrCreate` dashboard antrian EMR. Menyeragamkan seluruh jalur outbound mencegah terbentuknya dua sesi antrian terpisah di EMR antara booking dan registrasi.

### Impact

Ketiga method publik pada `EmrAntrianOutboundEnqueueService` (`TryEnqueueAddReg`, `EnqueueOrUpdateAddReg`, dan `TryEnqueueAddBooking`) akan melewati helper resolusi `fs_jam_mulai_real` yang sama sebelum serialisasi.

### Architecture Impact

Tidak menambah endpoint atau kontrak baru; seluruh pesan `AddBooking` dan `AddReg` pada `BILRG_EmrAntrianOutboundQueue` menjadi konsisten menggunakan `fs_jam_mulai_real`.

### Resolved By

User & Analyst (`ica-analyst`)

### Resolved Date

2026-12-01

---

## GAP-004

Status: CLOSED

### Decision

Menambahkan cakupan unit test pada `EmrAntrianOutboundEnqueueServiceTest` (serta memastikan seluruh test existing terkait tetap lulus) untuk memverifikasi:
1. Translasi `JamJadwal` ke `fs_jam_mulai_real` berhasil pada `TryEnqueueAddReg`, `EnqueueOrUpdateAddReg`, dan `TryEnqueueAddBooking`.
2. Fallback ke `JamJadwal` asli berjalan benar saat `fs_jam_mulai_real` kosong/null/whitespace atau repo tidak mengembalikan hasil.

### Rationale

Menjaga regresi dan memastikan perilaku translasi serta fallback terverifikasi secara otomatis tanpa ketergantungan pada database fisik.

### Impact

Penambahan test case di `Bilreg.Test` pada `EmrAntrianOutboundEnqueueServiceTest`.

### Architecture Impact

Tidak ada dampak arsitektur; hanya penambahan verifikasi pengujian unit.

### Resolved By

User & Analyst (`ica-analyst`)

### Resolved Date

2026-12-01

---

## OQ-001

Status: CLOSED

### Decision

Translasi `JamJadwal` ke `fs_jam_mulai_real` diterapkan pada **semua jalur `EmrAntrianOutbound`**: `TryEnqueueAddReg` (Walk-In & By Booking), `EnqueueOrUpdateAddReg` (Ubah Kunjungan), dan `TryEnqueueAddBooking` (Booking).

### Rationale

Menjaga konsistensi kunci sesi antrian `(LayananId, DokterId, TglBerobat + JamJadwal)` antara event booking dan event registrasi di `a054_emr25_api`.

### Impact

Menutup `GAP-003` dan menguatkan pemilihan `Option A` (terpusat di `EmrAntrianOutboundEnqueueService`).

### Architecture Impact

Seluruh tipe pesan antrian EMR (`AddBooking` dan `AddReg`) menggunakan aturan resolusi jam yang seragam.

### Resolved By

User & Analyst (`ica-analyst`)

### Resolved Date

2026-12-01

---

## OQ-002

Status: CLOSED

### Decision

Lookup ke `ta_jadwal_dokter` menggunakan filter `fs_kd_dokter`, `fn_hari`, `fs_jam_mulai`, dan `fs_kd_layanan` dengan mekanisme prioritas kecocokan `fs_kd_layanan` dan fallback tanpa `fs_kd_layanan` apabila tidak ditemukan baris yang cocok.

### Rationale

`AddAntrianEmrByRegCommand` dan `AddAntrianEmrByBookingCmd` sama-sama membawa `LayananId`. Memprioritaskan kecocokan `fs_kd_layanan` memitigasi `RISK-002` (dokter dengan >1 layanan pada hari & jam mulai yang sama), sementara fallback tanpa `fs_kd_layanan` menjaga ketahanan jika ada ketidaksesuaian kode layanan minor.

### Impact

Menutup `GAP-001` dan memitigasi `RISK-002`.

### Architecture Impact

Method lookup pada `IJadwalFoDal` dan `IJadwalPraktekRepo` menerima parameter `layananId` (opsional atau eksplisit) untuk mendukung prioritas pencocokan layanan.

### Resolved By

User & Analyst (`ica-analyst`)

### Resolved Date

2026-12-01

---

# 9. Architecture Applicability

## Decision

ARCHITECTURE-REQUIRED

## Rationale

Diperlukan definisi target arsitektur formal karena perubahan memperkenalkan:
1. Kontrak method lookup baru pada batas repository/DAL (`IJadwalPraktekRepo` & `IJadwalFoDal`) dengan aturan prioritas pencocokan layanan (`fs_kd_layanan`) dan fallback.
2. Dependensi lintas fitur baru dari `EmrAntrianOutboundEnqueueService` ke `IJadwalPraktekRepo` untuk translasi `JamJadwal` terpusat di seluruh jalur outbound (`TryEnqueueAddReg`, `EnqueueOrUpdateAddReg`, dan `TryEnqueueAddBooking`).
3. Batasan implementasi yang jelas agar transaksi registrasi/booking/antrian utama tidak terpengaruh dan kompatibilitas DI serta unit test existing tetap terjaga.

---

# 10. Planning Readiness

## Readiness Checklist

- [x] All critical gaps resolved
- [x] All required decisions recorded
- [x] All blocking open questions resolved
- [x] Architecture can be finalized or updated

## Status

READY-FOR-PLANNING

## Notes

Seluruh GAP (`GAP-001`–`GAP-004`) dan OQ (`OQ-001`–`OQ-002`) telah berstatus `CLOSED` dengan keputusan lengkap. Status artefak tetap dipertahankan `NOT-READY` sesuai batas kewenangan Analyst; siap diserahkan ke **`ica-architect`** untuk penetapan `Architecture Applicability` dan pemberian gate `READY-FOR-PLANNING`.

READY-FOR-PLANNING means that feasibility is sufficiently resolved for the Architecture skill to finalize or update the target architecture. It does not mean that architecture is complete or that the architecture step may be skipped. Planning begins only after the required architecture work is complete.

---

# 11. References

Referenced artifacts:

- ISSUE: [ADMISI-EMR-ANTRIAN-JAM-MULAI-REAL-ISSUE.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-EMR-ANTRIAN-JAM-MULAI-REAL-ISSUE.md)
- DOMAIN: [admisi-rajal-domain.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi-rajal/admisi-rajal-domain.md)
- Related Investigation: [BOOKING-HIDOK-SCHEDULE-MISMATCH-BUG-INVESTIGATION.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/BOOKING-HIDOK-SCHEDULE-MISMATCH-BUG-INVESTIGATION.md)

Referenced codebase locations:

- [RegJalanWalkInCommand.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanWalkInCommand.cs#L365-L372)
- [RegJalanByBookingCmd.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanByBookingCmd.cs#L354-L361)
- [RegJalanUbahKunjunganCmd.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanUbahKunjunganCmd.cs#L221-L237)
- [RegDaruratCreateCmd.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegDaruratCreateCmd.cs#L301-L312)
- [EmrAntrianOutboundEnqueueService.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/EmrAntrianOutboundFeature/EmrAntrianOutboundEnqueueService.cs#L1-L80)
- [IDashboardEmrAddRegService.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/IDashboardEmrAddRegService.cs#L11-L23)
- [IAddAntrianEmrByBookingService.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/BookingFeature/IAddAntrianEmrByBookingService.cs#L11-L12)
- [IJadwalPraktekRepo.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/JadwalPraktekFeature/IJadwalPraktekRepo.cs#L1-L20)
- [JadwalFoDal.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Infrastructure/AdmisiContext/JadwalPraktekFeature/JadwalFoDal.cs#L10-L44)
- [BookingCreateFromHidokCommand.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/BookingFeature/UseCases/BookingCreateFromHidokCommand.cs#L76-L82)

Referenced documents:

- [ADMISI-EMR-PREFIX-ANTRIAN-FEASIBILITY-ASSESSMENT.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-EMR-PREFIX-ANTRIAN-FEASIBILITY-ASSESSMENT.md)
