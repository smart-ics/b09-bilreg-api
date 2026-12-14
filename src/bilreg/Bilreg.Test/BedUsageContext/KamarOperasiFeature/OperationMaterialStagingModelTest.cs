using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Infrastructure.BedUsageContext.KamarOperasiFeature;
using Dapper;
using FluentAssertions;
using System.Data.SqlClient;
using Xunit;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature;

public sealed class OperationMaterialStagingModelTest
{
    private static readonly DateTime Now = new(2026, 12, 14, 10, 0, 0);
    private static readonly DateTime ValidEd = new(2028, 6, 30);

    private static OperationMaterialLineModel CreateBmhpLine(string materialId, string lineId = "LINE-BMHP-1") =>
        OperationMaterialLineModel.CreateInventoryLine(
            materialId: materialId,
            materialType: KmoMaterialTypes.Bmhp,
            brgId: "BRG-BMHP-01",
            quantity: 2,
            costClassification: KmoMaterialCostClassifications.BiayaRs,
            sourceServiceId: "LYN-FS",
            materialLineId: lineId);

    private static OperationMaterialLineModel CreateTraceableLine(
        string materialId,
        string materialType,
        string batch,
        DateTime expiry,
        string lineId = "LINE-TRC-1") =>
        OperationMaterialLineModel.CreateInventoryLine(
            materialId: materialId,
            materialType: materialType,
            brgId: $"BRG-{materialType}",
            quantity: 1,
            costClassification: KmoMaterialCostClassifications.TagihPasien,
            sourceServiceId: "LYN-DEPO",
            physicalNoBatch: batch,
            physicalTglEd: expiry,
            materialLineId: lineId);

    [Fact]
    public void CreateNew_ShouldInitializeAggregateWithZeroVersionAndNoMaterialStatus()
    {
        var model = OperationMaterialStagingModel.CreateNew("ORD-1", "REG-1", "PROS-1");

        model.MaterialId.Should().NotBeNullOrWhiteSpace();
        model.OrderOpId.Should().Be("ORD-1");
        model.RegId.Should().Be("REG-1");
        model.ProsedurId.Should().Be("PROS-1");
        model.MaterialStatus.Should().Be(KmoMaterialStatusDb.NoMaterial);
        model.MaterialVersion.Should().Be(0);
        model.LoadedVersion.Should().Be(0);
        model.Lines.Should().BeEmpty();
    }

    [Fact]
    public void LifecycleMethods_StageFinalizeAmendReverse_ShouldTransitionStatusAndIncrementVersion()
    {
        var model = OperationMaterialStagingModel.CreateNew("ORD-2", "REG-2", "PROS-2");
        var bmhp = CreateBmhpLine(model.MaterialId, "L1");
        var implant = CreateTraceableLine(model.MaterialId, KmoMaterialTypes.Implant, "BATCH-IMP-01", ValidEd, "L2");
        var blood = OperationMaterialLineModel.CreateBloodLine(model.MaterialId, 1, "PRC", "BAG-001", "L3");

        // 1. StageMaterial (v0 -> v1)
        model.StageMaterial([bmhp, implant, blood], expectedVersion: 0);
        model.MaterialStatus.Should().Be(KmoMaterialStatusDb.Staged);
        model.MaterialVersion.Should().Be(1);
        model.InventoryLines.Should().HaveCount(2);
        model.BloodLines.Should().HaveCount(1);

        // 2. FinalizeMaterial (v1 -> v2)
        bmhp.MarkPosted(KmoTargetStockLayers.Pk, "PK-001");
        implant.MarkPosted(KmoTargetStockLayers.Du, "DU-001");
        blood.MarkPosted(KmoTargetStockLayers.NonInventory, "BLOOD:BAG-001");

        model.FinalizeMaterial("ACTOR-1", Now, expectedVersion: 1);
        model.MaterialStatus.Should().Be(KmoMaterialStatusDb.Finalized);
        model.MaterialVersion.Should().Be(2);
        model.FinalizedBy.Should().Be("ACTOR-1");
        model.FinalizedAt.Should().Be(Now);

        // 3. AmendMaterial (v2 -> v3)
        var amendedImplant = CreateTraceableLine(model.MaterialId, KmoMaterialTypes.Implant, "BATCH-IMP-02", ValidEd, "L4");
        model.AmendMaterial([amendedImplant], "ACTOR-2", Now.AddMinutes(5), "Koreksi batch implan", expectedVersion: 2);
        model.MaterialStatus.Should().Be(KmoMaterialStatusDb.Amended);
        model.MaterialVersion.Should().Be(3);
        model.FinalizedBy.Should().Be("ACTOR-2");
        model.ActiveLines.Should().ContainSingle(x => x.MaterialLineId == "L4");
        model.Lines.Where(x => x.IsReversed).Should().HaveCount(3);

        // 4. ReverseMaterial (v3 -> v4)
        amendedImplant.MarkPosted(KmoTargetStockLayers.Du, "DU-002");
        model.ReverseMaterial("ACTOR-3", "Batal pemakaian", expectedVersion: 3);
        model.MaterialStatus.Should().Be(KmoMaterialStatusDb.Staged);
        model.MaterialVersion.Should().Be(4);
        model.ActiveLines.Should().BeEmpty();
        amendedImplant.IsReversed.Should().BeTrue();
    }

    [Theory]
    [InlineData(KmoMaterialTypes.Implant)]
    [InlineData(KmoMaterialTypes.Anesthetic)]
    [InlineData(KmoMaterialTypes.Narcotic)]
    public void FinalizeMaterial_WhenTraceableMaterialMissingBatchOrExpiry_ShouldThrowTraceabilityIncomplete(string materialType)
    {
        var model = OperationMaterialStagingModel.CreateNew("ORD-TRC", "REG-TRC", "PROS-TRC");
        var missingBatch = CreateTraceableLine(model.MaterialId, materialType, "", ValidEd, "L-NO-BATCH");

        model.StageMaterial([missingBatch]);
        var exBatch = model.Invoking(m => m.FinalizeMaterial("ACTOR-1", Now))
            .Should().Throw<KmoBusinessException>().Which;
        exBatch.Code.Should().Be(KmoErrorCodes.ImplantTraceabilityIncomplete);
        exBatch.StatusCode.Should().Be(422);

        var missingExpiry = CreateTraceableLine(model.MaterialId, materialType, "BATCH-1", OperationMaterialLineModel.DefaultDate, "L-NO-ED");
        model.StageMaterial([missingExpiry]);
        var exExpiry = model.Invoking(m => m.FinalizeMaterial("ACTOR-1", Now))
            .Should().Throw<KmoBusinessException>().Which;
        exExpiry.Code.Should().Be(KmoErrorCodes.ImplantTraceabilityIncomplete);
        exExpiry.StatusCode.Should().Be(422);
    }

    [Fact]
    public void AmendMaterial_WhenTraceableMaterialMissingBatch_ShouldThrowTraceabilityIncompleteWithoutReversingPriorLines()
    {
        var model = OperationMaterialStagingModel.CreateNew("ORD-AMD", "REG-AMD", "PROS-AMD");
        var bmhp = CreateBmhpLine(model.MaterialId, "L1");
        model.StageMaterial([bmhp]);
        bmhp.MarkPosted(KmoTargetStockLayers.Pk, "PK-1");
        model.FinalizeMaterial("ACTOR-1", Now);

        var invalidNarcotic = CreateTraceableLine(model.MaterialId, KmoMaterialTypes.Narcotic, "", ValidEd, "L2");
        var ex = model.Invoking(m => m.AmendMaterial([invalidNarcotic], "ACTOR-1", Now.AddMinutes(1), "Tambah narkotika"))
            .Should().Throw<KmoBusinessException>().Which;

        ex.Code.Should().Be(KmoErrorCodes.ImplantTraceabilityIncomplete);
        bmhp.IsReversed.Should().BeFalse();
        model.MaterialStatus.Should().Be(KmoMaterialStatusDb.Finalized);
        model.MaterialVersion.Should().Be(2);
    }

    [Fact]
    public void BloodRealizationLine_ShouldRemainSeparateFromInventoryAndRejectInventoryStockLayer()
    {
        var model = OperationMaterialStagingModel.CreateNew("ORD-BLD", "REG-BLD", "PROS-BLD");
        var blood = OperationMaterialLineModel.CreateBloodLine(model.MaterialId, 2, "WB", "BAG-999", "L-BLD");

        blood.IsBlood.Should().BeTrue();
        blood.BrgId.Should().BeEmpty();
        blood.TargetStockLayer.Should().Be(KmoTargetStockLayers.NonInventory);

        model.StageMaterial([blood]);
        model.InventoryLines.Should().BeEmpty();
        model.BloodLines.Should().ContainSingle();

        // Blood lines must not enter inventory finalization (PK / DU)
        var ex = blood.Invoking(b => b.MarkPosted(KmoTargetStockLayers.Pk, "PK-INVALID"))
            .Should().Throw<KmoBusinessException>().Which;
        ex.Code.Should().Be("KMO_INVALID_BLOOD_LINE");

        // FinalizeMaterial succeeds with blood-only realization log
        model.FinalizeMaterial("ACTOR-1", Now);
        model.MaterialStatus.Should().Be(KmoMaterialStatusDb.Finalized);
    }

    [Fact]
    public void BloodLine_WithoutComponentAndBagNumber_ShouldFailStagingValidation()
    {
        var model = OperationMaterialStagingModel.CreateNew("ORD-BLD-ERR", "REG-1", "PROS-1");
        var invalidBlood = OperationMaterialLineModel.CreateBloodLine(model.MaterialId, 1, "", "", "L-BLD-ERR");

        var ex = model.Invoking(m => m.StageMaterial([invalidBlood]))
            .Should().Throw<KmoBusinessException>().Which;
        ex.Code.Should().Be("KMO_INVALID_BLOOD_LINE");
        ex.StatusCode.Should().Be(422);
    }

    [Fact]
    public void OptimisticConcurrency_WhenStaleExpectedVersionPassedToMutations_ShouldThrowConcurrencyConflict()
    {
        var model = OperationMaterialStagingModel.CreateNew("ORD-CC", "REG-CC", "PROS-CC");
        var bmhp = CreateBmhpLine(model.MaterialId, "L1");
        model.StageMaterial([bmhp], expectedVersion: 0);

        model.Invoking(m => m.StageMaterial([bmhp], expectedVersion: 0))
            .Should().Throw<KmoBusinessException>()
            .Where(e => e.Code == "KMO_CONCURRENCY_CONFLICT" && e.StatusCode == 409);

        model.Invoking(m => m.FinalizeMaterial("ACTOR-1", Now, expectedVersion: 0))
            .Should().Throw<KmoBusinessException>()
            .Where(e => e.Code == "KMO_CONCURRENCY_CONFLICT" && e.StatusCode == 409);

        model.FinalizeMaterial("ACTOR-1", Now, expectedVersion: 1);

        model.Invoking(m => m.AmendMaterial([bmhp], "ACTOR-1", Now, "Amend", expectedVersion: 1))
            .Should().Throw<KmoBusinessException>()
            .Where(e => e.Code == "KMO_CONCURRENCY_CONFLICT" && e.StatusCode == 409);

        model.Invoking(m => m.ReverseMaterial("ACTOR-1", "Reverse", expectedVersion: 1))
            .Should().Throw<KmoBusinessException>()
            .Where(e => e.Code == "KMO_CONCURRENCY_CONFLICT" && e.StatusCode == 409);
    }

    [Fact]
    public void StateGuards_ShouldRejectInvalidLifecycleTransitions()
    {
        var model = OperationMaterialStagingModel.CreateNew("ORD-SG", "REG-SG", "PROS-SG");

        // Cannot finalize when no lines staged
        model.Invoking(m => m.FinalizeMaterial("ACTOR-1", Now))
            .Should().Throw<KmoBusinessException>()
            .Which.Code.Should().Be("KMO_MATERIAL_NOT_FINALIZED");

        // Cannot reverse or amend when still NO_MATERIAL / STAGED
        model.Invoking(m => m.ReverseMaterial("ACTOR-1", "Reason"))
            .Should().Throw<KmoBusinessException>()
            .Which.Code.Should().Be("KMO_INVALID_STATE");

        var bmhp = CreateBmhpLine(model.MaterialId, "L1");
        model.StageMaterial([bmhp]);
        model.FinalizeMaterial("ACTOR-1", Now);

        // Cannot stage directly after finalized
        model.Invoking(m => m.StageMaterial([bmhp]))
            .Should().Throw<KmoBusinessException>()
            .Which.Code.Should().Be("KMO_INVALID_STATE");
    }

    [Fact]
    public void RepoAndDal_SaveChangesWithStaleVersionOnLocalDb_ShouldThrowConcurrencyConflict()
    {
        var root = FindRepositoryRoot();
        var opCaseSql = File.ReadAllText(Path.Combine(root, "src", "bilreg", "Bilreg.SqlDb", "BedUsageContext", "KamarOperasiFeature", "BILRG_OpCase.sql"));
        var migrationSql = File.ReadAllText(Path.Combine(root, "src", "bilreg", "Bilreg.SqlDb", "BedUsageContext", "KamarOperasiFeature", "BILRG_KMO_OperativeProcedure_P1S02.sql"));

        var dbName = $"KmoMatConc_{Guid.NewGuid():N}";
        const string masterConnStr = "Server=(localdb)\\MSSQLLocalDB;Database=master;Integrated Security=true;TrustServerCertificate=true;";
        var dbConnStr = $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Integrated Security=true;TrustServerCertificate=true;";

        using (var masterConn = new SqlConnection(masterConnStr))
            masterConn.Execute($"CREATE DATABASE [{dbName}];");

        try
        {
            using (var dbConn = new SqlConnection(dbConnStr))
            {
                dbConn.Execute(opCaseSql);
                dbConn.Execute(migrationSql);
            }

            var dal = new OperationMaterialStagingDal(dbConnStr);
            var repo = new OperationMaterialStagingRepo(dal);

            var initial = OperationMaterialStagingModel.CreateNew("ORD-CONC-1", "REG-CONC-1", "ORD-CONC-1");
            initial.StageMaterial([CreateBmhpLine(initial.MaterialId, "L-INIT")]);
            repo.SaveChanges(initial);

            // Simulate two concurrent readers loading MaterialVersion = 1
            var sessionA = repo.LoadByOrderOpId("ORD-CONC-1").GetValueOrDefault()!;
            var sessionB = repo.LoadByOrderOpId("ORD-CONC-1").GetValueOrDefault()!;
            sessionA.MaterialVersion.Should().Be(1);
            sessionB.MaterialVersion.Should().Be(1);

            // Session A commits first (v1 -> v2)
            sessionA.FinalizeMaterial("ACTOR-A", Now);
            repo.SaveChanges(sessionA);
            sessionA.LoadedVersion.Should().Be(2);

            // Session B tries to save stale v1 -> must throw KMO_CONCURRENCY_CONFLICT
            sessionB.StageMaterial([CreateBmhpLine(sessionB.MaterialId, "L-STALE")]);
            var ex = repo.Invoking(r => r.SaveChanges(sessionB))
                .Should().Throw<KmoBusinessException>().Which;
            ex.Code.Should().Be("KMO_CONCURRENCY_CONFLICT");
            ex.StatusCode.Should().Be(409);

            // Verify persisted state remains Session A's finalized v2
            var current = repo.LoadByOrderOpId("ORD-CONC-1").GetValueOrDefault()!;
            current.MaterialVersion.Should().Be(2);
            current.MaterialStatus.Should().Be(KmoMaterialStatusDb.Finalized);
        }
        finally
        {
            using var masterConn = new SqlConnection(masterConnStr);
            masterConn.Execute($"ALTER DATABASE [{dbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{dbName}];");
        }
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "src", "bilreg", "Bilreg.SqlDb")))
            directory = directory.Parent;
        return directory?.FullName ?? throw new DirectoryNotFoundException("b09-bilreg-api repository root not found");
    }
}
