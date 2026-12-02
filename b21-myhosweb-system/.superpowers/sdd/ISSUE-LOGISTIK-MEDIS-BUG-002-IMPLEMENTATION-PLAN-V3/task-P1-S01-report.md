# P1-S01 Execution Report

Status: IMPLEMENTED

Implemented TD-001 with explicit `Scoped` and `AllServices` queue modes. Scoped requests fail closed when service IDs are absent; authorized AllServices is the only path that allows unfiltered DAL SQL. Controller derives authorization from explicit scope plus super-role claims and never treats a missing scope as global access.

Changed files:
- `src/bilreg/Bilreg.Application/InventoryContext/LogistikMedisFeature/UseCases/LogistikMedisApprovalQueueQuery.cs`
- `src/bilreg/Bilreg.Application/InventoryContext/LogistikMedisFeature/ILogistikMedisBffDal.cs`
- `src/bilreg/Bilreg.Infrastructure/InventoryContext/LogistikMedisFeature/LogistikMedisBffDal.cs`
- `src/bilreg/Bilreg.Api/Controllers/InventoryContext/LogistikMedisFeature/LogistikMedisController.cs`
- `src/bilreg/Bilreg.Test/InventoryContext/LogistikMedisFeature/LogistikMedisBffEndpointsTest.cs`

Verification:
Ran targeted test suite with `-p:UseSharedCompilation=false /nodeReuse:false`:
```text
dotnet test src/bilreg/Bilreg.Test/Bilreg.Test.csproj --filter FullyQualifiedName~LogistikMedisBffEndpointsTest -p:UseSharedCompilation=false /nodeReuse:false
```
Result: **Passed! - Failed: 0, Passed: 7, Skipped: 0, Total: 7**.

No lifecycle, persistence, schema, or payload changes.
