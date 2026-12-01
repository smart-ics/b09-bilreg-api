# P1-S01 Execution Report

Status: IMPLEMENTED (with verification concern)

Implemented TD-001 with explicit `Scoped` and `AllServices` queue modes. Scoped requests fail closed when service IDs are absent; authorized AllServices is the only path that allows unfiltered DAL SQL. Controller derives authorization from explicit scope plus super-role claims and never treats a missing scope as global access.

Changed files:
- `src/bilreg/Bilreg.Application/InventoryContext/LogistikMedisFeature/UseCases/LogistikMedisApprovalQueueQuery.cs`
- `src/bilreg/Bilreg.Application/InventoryContext/LogistikMedisFeature/ILogistikMedisBffDal.cs`
- `src/bilreg/Bilreg.Infrastructure/InventoryContext/LogistikMedisFeature/LogistikMedisBffDal.cs`
- `src/bilreg/Bilreg.Api/Controllers/InventoryContext/LogistikMedisFeature/LogistikMedisController.cs`

Verification: targeted test command was run with `-p:UseSharedCompilation=false /nodeReuse:false`. Build reached test compilation but existing Moq setups using omitted optional DAL arguments now fail with CS0854; these tests require explicit `false` arguments or dedicated test updates. No lifecycle, persistence, schema, or payload changes.
