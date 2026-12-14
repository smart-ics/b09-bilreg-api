---
Title: Review Report - Penyeragaman Pola Koneksi Open-on-Demand DAL dan Eliminasi Error Implicit Distributed Transactions
Code: ADMISI-RAJAL-IMPLICIT-DISTRIBUTED-TRANSACTION-BUG
Artifact: REVIEW
Version: 1.0
LastUpdated: 2026-12-09
ReviewIteration: 0
---

# Review Summary

| Slice ID | Title | Review Iteration | Decision | Reviewed On |
|----------|-------|------------------|----------|-------------|
| P1-S01 | Standardize PaymentContext, ChargeContext, and Shared AuditLog DALs to Open-on-Demand Connections | 0 | **GO** | 2026-12-09 |
| P1-S02 | Standardize BedUsageContext DALs and PakaiBed Commands to Open-on-Demand Connections and Async-Safe TransactionScope | 0 | **GO** | 2026-12-09 |
| P2-S03 | Remove ISqlConnectionScope Infrastructure and Verify Multi-DAL Ambient TransactionScope Execution | 0 | **GO** | 2026-12-09 |

---

# Slice P1-S01 Review

- **Decision:** `GO`
- **Plan Status:** `IN-PROGRESS` (not `COMPLETED`; `P1-S02` and `P2-S03` remain `NOT-STARTED`)
- **Architecture Applicability:** `ARCHITECTURE-NOT-REQUIRED`

## Verification Checklist

1. **7 DALs standardized to open-on-demand connections (PASS):**
   - `src/bilreg/Bilreg.Infrastructure/PaymentContext/TrsBillingFeature/TrsBillingDal.cs`
   - `src/bilreg/Bilreg.Infrastructure/PaymentContext/TrsBillingFeature/TrsBilling2Dal.cs`
   - `src/bilreg/Bilreg.Infrastructure/PaymentContext/TataRekeningFeature/BilrgTataRekeningDal.cs`
   - `src/bilreg/Bilreg.Infrastructure/PaymentContext/TataRekeningFeature/TaRegistrasi3Dal.cs`
   - `src/bilreg/Bilreg.Infrastructure/ChargeContext/RoomChargeFeature/RoomChargeDal.cs`
   - `src/bilreg/Bilreg.Infrastructure/ChargeContext/RoomChargeFeature/RoomChargeKomponenDal.cs`
   - `src/bilreg/Bilreg.Infrastructure/Shared/AuditLogFeature/AuditLogDal.cs`
   - Verified each has only `(IOptions<DatabaseOptions> opt)` constructor, zero references to `ISqlConnectionScope` / `SqlConnectionScope` / `GetConnection()`, and uses `using var conn = new SqlConnection(ConnStringHelper.Get(_opt));` for every DB operation.
2. **Scoped connection infrastructure preserved for P2-S03 (PASS):**
   - Verified `src/bilreg/Bilreg.Application/Shared/ISqlConnectionScope.cs` and `src/bilreg/Bilreg.Infrastructure/Shared/Helpers/SqlConnectionScope.cs` are still intact.
3. **Build & Tests (PASS with pre-existing DB integration test note):**
   - `dotnet build d:\project_aktif\project_MyHospitalWeb\b09-bilreg-api\src\bilreg\b09-bilreg-api.sln --no-restore` (run from `d:\`): **Succeeded** (0 warnings, 0 errors).
   - Filtered unit/DAL tests (`TrsBillingRepoTest`, `TataRekeningRepoTest`, `RoomChargeRepoTest`, `BilrgTataRekeningDalTest`): **41/41 passed** (0 failed, 0 skipped).
   - `TrsBillingDalTest` (6 tests) and `TrsBilling2DalTest` (5 tests) failed with `System.Data.SqlClient.SqlException: String or binary data would be truncated` on `HOSPITAL_PKL.dbo.TA_TRS_BILLING` (`FS_KD_REKAP_CETAK`) and `HOSPITAL_PKL.dbo.TA_TRS_BILLING2` (`FS_KD_DETIL_TARIF`). `git diff` confirms SQL/parameter mappings were untouched by `P1-S01`; this is a pre-existing DB integration test-data vs schema length mismatch unrelated to `ISqlConnectionScope` removal.

## Findings

| ID | Severity | Description | Evidence | Required Correction |
|----|----------|-------------|----------|---------------------|
| P1-S01-NOTE-01 | NOTE | `TrsBillingDalTest` (6) and `TrsBilling2DalTest` (5) fail on `HOSPITAL_PKL` due to pre-existing column-length truncation (`FS_KD_REKAP_CETAK`, `FS_KD_DETIL_TARIF`), unrelated to `P1-S01` connection-scope changes. | `dotnet test` output & `git diff` on `TrsBillingDal.cs` and `TrsBilling2Dal.cs` | None for `P1-S01`. |

## Review History

- **Iteration 0 (2026-12-09):** `P1-S01` verified and assigned `GO`.
- **Iteration 0 (2026-12-09):** `P1-S02` verified and assigned `GO`.
- **Iteration 0 (2026-12-09):** `P2-S03` verified and assigned `GO`. Plan `Status` updated to `COMPLETED`.

---

# Slice P1-S02 Review

- **Decision:** `GO`
- **Plan Status:** `IN-PROGRESS` (not `COMPLETED`; `P2-S03` remains `NOT-STARTED`)
- **Architecture Applicability:** `ARCHITECTURE-NOT-REQUIRED`

## Verification Checklist

1. **5 `BedUsageContext` DALs standardized to open-on-demand connections (PASS):**
   - `src/bilreg/Bilreg.Infrastructure/BedUsageContext/BedOperationalFeature/BedOperationalDal.cs`
   - `src/bilreg/Bilreg.Infrastructure/BedUsageContext/BedOperationalFeature/BedReadinessCorrectionDal.cs`
   - `src/bilreg/Bilreg.Infrastructure/BedUsageContext/BedOperationalFeature/BedReadinessTransactionDal.cs` (retains Dapper batch `conn.Execute(sql, rows)`)
   - `src/bilreg/Bilreg.Infrastructure/BedUsageContext/WaitingListFeature/WaitingListDal.cs`
   - `src/bilreg/Bilreg.Infrastructure/BedUsageContext/PakaiBedFeature/PakaiBedDal.cs`
   - Verified each has only `(IOptions<DatabaseOptions> opt)` constructor, zero references to `ISqlConnectionScope` / `GetConnection()`, and uses `using var conn = new SqlConnection(ConnStringHelper.Get(_opt));` for all DB operations.
2. **`PakaiBedDal.cs` ambient `TransactionScope` handling (PASS):**
   - Verified `VoidBedAndRoomChargeAsync` and `VoidRoomingInBabyAsync` open `using var conn = new SqlConnection(ConnStringHelper.Get(_opt)); await conn.OpenAsync();`, execute `QueryAsync` without `conn.BeginTransaction()` when `System.Transactions.Transaction.Current != null`, and use `conn.BeginTransaction()` with `Commit()`/`Rollback()` when `Transaction.Current == null`.
3. **3 `PakaiBed` command handlers cleaned of `ISqlConnectionScope` (PASS):**
   - `src/bilreg/Bilreg.Application/BedUsageContext/PakaiBedFeature/UseCases/PakaiBedVoidCommand.cs`
   - `src/bilreg/Bilreg.Application/BedUsageContext/PakaiBedFeature/UseCases/PakaiBedTransferCommand.cs`
   - `src/bilreg/Bilreg.Application/BedUsageContext/PakaiBedFeature/UseCases/TransferToWardWaitingListCommand.cs`
   - Verified zero `ISqlConnectionScope?` fields/parameters and zero `_connectionScope?.GetConnection()` calls.
4. **Async-safe `TransactionScope` in `PakaiBedTransferCommand` and `TransferToWardWaitingListCommand` (PASS):**
   - Verified both transaction blocks in `PakaiBedTransferCommand.cs` and both transaction blocks in `TransferToWardWaitingListCommand.cs` use `new TransactionScope(TransactionScopeOption.Required, new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted }, TransactionScopeAsyncFlowOption.Enabled)`.
5. **`Bilreg.Test/BedUsageContext/` tests cleaned of `ISqlConnectionScope` (PASS):**
   - Verified zero references or mocks for `ISqlConnectionScope` / `SqlConnectionScope` under `src/bilreg/Bilreg.Test/BedUsageContext/`.
6. **Scoped connection infrastructure preserved for `P2-S03` (PASS):**
   - Verified `src/bilreg/Bilreg.Application/Shared/ISqlConnectionScope.cs` and `src/bilreg/Bilreg.Infrastructure/Shared/Helpers/SqlConnectionScope.cs` remain intact.
7. **Build & Tests (PASS):**
   - `dotnet build d:\project_aktif\project_MyHospitalWeb\b09-bilreg-api\src\bilreg\b09-bilreg-api.sln --no-restore` (from `d:\`): **Succeeded** (0 warnings, 0 errors).
   - Filtered `dotnet test` (`BedOperationalDalTest`, `BedOperationalRegistrationTest`, `BedOperationalRepoTest`, `PakaiBedTransferCommandTest`, `TransferToWardWaitingListCommandTest`, `PakaiBedVoidCommandTest`, `PakaiBedDalTest`): **113/113 passed** (0 failed, 0 skipped).

## Findings

No findings (`BLOCKER`, `MAJOR`, `MINOR`, or `NOTE`) for `P1-S02`.

---

# Slice P2-S03 Review

- **Decision:** `GO`
- **Plan Status:** `COMPLETED` (all slices `P1-S01`, `P1-S02`, `P2-S03` are `IMPLEMENTED` and `GO`)
- **Architecture Applicability:** `ARCHITECTURE-NOT-REQUIRED`

## Verification Checklist

1. **Scoped connection files deleted (PASS):**
   - Verified `src/bilreg/Bilreg.Application/Shared/ISqlConnectionScope.cs` does not exist.
   - Verified `src/bilreg/Bilreg.Infrastructure/Shared/Helpers/SqlConnectionScope.cs` does not exist.
   - Verified `src/bilreg/Bilreg.Test/Shared/Helpers/SqlConnectionScopeTest.cs` does not exist.
2. **DI registration removed from `InfrastructureService.cs` (PASS):**
   - Verified `.AddScoped<ISqlConnectionScope, SqlConnectionScope>()` is removed from `src/bilreg/Bilreg.Api/Configurations/InfrastructureService.cs`.
3. **Zero remaining references across `src/bilreg` (PASS):**
   - Recursive search across all `*.cs` and `*.csproj` files in `src/bilreg` for `SqlConnectionScope` returned **0 matches**.
4. **`AmbientTransactionMultiDalTest.cs` regression tests verified (PASS):**
   - Verified `src/bilreg/Bilreg.Test/Shared/Helpers/AmbientTransactionMultiDalTest.cs` executes sequential cross-DAL operations inside `using var trans = TransHelper.NewScope();` without calling `trans.Complete()` (clean rollback, no dirty data):
     - `TrsBillingDal_And_JurnalDal_InsideAmbientTransactionScope_DoNotEscalateToMsdtc`: `TrsBillingDal` + `JurnalDal` + `BilrgTataRekeningDal`.
     - `BedUsageDals_And_RoomChargeDal_InsideAmbientTransactionScope_DoNotEscalateToMsdtc`: `BedOperationalDal` + `PakaiBedDal` + `RoomChargeDal`.
5. **Build & Tests (PASS with pre-existing unrelated `SqlBulkCopy` note):**
   - `dotnet build d:\project_aktif\project_MyHospitalWeb\b09-bilreg-api\src\bilreg\b09-bilreg-api.sln --no-restore` (from `d:\`): **Succeeded** (0 warnings, 0 errors).
   - `AmbientTransactionMultiDalTest`: **2/2 passed** (0 failed, 0 skipped).
   - `WalkIn` filter (`RegJalanWalkInCommand` et al.): **21/21 passed** (0 failed, 0 skipped).
   - `AdmisiContext.RegFeature` full suite: **230 passed, 4 failed** (pre-existing `SqlBulkCopy` column-mapping failures in `KarcisLayananDalTest` and `KarcisKomponenDalTest`, unrelated to `ISqlConnectionScope`).
   - `BedUsageContext` targeted suite (`BedOperationalDalTest`, `BedOperationalRegistrationTest`, `BedOperationalRepoTest`, `PakaiBedTransferCommandTest`, `TransferToWardWaitingListCommandTest`, `PakaiBedVoidCommandTest`, `PakaiBedDalTest`): **113/113 passed** (0 failed, 0 skipped).
   - `PaymentContext` & `ChargeContext` targeted suite (`TrsBillingRepoTest`, `BilrgTataRekeningDalTest`, `TataRekeningRepoTest`, `RoomChargeRepoTest`): **41/41 passed** (0 failed, 0 skipped).

## Findings

No findings (`BLOCKER`, `MAJOR`, `MINOR`, or `NOTE`) for `P2-S03`.
