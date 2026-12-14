---
Title: Implementation Plan - Perbaikan Alokasi Antrian ta_no_antrian_map dan Normalisasi BookingId Non-Booking pada Registrasi Langsung Rawat Jalan
Code: ADMISI-RAJAL-WALKIN-DOUBLE-ANTRIAN-BUG
Artifact: IMPLEMENTATION-PLAN
Version: 1.0
LastUpdated: 2026-12-03
Status: COMPLETED
Execution Approval: APPROVED
---

# 1. Objective

Memperbaiki cacat bentrok nomor antrian (`T1`) di MyHospital Web dan terbentuknya antrian ganda berlabel `Booking` di EMR pada registrasi langsung Rawat Jalan tanpa booking (`ISSUE-BILREG-ADMISI-RAJAL-WALKIN-DOUBLE-ANTRIAN-BUG-001`).

Referenced artifacts:

- ISSUE: [ADMISI-RAJAL-WALKIN-DOUBLE-ANTRIAN-BUG-ISSUE.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-RAJAL-WALKIN-DOUBLE-ANTRIAN-BUG-ISSUE.md) (`ISSUE-BILREG-ADMISI-RAJAL-WALKIN-DOUBLE-ANTRIAN-BUG-001`)
- BUG-INVESTIGATION: [ADMISI-RAJAL-WALKIN-DOUBLE-ANTRIAN-BUG-INVESTIGATION.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-RAJAL-WALKIN-DOUBLE-ANTRIAN-BUG-INVESTIGATION.md)

Architecture Applicability: ARCHITECTURE-NOT-REQUIRED

No architectural target-state artifact was required. Implementation relies on existing technical structure. Approved feasibility decisions are authoritative for the change. The current codebase is the source of current technical truth.

---

# 2. Planning Scope

### Included

1. **`b09-bilreg-api`**:
   - Memperbaiki urutan resolusi `ta_no_antrian_map` pada `AntrianMapModel`, `AntrianMapWithRegResolver`, dan `AntrianMapWithBookingResolver` agar saat header `ta_no_antrian_map_hdr` belum terbentuk, sistem memuat detail existing dari `ta_no_antrian_map` terlebih dahulu sebelum menjalankan `SeedingMap()`, dengan tetap mempertahankan *backward compatibility* bagi seluruh pemanggil/unit test `AntrianMapModel.CreateFromJadwal` dan `CreateFromEffective`.
   - Menambahkan `.Trim()` defensif pada pencocokan `fs_kd_dokter`, `fs_kd_layanan`, dan `fs_jam_jadwal` (`"HH:mm"`) serta pengurutan berdasarkan `fn_no_antrian` di `AntrianMapRepo.ListDetil`.
   - Mengubah nilai literal `BookingId` dari `"-"` menjadi `""` (`string.Empty`) pada pengiriman payload `AddAntrianEmrByRegCommand` untuk registrasi non-booking (`RegJalanWalkInCommand`, `RegDaruratCreateCmd`, `RegJalanUbahKunjunganCmd`).
   - Penambahan/pembaruan unit test pada `Bilreg.Test`.
2. **`a054_emr25_api`** (khusus alur endpoint `AddReg`):
   - Menambahkan normalisasi defensif `BookingId` (`null` / whitespace / `"-"` → `string.Empty`, selain itu `.Trim()`) pada `AddRegHandler`, `DasboardBuilder.Add(RegBilregDto)`, dan `AddAntrianAwalWorker.Execute(AddRegCommand)` agar `EMREC_AntrianDetil.BookingID` pada Poliklinik tujuan maupun Periksa Awal (`_AWAL`) tidak pernah menyimpan nilai sentinel `"-"`.
   - Penambahan unit test pada `Emr25.Test`.

### Excluded

- Tidak ada perubahan kode pada `a005_emr2backend` (`Emr20`) maupun sistem legacy FO Desktop.
- Tidak ada perubahan skema database (zero DDL / migration).
- Tidak ada perubahan pada UI frontend (`c012_myhospital_web`).

---

# 3. Dependencies

External dependencies:

- Tidak ada dependensi eksternal baru (package, endpoint baru, atau skema DB baru).
- Seluruh slice (`P1-S01`, `P1-S02`, `P2-S03`) saling independen secara implementasi sehingga dapat dieksekusi secara paralel maupun berurutan.

For slice dependencies:

- `Depends On` declares implementation prerequisites.
- Dependencies reference Slice IDs only.
- Dependency satisfaction requires the referenced slice to have implementation status IMPLEMENTED.
- Dependency satisfaction does not require review status GO.
- Dependencies must represent real implementation prerequisites.

---

# 4. Progress Summary

Plan status values are:

- NOT-STARTED
- IN-PROGRESS
- BLOCKED
- COMPLETED

Execution Approval values are:

- PENDING
- APPROVED

Execution Approval is owned by the Architect. It is PENDING during Planning and set to APPROVED when the plan is released for execution. Execution must not begin while Execution Approval is PENDING.

COMPLETED is a plan-level status only. Set it only when every slice has implementation status IMPLEMENTED and review status GO.

Testing and test-package creation must not begin until the plan is COMPLETED. An individual slice with review status GO is not a testing entry condition.

Slice implementation status values are:

- NOT-STARTED
- IN-PROGRESS
- IMPLEMENTED
- BLOCKED

Slice review status values are:

- NOT-REVIEWED
- GO
- NO-GO

| Phase | Implementation Status | Review Status | Progress |
|---------|---------|---------|---------|
| P1 | IMPLEMENTED | GO | 2/2 |
| P2 | IMPLEMENTED | GO | 1/1 |

---

# 5. Phases

## P1 - BilregApi Queue Allocation & Outbound BookingId Fix

Implementation Status: IMPLEMENTED  
Review Status: GO

### P1-S01

Title: Fix `ta_no_antrian_map` Detail Loading Before Seeding and Defensive Key Trimming

Implementation Status: IMPLEMENTED  
Review Status: GO

Objective:
Memastikan `AntrianMapWithRegResolver` dan `AntrianMapWithBookingResolver` selalu memuat detail existing dari `ta_no_antrian_map` (`_antrianMapRepo.ListDetil(jadwal, tgl)`) sebelum melakukan `SeedingMap()` ketika header `ta_no_antrian_map_hdr` belum terbentuk, serta memastikan pencocokan kunci di `AntrianMapRepo.ListDetil` tahan terhadap spasi tepi (`Trim()`) pada `fs_kd_dokter`, `fs_kd_layanan`, dan `fs_jam_jadwal` (`"HH:mm"`).

Depends On: None

Repository: `b09-bilreg-api`

Completion Criteria:
1. `AntrianMapModel` (`src/bilreg/Bilreg.Domain/AdmisiContext/AntrianFeature/AntrianMapModel.cs`) menyediakan cara membuat header baru tanpa langsung memaksa `SeedingMap()` (misalnya parameter opsional `bool seedMap = true` pada `CreateFromJadwal` dan `CreateFromEffective`, atau factory method header-only khusus) tanpa memecahkan *backward compatibility* pemanggil dan test yang sudah ada.
2. `AntrianMapWithRegResolver` (`src/bilreg/Bilreg.Application/AdmisiContext/AntrianFeature/AntrianMapWiithRegResolver.cs`) dan `AntrianMapWithBookingResolver` (`src/bilreg/Bilreg.Application/AdmisiContext/AntrianFeature/AntrianMapWithBookingResolver.cs`):
   - Ketika `_antrianMapRepo.Find(jadwal, tgl)` mengembalikan `None`, header baru dibuat tanpa *seeding* awal → `_antrianMapRepo.ListDetil(jadwal, tgl)` dipanggil dan di-`AttachDetil(...)` jika ada data → `SeedingMap()` hanya dipanggil apabila `antrianMap.ListMap` masih kosong.
   - Ketika `Find` mengembalikan `Some` namun `ListMap` kosong, fallback `ListDetil` → `SeedingMap()` tetap berjalan konsisten.
3. `AntrianMapRepo.ListDetil` (`src/bilreg/Bilreg.Infrastructure/AdmisiContext/AntrianFeature/AntrianMapRepo.cs`) melakukan perbandingan dengan `.Trim()` pada `fs_kd_dokter`, `fs_kd_layanan`, dan `fs_jam_jadwal` terhadap `"HH:mm"` serta mengurutkan hasil dengan `.OrderBy(x => x.fn_no_antrian)`.
4. Unit test pada `Bilreg.Test/AdmisiContext/AntrianFeature/` (`AntrianMapWithRegResolverTest`, `AntrianMapWithBookingResolverTest`, dan `AntrianMapRepoTest`) memverifikasi:
   - Saat header belum ada (`Find` → `None`) tetapi `ListDetil` mengembalikan slot 1..4 terpakai dari FO, resolver mengalokasikan nomor `5` dan tidak menimpa slot 1..4.
   - Saat header maupun `ListDetil` sama-sama kosong, `SeedingMap()` tetap berjalan dan mengalokasikan nomor `1`.
   - Data `ListDetil` dengan spasi tepi pada dokter/layanan/jam tetap cocok dan terurut.
5. Seluruh unit test existing di `Bilreg.Test` (termasuk `AntrianMapModelTest` dan `AntrianMapEffectiveTest`) lulus tanpa regresi.

Notes:
- Jangan mengubah perilaku default `CreateFromJadwal(jadwal, tgl)` / `CreateFromEffective(effective, tgl)` saat dipanggil tanpa argumen tambahan karena digunakan oleh 15+ unit test existing yang mengharapkan map ter-seed.
- Format `fs_jam_jadwal` terkonfirmasi selalu `"HH:mm"` (OQ-001 CLOSED).

Implementation Notes:
- Menambahkan parameter opsional `bool seedMap = true` pada `AntrianMapModel.CreateFromJadwal` dan `AntrianMapModel.CreateFromEffective` sehingga *default behavior* pemanggil/test lama tetap melakukan `SeedingMap()`, sementara resolver dapat membuat header kosong (`seedMap: false`).
- Memperbarui `AntrianMapWithRegResolver` dan `AntrianMapWithBookingResolver` untuk membuat header dengan `seedMap: false` saat `Find(jadwal, tgl)` mengembalikan `None`, lalu memuat detail existing via `_antrianMapRepo.ListDetil(jadwal, tgl)` dan memanggil `AttachDetil(...)` jika ada data sebelum `SeedingMap()` dipanggil sebagai fallback.
- Memperbarui `AntrianMapRepo.ListDetil` untuk melakukan pencocokan null-safe dengan `.Trim()` pada `fs_kd_dokter`, `fs_kd_layanan`, dan `fs_jam_jadwal` terhadap `"HH:mm"`, serta mengurutkan hasil dengan `.OrderBy(x => x.fn_no_antrian)`.
- Menambahkan unit test pada `AntrianMapWithRegResolverTest`, `AntrianMapWithBookingResolverTest`, dan `AntrianMapRepoTest`.
- Verifikasi unit test (`Bilreg.Test`):
  - `AntrianMapWithRegResolverTest`, `AntrianMapWithBookingResolverTest`, `AntrianMapRepoTest`, `AntrianMapModelTest`, `AntrianMapEffectiveTest`: **64 passed, 0 failed, 0 skipped**.
  - Seluruh unit test `AdmisiContext.AntrianFeature` (mengecualikan `DalTest`, `Category=AdmissionQueueRealSql`, dan `AdmissionQueueApiContractTest` yang pre-existing fail): **369 passed, 0 failed, 0 skipped**.

Changed Files:
- `src/bilreg/Bilreg.Domain/AdmisiContext/AntrianFeature/AntrianMapModel.cs`
- `src/bilreg/Bilreg.Application/AdmisiContext/AntrianFeature/AntrianMapWiithRegResolver.cs`
- `src/bilreg/Bilreg.Application/AdmisiContext/AntrianFeature/AntrianMapWithBookingResolver.cs`
- `src/bilreg/Bilreg.Infrastructure/AdmisiContext/AntrianFeature/AntrianMapRepo.cs`
- `src/bilreg/Bilreg.Test/AdmisiContext/AntrianFeature/AntrianMapWithRegResolverTest.cs`
- `src/bilreg/Bilreg.Test/AdmisiContext/AntrianFeature/AntrianMapWithBookingResolverTest.cs`
- `src/bilreg/Bilreg.Test/AdmisiContext/AntrianFeature/AntrianMapRepoTest.cs`

---

### P1-S02

Title: Send Empty `BookingId` Instead of `"-"` for Non-Booking EMR Outbound Payloads

Implementation Status: IMPLEMENTED  
Review Status: GO

Objective:
Menghilangkan pengiriman nilai sentinel `"-"` pada properti `BookingId` di `AddAntrianEmrByRegCommand` untuk seluruh use case registrasi non-booking di `b09-bilreg-api`, menggantinya dengan `string.Empty` (`""`).

Depends On: None

Repository: `b09-bilreg-api`

Completion Criteria:
1. `RegJalanWalkInCommand` (`src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanWalkInCommand.cs`) mengisi `BookingId` dengan `string.Empty` (bukan `"-"`) saat membuat `AddAntrianEmrByRegCommand`.
2. `RegDaruratCreateCmd` (`src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegDaruratCreateCmd.cs`) mengisi `BookingId` dengan `string.Empty` (bukan `"-"`) saat membuat `AddAntrianEmrByRegCommand`.
3. `RegJalanUbahKunjunganCmd` (`src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanUbahKunjunganCmd.cs`) mengisi `BookingId` dengan `string.Empty` (bukan `"-"`) saat membuat `AddAntrianEmrByRegCommand`.
4. Unit test terkait (`RegJalanCreateHandlerTest`, `RegDaruratCreateHandlerTest`, `RegJalanUbahKunjunganHandlerTest`) diperbarui/ditambahkan assertion untuk memverifikasi `BookingId == ""` (bukan `"-"`) pada payload EMR dan seluruh test lulus.

Notes:
- Tidak mengubah `RegJalanByBookingCmd` karena use case tersebut memang membawa `BookingId` valid dari entitas booking.

Implementation Notes:
- Mengubah argumen `BookingId` pada konstruksi `AddAntrianEmrByRegCommand` dari `"-"` menjadi `string.Empty` pada `RegJalanWalkInCommand`, `RegDaruratCreateCmd`, dan `RegJalanUbahKunjunganCmd`.
- Membiarkan `RegJalanByBookingCmd` tidak tersentuh.
- Memperbarui/menambahkan unit test pada `RegJalanCreateHandlerTest`, `RegDaruratCreateHandlerTest`, dan `RegJalanUbahKunjunganHandlerTest` untuk memverifikasi `BookingId` bernilai `""` (`string.Empty`) pada payload EMR outbound.
- Verifikasi unit test (`Bilreg.Test`, filter `RegJalanCreateHandlerTest | RegDaruratCreateHandlerTest | RegJalanUbahKunjunganHandlerTest`): **27 passed, 0 failed, 0 skipped**.

Changed Files:
- `src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanWalkInCommand.cs`
- `src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegDaruratCreateCmd.cs`
- `src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanUbahKunjunganCmd.cs`
- `src/bilreg/Bilreg.Test/AdmisiContext/RegFeature/RegJalanCreateHandlerTest.cs`
- `src/bilreg/Bilreg.Test/AdmisiContext/RegFeature/RegDaruratCreateHandlerTest.cs`
- `src/bilreg/Bilreg.Test/AdmisiContext/RegFeature/RegJalanUbahKunjunganHandlerTest.cs`

---

## P2 - Emr25 Defensive `BookingId` Normalization on `AddReg`

Implementation Status: IMPLEMENTED  
Review Status: GO

### P2-S03

Title: Normalize Sentinel `BookingId` (`"-"` to `""`) in Emr25 `AddReg` Flow

Implementation Status: IMPLEMENTED  
Review Status: GO

Objective:
Menerapkan normalisasi defensif terhadap nilai `BookingId` pada endpoint `AddReg` di `a054_emr25_api` sehingga nilai `null`, kosong/whitespace, atau sentinel `"-"` selalu disimpan sebagai `string.Empty` (`""`) ke `EMREC_AntrianDetil` baik untuk antrian poliklinik tujuan maupun antrian Periksa Awal (`_AWAL`), sementara `BookingId` valid tetap dipertahankan.

Depends On: None

Repository: `a054_emr25_api`

Completion Criteria:
1. `AddRegHandler` (`Emr25.Application/DashboardContext/DashboardAgg/UseCases/AddRegCommand.cs`) menormalisasi `request.BookingId`: jika `string.IsNullOrWhiteSpace(...) || trimmed == "-"` → `string.Empty`, selain itu nilai hasil `.Trim()`.
2. `DasboardBuilder.Add(RegBilregDto)` (`Emr25.Application/DashboardContext/DashboardAgg/Workers/DasboardBuilder.cs`) juga menormalisasi `reg.BookingId` secara defensif sebelum mengisi `DashboardPasienModel.BookingId`, sehingga setiap pemanggil `Add(RegBilregDto)` dijamin tidak pernah menulis `"-"` ke `EMREC_AntrianDetil`.
3. `AddAntrianAwalWorker.Execute(AddRegCommand)` (`Emr25.Application/DashboardContext/DashboardAgg/Workers/AddAntrianAwalWorker.cs`) menormalisasi `req.BookingId` secara konsisten untuk entri layanan `_AWAL`.
4. Unit test pada `Emr25.Test/DashboardContext/` (`DashboardBuilderIdempotencyTest`, `AddAntrianAwalWorkerTest`, dan/atau test `AddRegHandler`) memverifikasi:
   - Input `BookingId = "-"` menghasilkan `BookingId == ""` pada entri Poli dan entri `_AWAL`.
   - Input `BookingId = " "` atau `null` menghasilkan `BookingId == ""`.
   - Input `BookingId = "BO0163332A"` tetap tersimpan sebagai `"BO0163332A"` dan pencocokan booking → registrasi tetap berjalan normal.
5. Seluruh unit test di `Emr25.Test` lulus tanpa regresi.

Notes:
- Lingkup pada `a054_emr25_api` terbatas hanya pada alur `AddReg` (tidak menyentuh `AddBooking` maupun endpoint lain).

Implementation Notes:
- Menambahkan helper `RegBilregDto.NormalizeBookingId(string? bookingId)` di `Emr25.Application/DashboardContext/DashboardAgg/UseCases/AddRegCommand.cs` untuk menormalisasi `null`, whitespace, atau `"-"` menjadi `string.Empty` dan melakukan `.Trim()` untuk nilai selain itu.
- Memperbarui `AddRegHandler.Handle` untuk menormalisasi `request.BookingId` menggunakan `RegBilregDto.NormalizeBookingId` saat membangun `RegBilregDto`.
- Memperbarui `DasboardBuilder.Add(RegBilregDto)` di `Emr25.Application/DashboardContext/DashboardAgg/Workers/DasboardBuilder.cs` untuk menormalisasi `reg.BookingId` secara defensif sebelum mengisi `DashboardPasienModel.BookingId`, mengevaluasi `isValidBooking`, dan mencocokkan `BookingId` pada `ListPasien`.
- Memperbarui `AddAntrianAwalWorker.Execute(AddRegCommand)` di `Emr25.Application/DashboardContext/DashboardAgg/Workers/AddAntrianAwalWorker.cs` untuk menormalisasi `req.BookingId` secara konsisten pada entri layanan `_AWAL`.
- Menambahkan unit test `Emr25.Test/DashboardContext/AddRegBookingIdNormalizationTest.cs` yang memverifikasi normalisasi `"-"` / `" "` / `""` / `null` → `""`, preservasi `"BO0163332A"`, dan pencocokan booking → registrasi pada Poli dan `_AWAL`.
- Verifikasi unit test (`Emr25.Test`):
  - `AddRegBookingIdNormalizationTest`: **17 passed, 0 failed, 0 skipped**.
  - Seluruh unit test `DashboardContext`: **93 passed, 0 failed, 0 skipped**.
  - Seluruh suite `Emr25.Test`: **574 passed, 1 failed, 0 skipped** (1 kegagalan pada `EnrichChartsCommandTest.T06_EnrichCharts_DispatchesGetChartQueriesInParallel` merupakan test sensitif timing `< 320ms` yang sudah gagal pada baseline sebelum perubahan dan **1 passed, 0 failed** saat dijalankan terisolasi).

Changed Files:
- `Emr25.Application/DashboardContext/DashboardAgg/UseCases/AddRegCommand.cs`
- `Emr25.Application/DashboardContext/DashboardAgg/Workers/DasboardBuilder.cs`
- `Emr25.Application/DashboardContext/DashboardAgg/Workers/AddAntrianAwalWorker.cs`
- `Emr25.Test/DashboardContext/AddRegBookingIdNormalizationTest.cs`

---

# 6. Change Log

- **1.0 (2026-12-03)**: Penyusunan awal IMPLEMENTATION-PLAN berdasarkan `ISSUE-BILREG-ADMISI-RAJAL-WALKIN-DOUBLE-ANTRIAN-BUG-001` dan `ADMISI-RAJAL-WALKIN-DOUBLE-ANTRIAN-BUG-INVESTIGATION.md` (seluruh OQ CLOSED, Architecture Applicability: `ARCHITECTURE-NOT-REQUIRED`).
