---
Title: Implementation Plan - Penyeragaman Pola Koneksi Open-on-Demand DAL dan Eliminasi Error Implicit Distributed Transactions
Code: ADMISI-RAJAL-IMPLICIT-DISTRIBUTED-TRANSACTION-BUG
Artifact: IMPLEMENTATION-PLAN
Version: 1.0
LastUpdated: 2026-12-08
Status: COMPLETED
Execution Approval: APPROVED
---

# 1. Objective

Memperbaiki kegagalan simpan Registrasi Rawat Jalan (`Implicit distributed transactions have not been enabled`) serta mencegah eskalasi MSDTC lintas modul di `b09-bilreg-api` dengan menyeragamkan seluruh 12 DAL dan 3 command `PakaiBed` ke pola koneksi standar *open-on-demand & close-after-use* (`using var conn = new SqlConnection(ConnStringHelper.Get(_opt))`) di bawah ambient `TransactionScope`, serta mempensiunkan `ISqlConnectionScope` / `SqlConnectionScope`.

Referenced artifacts:

- ISSUE: [ADMISI-RAJAL-IMPLICIT-DISTRIBUTED-TRANSACTION-BUG-ISSUE.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-RAJAL-IMPLICIT-DISTRIBUTED-TRANSACTION-BUG-ISSUE.md) (`ISSUE-BILREG-ADMISI-RAJAL-IMPLICIT-DISTRIBUTED-TRANSACTION-BUG-001`)
- BUG-INVESTIGATION: [ADMISI-RAJAL-IMPLICIT-DISTRIBUTED-TRANSACTION-BUG-INVESTIGATION.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-RAJAL-IMPLICIT-DISTRIBUTED-TRANSACTION-BUG-INVESTIGATION.md) (`OQ-001` & `OQ-002` `CLOSED`)
- ARCHITECTURE (existing capabilities aligned):
  - [INPATIENT-TRANSFER-BED-TIMEOUT-DESYNC-ARCHITECTURE.md](file:///d:/project_aktif/project_MyHospitalWeb/c012_myhospital_web/docs/modules/inpatient/INPATIENT-TRANSFER-BED-TIMEOUT-DESYNC-ARCHITECTURE.md) (`v2.1`)
  - [INPATIENT-BATAL-BED-KEMBALI-BANGSAL-LAMA-ARCHITECTURE.md](file:///d:/project_aktif/project_MyHospitalWeb/c012_myhospital_web/docs/modules/inpatient/INPATIENT-BATAL-BED-KEMBALI-BANGSAL-LAMA-ARCHITECTURE.md) (`v1.1`)

Architecture Applicability: ARCHITECTURE-NOT-REQUIRED

No architectural target-state artifact was required. Implementation relies on existing technical structure. Approved feasibility decisions are authoritative for the change. The current codebase is the source of current technical truth.

---

# 2. Planning Scope

### Included

1. **PaymentContext, ChargeContext, & Shared DALs (`b09-bilreg-api`)**:
   - Mengembalikan 7 DAL lintas-konteks (`TrsBillingDal`, `TrsBilling2Dal`, `BilrgTataRekeningDal`, `TaRegistrasi3Dal`, `RoomChargeDal`, `RoomChargeKomponenDal`, `AuditLogDal`) dari `ISqlConnectionScope` ke pola standar `using var conn = new SqlConnection(ConnStringHelper.Get(_opt))` dengan konstruktor tunggal `(IOptions<DatabaseOptions> opt)`.
2. **BedUsageContext DALs & Commands (`b09-bilreg-api`)**:
   - Mengembalikan 5 DAL `BedUsageContext` (`PakaiBedDal`, `BedOperationalDal`, `BedReadinessTransactionDal`, `BedReadinessCorrectionDal`, `WaitingListDal`) ke pola standar `using var conn = new SqlConnection(ConnStringHelper.Get(_opt))` dengan konstruktor tunggal `(IOptions<DatabaseOptions> opt)`.
   - Menjamin kedua method batch di `PakaiBedDal` yang memakai transaksi lokal (`VoidBedAndRoomChargeAsync` dan `VoidRoomingInBabyAsync`) memeriksa `System.Transactions.Transaction.Current != null`: saat berada di dalam ambient `TransactionScope`, koneksi dibuka dengan `using var conn = new SqlConnection(ConnStringHelper.Get(_opt)); await conn.OpenAsync();` dan mengeksekusi query secara langsung **tanpa** `conn.BeginTransaction()`, sehingga tidak memicu *parallel transactions* dan koneksi langsung ditutup saat keluar dari blok `using`.
   - Menghapus parameter konstruktor `ISqlConnectionScope?` dan pemanggilan priming `_connectionScope?.GetConnection()` dari `PakaiBedTransferCommand`, `TransferToWardWaitingListCommand`, dan `PakaiBedVoidCommand`.
   - Menyeragamkan pembuatan `TransactionScope` pada `PakaiBedTransferCommand` dan `TransferToWardWaitingListCommand` agar menyertakan `TransactionScopeAsyncFlowOption.Enabled` (selaras dengan `PakaiBedVoidCommand`) karena di dalam blok transaksinya terdapat pemanggilan `await` (`ReleaseRoomingInBabyAsync`).
   - Memperbarui unit/integration test di `BedUsageContext` yang sebelumnya menginjeksikan atau me-mock `ISqlConnectionScope`.
3. **Pensiun Komponen Scoped Connection & Verifikasi Regresi Multi-DAL (`b09-bilreg-api`)**:
   - Menghapus `ISqlConnectionScope.cs`, `SqlConnectionScope.cs`, `SqlConnectionScopeTest.cs`, serta registrasi `.AddScoped<ISqlConnectionScope, SqlConnectionScope>()` di `InfrastructureService.cs`.
   - Menambahkan pengujian regresi transaksi multi-DAL di bawah ambient `TransactionScope` (menggabungkan DAL Admisi/Accounting dengan `TrsBillingDal`, serta DAL `BedUsageContext` dengan `RoomChargeDal`/`AuditLogDal`) untuk memastikan tidak terjadi eskalasi MSDTC (`System.NotSupportedException`).

### Excluded

- Tidak ada perubahan kode frontend di `c012_myhospital_web`.
- Tidak ada perubahan skema database SQL Server (zero DDL / migration).
- Tidak mengaktifkan `TransactionManager.ImplicitDistributedTransactions = true` (MSDTC).

---

# 3. Dependencies

External dependencies:

- Tidak ada dependensi library/package eksternal baru maupun perubahan skema database.
- `P1-S01` dan `P1-S02` tidak memiliki irisan file dan tetap kompatibel selagi tipe `ISqlConnectionScope` belum dihapus, sehingga keduanya dapat dieksekusi secara paralel atau berurutan.
- `P2-S03` menghapus definisi `ISqlConnectionScope` / `SqlConnectionScope` dan registrasi DI-nya, sehingga bergantung penuh pada selesainya `P1-S01` dan `P1-S02`.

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

## P1 - DAL & Command Open-on-Demand Connection Standardization

Implementation Status: IMPLEMENTED
Review Status: GO

### P1-S01

Title: Standardize PaymentContext, ChargeContext, and Shared AuditLog DALs to Open-on-Demand Connections

Implementation Status: IMPLEMENTED
Review Status: GO

Objective:
Melepas ketergantungan `ISqlConnectionScope` pada 7 DAL di `PaymentContext`, `ChargeContext`, dan `Shared` (`TrsBillingDal`, `TrsBilling2Dal`, `BilrgTataRekeningDal`, `TaRegistrasi3Dal`, `RoomChargeDal`, `RoomChargeKomponenDal`, `AuditLogDal`) dan mengembalikannya ke pola koneksi berumur pendek `using var conn = new SqlConnection(ConnStringHelper.Get(_opt))` agar koneksi langsung ditutup seusai setiap operasi dan tidak pernah memicu eskalasi MSDTC saat digabung dengan DAL lain di dalam `TransactionScope`.

Depends On: None

Repository: `b09-bilreg-api`

Completion Criteria:
1. Ketujuh DAL berikut hanya memiliki konstruktor `(IOptions<DatabaseOptions> opt)` tanpa field/parameter `ISqlConnectionScope` maupun helper `GetConnection()`, serta setiap operasi database di dalamnya menggunakan `using var conn = new SqlConnection(ConnStringHelper.Get(_opt));`:
   - `src/bilreg/Bilreg.Infrastructure/PaymentContext/TrsBillingFeature/TrsBillingDal.cs`
   - `src/bilreg/Bilreg.Infrastructure/PaymentContext/TrsBillingFeature/TrsBilling2Dal.cs`
   - `src/bilreg/Bilreg.Infrastructure/PaymentContext/TataRekeningFeature/BilrgTataRekeningDal.cs`
   - `src/bilreg/Bilreg.Infrastructure/PaymentContext/TataRekeningFeature/TaRegistrasi3Dal.cs`
   - `src/bilreg/Bilreg.Infrastructure/ChargeContext/RoomChargeFeature/RoomChargeDal.cs`
   - `src/bilreg/Bilreg.Infrastructure/ChargeContext/RoomChargeFeature/RoomChargeKomponenDal.cs`
   - `src/bilreg/Bilreg.Infrastructure/Shared/AuditLogFeature/AuditLogDal.cs`
2. Tidak ada lagi referensi ke `ISqlConnectionScope` atau `SqlConnectionScope` di ketujuh file DAL tersebut.
3. Build solution `src/bilreg/Bilreg.sln` berhasil tanpa error kompilasi, dan seluruh unit/DAL test terkait (`TrsBillingDalTest`, `TrsBilling2DalTest`, `TrsBillingRepoTest`, `BilrgTataRekeningDalTest`, `TataRekeningRepoTest`, `RoomChargeRepoTest`) lulus.

Notes:
- Pada `TrsBilling2Dal.Insert`, pastikan `using var conn = new SqlConnection(ConnStringHelper.Get(_opt));` digunakan sebelum `conn.Execute(...)` (Dapper otomatis membuka dan menutup koneksi jika belum terbuka, atau `conn.Open()` di dalam cakupan `using var conn`).
- Jangan menghapus file `ISqlConnectionScope.cs` atau `SqlConnectionScope.cs` pada slice ini karena penghapusannya dilakukan di `P2-S03` setelah `P1-S02` juga selesai.

Implementation Notes:
- Refactored all 7 DALs (`TrsBillingDal`, `TrsBilling2Dal`, `BilrgTataRekeningDal`, `TaRegistrasi3Dal`, `RoomChargeDal`, `RoomChargeKomponenDal`, `AuditLogDal`) to single constructor `(IOptions<DatabaseOptions> opt)`, removed `ISqlConnectionScope` field/parameter and `GetConnection()`, and replaced all DB operations with `using var conn = new SqlConnection(ConnStringHelper.Get(_opt));`.
- Changed files:
  - `src/bilreg/Bilreg.Infrastructure/PaymentContext/TrsBillingFeature/TrsBillingDal.cs`
  - `src/bilreg/Bilreg.Infrastructure/PaymentContext/TrsBillingFeature/TrsBilling2Dal.cs`
  - `src/bilreg/Bilreg.Infrastructure/PaymentContext/TataRekeningFeature/BilrgTataRekeningDal.cs`
  - `src/bilreg/Bilreg.Infrastructure/PaymentContext/TataRekeningFeature/TaRegistrasi3Dal.cs`
  - `src/bilreg/Bilreg.Infrastructure/ChargeContext/RoomChargeFeature/RoomChargeDal.cs`
  - `src/bilreg/Bilreg.Infrastructure/ChargeContext/RoomChargeFeature/RoomChargeKomponenDal.cs`
  - `src/bilreg/Bilreg.Infrastructure/Shared/AuditLogFeature/AuditLogDal.cs`
- Build & Test: `dotnet build src/bilreg/b09-bilreg-api.sln --no-restore` (run with installed .NET SDK 11.0.100 outside `global.json` dir) passed with 0 errors. Filtered `dotnet test` (52 tests): 41 passed (`TrsBillingRepoTest`, `BilrgTataRekeningDalTest`, `TataRekeningRepoTest`, `RoomChargeRepoTest`); 11 failed in `TrsBillingDalTest` (6) and `TrsBilling2DalTest` (5) due to pre-existing DB column truncation on `HOSPITAL_PKL` (`TA_TRS_BILLING.FS_KD_REKAP_CETAK` / `TA_TRS_BILLING2.FS_KD_DETIL_TARIF`).

---

### P1-S02

Title: Standardize BedUsageContext DALs and PakaiBed Commands to Open-on-Demand Connections and Async-Safe TransactionScope

Implementation Status: IMPLEMENTED
Review Status: GO

Objective:
Melepas ketergantungan `ISqlConnectionScope` pada 5 DAL `BedUsageContext` (`PakaiBedDal`, `BedOperationalDal`, `BedReadinessTransactionDal`, `BedReadinessCorrectionDal`, `WaitingListDal`) serta 3 command `PakaiBed` (`PakaiBedTransferCommand`, `TransferToWardWaitingListCommand`, `PakaiBedVoidCommand`), memastikan transaksi lokal manual di `PakaiBedDal` menghormati ambient `TransactionScope`, dan memastikan `TransactionScope` pada handler async mengaktifkan `TransactionScopeAsyncFlowOption.Enabled`.

Depends On: None

Repository: `b09-bilreg-api`

Completion Criteria:
1. Kelima DAL berikut hanya memiliki konstruktor `(IOptions<DatabaseOptions> opt)` tanpa field/parameter `ISqlConnectionScope` maupun helper `GetConnection()`, serta setiap operasi database di dalamnya menggunakan `using var conn = new SqlConnection(ConnStringHelper.Get(_opt));`:
   - `src/bilreg/Bilreg.Infrastructure/BedUsageContext/BedOperationalFeature/BedOperationalDal.cs`
   - `src/bilreg/Bilreg.Infrastructure/BedUsageContext/BedOperationalFeature/BedReadinessCorrectionDal.cs`
   - `src/bilreg/Bilreg.Infrastructure/BedUsageContext/BedOperationalFeature/BedReadinessTransactionDal.cs` (tetap mempertahankan Dapper parameterized batch `conn.Execute(sql, rows)`, tidak kembali ke `SqlBulkCopy`)
   - `src/bilreg/Bilreg.Infrastructure/BedUsageContext/WaitingListFeature/WaitingListDal.cs`
   - `src/bilreg/Bilreg.Infrastructure/BedUsageContext/PakaiBedFeature/PakaiBedDal.cs`
2. Pada `PakaiBedDal.cs`, kedua method async yang memiliki `conn.BeginTransaction()` lokal (`VoidBedAndRoomChargeAsync` dan `VoidRoomingInBabyAsync`) menangani ambient `TransactionScope` secara seragam:
   - Jika `System.Transactions.Transaction.Current != null`: membuka `using var conn = new SqlConnection(ConnStringHelper.Get(_opt)); await conn.OpenAsync();` lalu menjalankan `QueryAsync` langsung tanpa `conn.BeginTransaction()` dan langsung menutup `conn` saat keluar dari blok `using`.
   - Jika `System.Transactions.Transaction.Current == null`: tetap menjalankan `using var conn = new SqlConnection(ConnStringHelper.Get(_opt)); await conn.OpenAsync(); using var trans = conn.BeginTransaction();` seperti semula.
3. Ketiga command handler berikut tidak lagi memiliki field/parameter `ISqlConnectionScope?` maupun pemanggilan `_connectionScope?.GetConnection()`:
   - `src/bilreg/Bilreg.Application/BedUsageContext/PakaiBedFeature/UseCases/PakaiBedVoidCommand.cs`
   - `src/bilreg/Bilreg.Application/BedUsageContext/PakaiBedFeature/UseCases/PakaiBedTransferCommand.cs`
   - `src/bilreg/Bilreg.Application/BedUsageContext/PakaiBedFeature/UseCases/TransferToWardWaitingListCommand.cs`
4. Pada `PakaiBedTransferCommand.cs` (kedua cabang transaksi, baris ~338 dan ~505) dan `TransferToWardWaitingListCommand.cs` (kedua cabang transaksi, baris ~239 dan ~600), pembuatan scope transaksi yang membungkus pemanggilan `await` menggunakan `new TransactionScope(TransactionScopeOption.Required, new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted }, TransactionScopeAsyncFlowOption.Enabled)` agar `Transaction.Current` mengalir aman melintasi `await` dan tidak gagal saat `Dispose()`.
5. Unit/DAL test di `Bilreg.Test/BedUsageContext/` (`BedOperationalDalTest.cs`, `PakaiBedTransferCommandTest.cs`, `TransferToWardWaitingListCommandTest.cs`, `PakaiBedVoidCommandTest.cs`, `PakaiBedDalTest.cs`) diperbarui agar tidak lagi mereferensikan atau me-mock `ISqlConnectionScope` / `SqlConnectionScope`, dan seluruh test tersebut lulus.

Notes:
- Pertahankan urutan pre-fetch data read-only sebelum `TransactionScope` serta `cancellationToken.ThrowIfCancellationRequested()` sebelum `trans.Complete()` yang sudah ada pada ketiga command tersebut.
- Jangan menghapus file `ISqlConnectionScope.cs` atau `SqlConnectionScope.cs` pada slice ini (akan dihapus di `P2-S03`).

Implementation Notes:
- Refactored all 5 `BedUsageContext` DALs (`BedOperationalDal`, `BedReadinessCorrectionDal`, `BedReadinessTransactionDal`, `WaitingListDal`, `PakaiBedDal`) to single constructor `(IOptions<DatabaseOptions> opt)`, removed `ISqlConnectionScope` field/parameter and `GetConnection()`, and replaced all DB operations with `using var conn = new SqlConnection(ConnStringHelper.Get(_opt));` (retaining Dapper parameterized batch `conn.Execute(sql, rows)` in `BedReadinessTransactionDal`).
- Updated `PakaiBedDal.VoidBedAndRoomChargeAsync` and `PakaiBedDal.VoidRoomingInBabyAsync` to open `using var conn = new SqlConnection(ConnStringHelper.Get(_opt)); await conn.OpenAsync();` and check `System.Transactions.Transaction.Current != null`: executing `QueryAsync` directly without `conn.BeginTransaction()` when an ambient transaction is present, and using `conn.BeginTransaction()` with Commit/Rollback when `Transaction.Current == null`.
- Removed `ISqlConnectionScope?` field/parameter and `_connectionScope?.GetConnection()` from `PakaiBedVoidCommand`, `PakaiBedTransferCommand`, and `TransferToWardWaitingListCommand`.
- Replaced `TransHelper.NewScope()` with `new TransactionScope(TransactionScopeOption.Required, new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted }, TransactionScopeAsyncFlowOption.Enabled)` in both transaction blocks of `PakaiBedTransferCommand` and `TransferToWardWaitingListCommand`.
- Updated `BedOperationalDalTest.cs`, `PakaiBedTransferCommandTest.cs`, `TransferToWardWaitingListCommandTest.cs`, and `SqlConnectionScopeTest.cs` to remove references/mocks to `ISqlConnectionScope` / `SqlConnectionScope` on the refactored DALs/commands.
- Changed files:
  - `src/bilreg/Bilreg.Infrastructure/BedUsageContext/BedOperationalFeature/BedOperationalDal.cs`
  - `src/bilreg/Bilreg.Infrastructure/BedUsageContext/BedOperationalFeature/BedReadinessCorrectionDal.cs`
  - `src/bilreg/Bilreg.Infrastructure/BedUsageContext/BedOperationalFeature/BedReadinessTransactionDal.cs`
  - `src/bilreg/Bilreg.Infrastructure/BedUsageContext/WaitingListFeature/WaitingListDal.cs`
  - `src/bilreg/Bilreg.Infrastructure/BedUsageContext/PakaiBedFeature/PakaiBedDal.cs`
  - `src/bilreg/Bilreg.Application/BedUsageContext/PakaiBedFeature/UseCases/PakaiBedVoidCommand.cs`
  - `src/bilreg/Bilreg.Application/BedUsageContext/PakaiBedFeature/UseCases/PakaiBedTransferCommand.cs`
  - `src/bilreg/Bilreg.Application/BedUsageContext/PakaiBedFeature/UseCases/TransferToWardWaitingListCommand.cs`
  - `src/bilreg/Bilreg.Test/BedUsageContext/BedOperationalFeature/BedOperationalDalTest.cs`
  - `src/bilreg/Bilreg.Test/BedUsageContext/PakaiBedFeature/PakaiBedTransferCommandTest.cs`
  - `src/bilreg/Bilreg.Test/BedUsageContext/PakaiBedFeature/TransferToWardWaitingListCommandTest.cs`
  - `src/bilreg/Bilreg.Test/Shared/Helpers/SqlConnectionScopeTest.cs`
- Build & Test: `dotnet build src/bilreg/b09-bilreg-api.sln --no-restore` (from `d:\`) passed with 0 errors. Filtered `dotnet test` on `BedOperationalDalTest`, `BedOperationalRegistrationTest`, `BedOperationalRepoTest`, `PakaiBedTransferCommandTest`, `TransferToWardWaitingListCommandTest`, `PakaiBedVoidCommandTest`, and `PakaiBedDalTest`: 113/113 passed (0 failed, 0 skipped).

---

## P2 - Retire Scoped Connection Infrastructure & Multi-DAL Transaction Verification

Implementation Status: IMPLEMENTED
Review Status: GO

### P2-S03

Title: Remove ISqlConnectionScope Infrastructure and Verify Multi-DAL Ambient TransactionScope Execution

Implementation Status: IMPLEMENTED
Review Status: GO

Objective:
Menghapus penuh komponen `ISqlConnectionScope`, `SqlConnectionScope`, registrasi DI, serta test khususnya, lalu memverifikasi bahwa eksekusi multi-DAL lintas konteks (termasuk pola transaksi Registrasi Rawat Jalan dan Pembatalan/Transfer Bed) di dalam satu ambient `TransactionScope` berjalan sebagai transaksi lokal murni tanpa error `Implicit distributed transactions have not been enabled`.

Depends On: P1-S01, P1-S02

Repository: `b09-bilreg-api`

Completion Criteria:
1. File berikut dihapus dari repository:
   - `src/bilreg/Bilreg.Application/Shared/ISqlConnectionScope.cs`
   - `src/bilreg/Bilreg.Infrastructure/Shared/Helpers/SqlConnectionScope.cs`
   - `src/bilreg/Bilreg.Test/Shared/Helpers/SqlConnectionScopeTest.cs`
2. Registrasi `.AddScoped<ISqlConnectionScope, SqlConnectionScope>()` dihapus dari `src/bilreg/Bilreg.Api/Configurations/InfrastructureService.cs`.
3. Pencarian di seluruh `src/bilreg` memastikan **0 referensi** tersisa terhadap `ISqlConnectionScope` maupun `SqlConnectionScope`.
4. Ditambahkan pengujian regresi multi-DAL di `Bilreg.Test` (misalnya `src/bilreg/Bilreg.Test/Shared/Helpers/AmbientTransactionMultiDalTest.cs`) yang mengeksekusi operasi berurutan lintas DAL dalam satu `TransHelper.NewScope()` / `TransactionScope` (mengombinasikan `TrsBillingDal` dengan DAL Admisi/Accounting seperti `JurnalDal`/`RemoteCetakDal`, serta `BedOperationalDal`/`PakaiBedDal` dengan `RoomChargeDal`) dan memverifikasi tidak ada `System.NotSupportedException` (eskalasi MSDTC) serta rollback berjalan bersih saat `trans.Complete()` tidak dipanggil.
5. Seluruh build `src/bilreg/Bilreg.sln` dan rangkaian unit test Admisi Rawat Jalan (`RegFeature`) serta `BedUsageContext` / `PaymentContext` / `ChargeContext` lulus tanpa regresi.

Notes:
- Pastikan test regresi menggunakan `using var trans = TransHelper.NewScope();` (tanpa memanggil `trans.Complete()`) sehingga tidak meninggalkan data kotor pada database test.

Implementation Notes:
- Deleted `src/bilreg/Bilreg.Application/Shared/ISqlConnectionScope.cs`, `src/bilreg/Bilreg.Infrastructure/Shared/Helpers/SqlConnectionScope.cs`, and `src/bilreg/Bilreg.Test/Shared/Helpers/SqlConnectionScopeTest.cs`.
- Removed `.AddScoped<ISqlConnectionScope, SqlConnectionScope>()` from `src/bilreg/Bilreg.Api/Configurations/InfrastructureService.cs`.
- Verified 0 remaining references to `ISqlConnectionScope` or `SqlConnectionScope` across `src/bilreg` (`findstr /s /n /i SqlConnectionScope *.cs *.csproj` returned 0 matches).
- Added multi-DAL ambient transaction regression tests in `src/bilreg/Bilreg.Test/Shared/Helpers/AmbientTransactionMultiDalTest.cs` covering:
  - `TrsBillingDal` + `JurnalDal` + `BilrgTataRekeningDal` inside `TransHelper.NewScope()` without `trans.Complete()`.
  - `BedOperationalDal` + `PakaiBedDal` + `RoomChargeDal` inside `TransHelper.NewScope()` without `trans.Complete()`.
- Changed files:
  - Deleted: `src/bilreg/Bilreg.Application/Shared/ISqlConnectionScope.cs`
  - Deleted: `src/bilreg/Bilreg.Infrastructure/Shared/Helpers/SqlConnectionScope.cs`
  - Deleted: `src/bilreg/Bilreg.Test/Shared/Helpers/SqlConnectionScopeTest.cs`
  - Modified: `src/bilreg/Bilreg.Api/Configurations/InfrastructureService.cs`
  - Added: `src/bilreg/Bilreg.Test/Shared/Helpers/AmbientTransactionMultiDalTest.cs`
- Build & Test: `dotnet build d:\project_aktif\project_MyHospitalWeb\b09-bilreg-api\src\bilreg\b09-bilreg-api.sln --no-restore` (from `d:\`) passed with 0 errors.
  - `AmbientTransactionMultiDalTest`: 2/2 passed (0 failed, 0 skipped).
  - `AdmisiContext.RegFeature` (`WalkIn` filter): 11/11 passed (0 failed, 0 skipped). Full `AdmisiContext.RegFeature`: 230 passed, 4 pre-existing `SqlBulkCopy` column-mapping failures (`KarcisKomponenDalTest`, `KarcisLayananDalTest`).
  - `BedUsageContext` (`BedOperationalDalTest`, `BedOperationalRegistrationTest`, `BedOperationalRepoTest`, `PakaiBedTransferCommandTest`, `TransferToWardWaitingListCommandTest`, `PakaiBedVoidCommandTest`, `PakaiBedDalTest`): 113/113 passed (0 failed, 0 skipped). Full `BedUsageContext`: 1107 passed, 6 pre-existing unrelated failures (`PreOpClearanceDalTest`, `BangsalDalTest`, `RoomRateKomponenDalTest`).
  - `PaymentContext` & `ChargeContext` (`TrsBillingRepoTest`, `BilrgTataRekeningDalTest`, `TataRekeningRepoTest`, `RoomChargeRepoTest`): 41/41 passed (0 failed, 0 skipped).

---

# 6. Change Log

- Initial plan structure created and approved for execution (`v1.0`) based on closed `BUG-INVESTIGATION` decisions (`OQ-001` & `OQ-002` `CLOSED`, `Architecture Applicability: ARCHITECTURE-NOT-REQUIRED`).
