using System.Reflection;
using Bilreg.Api.Authorization;
using Bilreg.Api.Controllers.BedUsageContext.KamarOperasiFeature;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;
using Bilreg.Application.BedUsageContext.WardFeature;
using Bilreg.Application.ChargeContext.TarifFeature;
using Bilreg.Application.Shared.BillingLockFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Infrastructure.BedUsageContext.KamarOperasiFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;
using System.Data.SqlClient;
using Dapper;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature.UseCases;

public class KmoMaterialCommandsTest
{
    private static readonly DateTime Now = new(2026, 12, 11, 10, 0, 0);

    private static KmoCommandContext CreateContext(long version = 0, string idem = "idem-mat-1") =>
        new("ACTOR-01", idem, version, new KmoAuditContext("PelaksanaanOperasi", "material test", "corr-1"));

    private static OrderOpModel CreateOrderOp(string orderOpId = "ORD-1", string tarifId = "TRF-01")
    {
        var pasien = new PasienReff("PAS-1", "Pasien Uji", new DateOnly(1990, 1, 1), "L");
        var reg = new RegReff("REG-1", "PAS-1", "Pasien Uji");
        var dokter = new PpaReff("PPA-1", "Dr. Bedah");
        var tarif = new TarifReff(tarifId, "Appendectomy");
        var layanan = new LayananReff("LYN-OK", "Kamar Operasi");
        return new OrderOpModel(
            orderOpId, Now.AddHours(-2), AuditTrailType.Create("USR-1", Now.AddHours(-2)),
            pasien, reg, Icd10Type.Default, JenisOperasiType.Default, "Appendectomy",
            UrgencyLevelEnum.Elective, tarif, dokter, 60, Now, "-", dokter, layanan);
    }

    private static OpCaseModel CreateOpCase(OrderOpModel orderOp, long version = 0) =>
        new(
            orderOp.OrderOpId, orderOp.ToReff(), orderOp.Pasien, orderOp.NamaOperasi,
            orderOp.Reg, orderOp.UrgencyLevel, ScheduleOpReff.Default, DischargeOpReff.Default,
            new DuranteOpReff(Now.AddHours(-1), new DateTime(3000, 1, 1)),
            OpCaseStateEnum.OpStarted, [], [],
            roomInDate: Now.AddHours(-1),
            aggregateVersion: version);

    private static Mock<IKmoConfigResolver> CreateConfigResolverMock(
        string floorStock = "LYN-FS-OK",
        string depoFarmasi = "LYN-DEPO-OK")
    {
        var mock = new Mock<IKmoConfigResolver>();
        mock.Setup(x => x.ResolveFloorStockLayananId()).Returns(floorStock);
        mock.Setup(x => x.ResolveDepoFarmasiLayananId()).Returns(depoFarmasi);
        return mock;
    }

    [Fact]
    public async Task Stage_StoresBmhpAnestheticImplantAndBloodLines_WithFloorStockDefault()
    {
        var orderOp = CreateOrderOp();
        var opCase = CreateOpCase(orderOp, version: 0);
        OperationMaterialStagingModel? savedStaging = null;

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var materialRepo = new Mock<IOperationMaterialStagingRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var configResolver = CreateConfigResolverMock("LYN-FS-OK", "LYN-DEPO-OK");
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        materialRepo.Setup(x => x.LoadByOrderOpId(orderOp.OrderOpId)).Returns(MayBe<OperationMaterialStagingModel>.None);
        materialRepo.Setup(x => x.SaveChanges(It.IsAny<OperationMaterialStagingModel>()))
            .Callback<OperationMaterialStagingModel>(m => savedStaging = m);
        tglJam.Setup(x => x.Now).Returns(Now);

        var handler = new KmoMaterialStageHandler(
            opCaseRepo.Object, orderOpRepo.Object, materialRepo.Object,
            auditRepo.Object, configResolver.Object, tglJam.Object);

        var cmd = new KmoMaterialStageCommand(
            orderOp.OrderOpId,
            [
                new KmoMaterialLine("L-1", "BMHP", "BRG-GAUZE", 2, "BIAYA_RS", "", null, null, false, null, null),
                new KmoMaterialLine("L-2", "ANESTHETIC", "BRG-PROP", 1, "TAGIH_PASIEN", "", "BATCH-A1", new DateOnly(2027, 6, 1), false, null, null),
                new KmoMaterialLine("L-3", "IMPLANT", "BRG-PLATE", 1, "TAGIH_PASIEN", "LYN-DEPO-OK", "BATCH-IMP1", new DateOnly(2028, 1, 1), false, null, null),
                new KmoMaterialLine("L-4", "BLOOD", null, 2, "BIAYA_RS", "", null, null, true, "PRC", "BAG-991")
            ],
            CreateContext(version: 0, idem: "idem-stage-1"));

        var response = await handler.Handle(cmd, CancellationToken.None);

        response.StatusMaterialUsage.Should().Be("STAGED");
        response.AggregateVersion.Should().Be(1);
        response.MaterialVersion.Should().Be(1);
        savedStaging.Should().NotBeNull();
        savedStaging!.Lines.Should().HaveCount(4);
        savedStaging.Lines.Single(x => x.MaterialLineId == "L-1").SourceServiceId.Should().Be("LYN-FS-OK");
        savedStaging.Lines.Single(x => x.MaterialLineId == "L-2").SourceServiceId.Should().Be("LYN-DEPO-OK");
        savedStaging.Lines.Single(x => x.MaterialLineId == "L-4").IsBlood.Should().BeTrue();
        auditRepo.Verify(x => x.Append(It.Is<OperativeProcedureAuditEntry>(a => a.Action == "MATERIAL_STAGE")), Times.Once);
    }

    [Fact]
    public async Task Finalize_WithoutBatchOrExpiryOnImplantOrAnesthetic_ThrowsTraceabilityIncomplete()
    {
        var orderOp = CreateOrderOp();
        var opCase = CreateOpCase(orderOp, version: 1);
        var staging = OperationMaterialStagingModel.CreateNew(orderOp.OrderOpId, opCase.Reg.RegId, orderOp.OrderOpId);
        staging.StageLines([
            new OperationMaterialLineModel("L-IMP", staging.MaterialId, KmoMaterialLineTypes.Inventory,
                KmoMaterialTypes.Implant, "BRG-IMP", 1, KmoMaterialCostClassifications.TagihPasien,
                "LYN-DEPO-OK", "", OperationMaterialLineModel.DefaultDate)
        ]);

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var materialRepo = new Mock<IOperationMaterialStagingRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var postingPort = new Mock<IKmoMaterialPostingPort>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        auditRepo.Setup(x => x.GetLatestVersion(orderOp.OrderOpId)).Returns(1);
        materialRepo.Setup(x => x.LoadByOrderOpId(orderOp.OrderOpId)).Returns(MayBe.From(staging));

        var handler = new KmoMaterialFinalizeHandler(
            opCaseRepo.Object, orderOpRepo.Object, materialRepo.Object,
            auditRepo.Object, postingPort.Object, tglJam.Object);

        var act = () => handler.Handle(new KmoMaterialFinalizeCommand(orderOp.OrderOpId, CreateContext(version: 1, idem: "idem-fin-1")), CancellationToken.None);

        var ex = await act.Should().ThrowAsync<KmoBusinessException>();
        ex.Which.Code.Should().Be(KmoErrorCodes.ImplantTraceabilityIncomplete);
        ex.Which.StatusCode.Should().Be(422);
        postingPort.VerifyNoOtherCalls();
    }

    [Fact]
    public void BomPrefill_UsesPhysicalPackageQuantitiesAndConfigWithFloorStockFallback()
    {
        var orderOp = CreateOrderOp(tarifId: "TRF-01");
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var tarifRepo = new Mock<ITarifRepo>();
        var tarifBarangRepo = new Mock<ITarifBarangRepo>();
        var configRepo = new Mock<IKmoConfigRepo>();
        var bangsalRepo = new Mock<IBangsalRepo>();
        var layananRepo = new Mock<ILayananRepo>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        tarifRepo.Setup(x => x.LoadEntity(It.IsAny<ITarifKey>()))
            .Returns(MayBe.From(TarifType.Default with { TarifId = "TRF-01", TarifName = "Appendectomy", IsChargeBarang = true }));
        tarifBarangRepo.Setup(x => x.ListData(It.IsAny<ITarifKey>())).Returns([
            new TarifBarangType("TRF-01", 1, "BRG-1", "Benang", "BOX", "Box", 3m)
        ]);
        configRepo.Setup(x => x.GetByKey(KmoConfigKeys.FloorStockLayananId)).Returns((KmoConfigRecord?)null);
        configRepo.Setup(x => x.GetByKey(KmoConfigKeys.DepoFarmasiLayananId)).Returns((KmoConfigRecord?)null);
        bangsalRepo.Setup(x => x.ListData()).Returns([
            new BangsalType("B-OK", "OK Sentral", new RoomCatType("OK", "Kamar Operasi"), new LayananReff("LYN-OK-FALLBACK", "OK"))
        ]);

        var resolver = new KmoConfigResolver(configRepo.Object, bangsalRepo.Object, layananRepo.Object);
        var service = new KmoMaterialBomPrefillService(orderOpRepo.Object, tarifRepo.Object, tarifBarangRepo.Object, resolver);

        var prefill = service.BuildPrefillLines(orderOp.OrderOpId);

        prefill.Should().ContainSingle();
        prefill[0].PhysicalPackageQuantity.Should().Be(3m);
        prefill[0].Classification.Should().Be("TAGIH_PASIEN");
        prefill[0].SourceServiceId.Should().Be("LYN-OK-FALLBACK");
    }

    [Fact]
    public async Task Finalize_PostsDualPathPkAndDu_NeverCallsStockLedgerForBlood_AndIsIdempotentAndDuplicateSafe()
    {
        var orderOp = CreateOrderOp();
        var opCase = CreateOpCase(orderOp, version: 1);
        var staging = OperationMaterialStagingModel.CreateNew(orderOp.OrderOpId, opCase.Reg.RegId, orderOp.OrderOpId);
        staging.StageLines([
            new OperationMaterialLineModel("L-RS", staging.MaterialId, KmoMaterialLineTypes.Inventory,
                KmoMaterialTypes.Bmhp, "BRG-RS", 2, KmoMaterialCostClassifications.BiayaRs,
                "LYN-FS-OK", "", OperationMaterialLineModel.DefaultDate),
            new OperationMaterialLineModel("L-DU", staging.MaterialId, KmoMaterialLineTypes.Inventory,
                KmoMaterialTypes.Implant, "BRG-IMP", 1, KmoMaterialCostClassifications.TagihPasien,
                "LYN-DEPO-OK", "BATCH-1", new DateTime(2028, 1, 1)),
            new OperationMaterialLineModel("L-BLD", staging.MaterialId, KmoMaterialLineTypes.Blood,
                KmoMaterialTypes.Blood, "", 1, KmoMaterialCostClassifications.BiayaRs,
                "", "", OperationMaterialLineModel.DefaultDate, bloodComponent: "PRC", bloodBagNumber: "BAG-1")
        ]);

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var materialRepo = new Mock<IOperationMaterialStagingRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var postingPort = new Mock<IKmoMaterialPostingPort>();
        var tglJam = new Mock<ITglJamProvider>();

        OperativeProcedureAuditEntry? recordedAudit = null;
        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        auditRepo.Setup(x => x.GetLatestVersion(orderOp.OrderOpId)).Returns(() => opCase.AggregateVersion);
        auditRepo.Setup(x => x.FindByIdempotencyKey("idem-fin-1")).Returns(() => recordedAudit);
        auditRepo.Setup(x => x.Append(It.IsAny<OperativeProcedureAuditEntry>()))
            .Callback<OperativeProcedureAuditEntry>(a => recordedAudit = a);
        materialRepo.Setup(x => x.LoadByOrderOpId(orderOp.OrderOpId)).Returns(MayBe.From(staging));
        tglJam.Setup(x => x.Now).Returns(Now);

        postingPort.Setup(x => x.PostPakaiBrgAsync("LYN-FS-OK", "ACTOR-01", It.IsAny<string>(),
                It.Is<IReadOnlyList<KmoPakaiBrgLineRequest>>(l => l.Count == 1 && l[0].BrgId == "BRG-RS"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new KmoPakaiBrgPostResult("PK000001", Now, 10000, 1));
        postingPort.Setup(x => x.EnsureStockAvailableAsync("BRG-IMP", "LYN-DEPO-OK", 1, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        postingPort.Setup(x => x.PostDirectSaleAsync(opCase.Reg.RegId, It.IsAny<string>(), "LYN-DEPO-OK", "ACTOR-01", Now,
                It.Is<IReadOnlyList<KmoDirectSaleLineRequest>>(l => l.Count == 1 && l[0].BrgId == "BRG-IMP"), It.IsAny<CancellationToken>()))
            .ReturnsAsync("DU000001");

        var handler = new KmoMaterialFinalizeHandler(
            opCaseRepo.Object, orderOpRepo.Object, materialRepo.Object,
            auditRepo.Object, postingPort.Object, tglJam.Object);

        var first = await handler.Handle(new KmoMaterialFinalizeCommand(orderOp.OrderOpId, CreateContext(version: 1, idem: "idem-fin-1")), CancellationToken.None);

        first.StatusMaterialUsage.Should().Be("FINALIZED");
        first.PostedPakaiBrgIds.Should().Equal("PK000001");
        first.PostedPenjualanIds.Should().Equal("DU000001");
        staging.Lines.Single(x => x.MaterialLineId == "L-RS").TargetStockLayer.Should().Be("PK");
        staging.Lines.Single(x => x.MaterialLineId == "L-DU").TargetStockLayer.Should().Be("DU");
        staging.Lines.Single(x => x.MaterialLineId == "L-BLD").TargetStockLayer.Should().Be("NON_INVENTORY");

        // Retry with same idempotency key returns cached response without re-posting
        var retry = await handler.Handle(new KmoMaterialFinalizeCommand(orderOp.OrderOpId, CreateContext(version: 1, idem: "idem-fin-1")), CancellationToken.None);
        retry.FromIdempotency.Should().BeTrue();
        postingPort.Verify(x => x.PostPakaiBrgAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<KmoPakaiBrgLineRequest>>(), It.IsAny<CancellationToken>()), Times.Once);
        postingPort.Verify(x => x.PostDirectSaleAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<IReadOnlyList<KmoDirectSaleLineRequest>>(), It.IsAny<CancellationToken>()), Times.Once);

        // Duplicate post with different idempotency key is rejected
        var dupAct = () => handler.Handle(new KmoMaterialFinalizeCommand(orderOp.OrderOpId, CreateContext(version: opCase.AggregateVersion, idem: "idem-fin-2")), CancellationToken.None);
        var dupEx = await dupAct.Should().ThrowAsync<KmoBusinessException>();
        dupEx.Which.StatusCode.Should().Be(409);
    }

    [Fact]
    public async Task Amend_EnforcesBillingLockVersionAndReversalBeforeRepost()
    {
        var orderOp = CreateOrderOp();
        var opCase = CreateOpCase(orderOp, version: 2);
        var staging = OperationMaterialStagingModel.CreateNew(orderOp.OrderOpId, opCase.Reg.RegId, orderOp.OrderOpId);
        var origLine = new OperationMaterialLineModel("L-ORIG", staging.MaterialId, KmoMaterialLineTypes.Inventory,
            KmoMaterialTypes.Bmhp, "BRG-1", 1, KmoMaterialCostClassifications.BiayaRs,
            "LYN-FS-OK", "", OperationMaterialLineModel.DefaultDate,
            targetStockLayer: KmoTargetStockLayers.Pk, postingReference: "PK-OLD-1", isPosted: true);
        staging.StageLines([origLine]);
        staging.MarkFinalized("ACTOR-01", Now.AddMinutes(-10));

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var materialRepo = new Mock<IOperationMaterialStagingRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var configResolver = CreateConfigResolverMock();
        var postingPort = new Mock<IKmoMaterialPostingPort>();
        var billingLock = new Mock<IBillingLockValidationService>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        auditRepo.Setup(x => x.GetLatestVersion(orderOp.OrderOpId)).Returns(2);
        materialRepo.Setup(x => x.LoadByOrderOpId(orderOp.OrderOpId)).Returns(MayBe.From(staging));
        tglJam.Setup(x => x.Now).Returns(Now);

        var callOrder = new List<string>();
        postingPort.Setup(x => x.VoidPakaiBrgAsync("PK-OLD-1", "ACTOR-01", "Koreksi qty", It.IsAny<CancellationToken>()))
            .Callback(() => callOrder.Add("VOID_PK"))
            .Returns(Task.CompletedTask);
        postingPort.Setup(x => x.PostPakaiBrgAsync("LYN-FS-OK", "ACTOR-01", It.IsAny<string>(), It.IsAny<IReadOnlyList<KmoPakaiBrgLineRequest>>(), It.IsAny<CancellationToken>()))
            .Callback(() => callOrder.Add("POST_PK"))
            .ReturnsAsync(new KmoPakaiBrgPostResult("PK-NEW-1", Now, 20000, 1));

        var handler = new KmoMaterialAmendHandler(
            opCaseRepo.Object, orderOpRepo.Object, materialRepo.Object, auditRepo.Object,
            configResolver.Object, postingPort.Object, billingLock.Object, tglJam.Object);

        // Stale version rejected
        var staleAct = () => handler.Handle(new KmoMaterialAmendCommand(
            orderOp.OrderOpId,
            [new KmoMaterialLine("", "BMHP", "BRG-1", 2, "BIAYA_RS", "LYN-FS-OK", null, null, false, null, null)],
            "Koreksi qty", CreateContext(version: 1, idem: "idem-stale")), CancellationToken.None);
        (await staleAct.Should().ThrowAsync<KmoBusinessException>()).Which.StatusCode.Should().Be(409);

        // Locked billing rejected
        billingLock.Setup(x => x.EnsureCanModifyBillingAsync(opCase.Reg.RegId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Tata rekening terkunci."));
        var lockAct = () => handler.Handle(new KmoMaterialAmendCommand(
            orderOp.OrderOpId,
            [new KmoMaterialLine("", "BMHP", "BRG-1", 2, "BIAYA_RS", "LYN-FS-OK", null, null, false, null, null)],
            "Koreksi qty", CreateContext(version: 2, idem: "idem-locked")), CancellationToken.None);
        (await lockAct.Should().ThrowAsync<KmoBusinessException>()).Which.Code.Should().Be("KMO_BILLING_LOCKED");

        // Unlocked succeeds with reversal-before-repost and immutable original posting reference
        billingLock.Setup(x => x.EnsureCanModifyBillingAsync(opCase.Reg.RegId, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var res = await handler.Handle(new KmoMaterialAmendCommand(
            orderOp.OrderOpId,
            [new KmoMaterialLine("", "BMHP", "BRG-1", 2, "BIAYA_RS", "LYN-FS-OK", null, null, false, null, null)],
            "Koreksi qty", CreateContext(version: 2, idem: "idem-amend-1")), CancellationToken.None);

        res.StatusMaterialUsage.Should().Be("AMENDED");
        res.PostedPakaiBrgIds.Should().Equal("PK-NEW-1");
        callOrder.Should().Equal("VOID_PK", "POST_PK");
        origLine.PostingReference.Should().Be("PK-OLD-1");
        origLine.ReversalReference.Should().Be("REV:PK-OLD-1");
        auditRepo.Verify(x => x.Append(It.Is<OperativeProcedureAuditEntry>(a => a.Action == "MATERIAL_AMEND")), Times.Once);
    }

    [Fact]
    public async Task Stage_EnforcesConcurrencyVersionAndIdempotency_AndRejectsFinalizedState()
    {
        var orderOp = CreateOrderOp();
        var opCase = CreateOpCase(orderOp, version: 1);
        var staging = OperationMaterialStagingModel.CreateNew(orderOp.OrderOpId, opCase.Reg.RegId, orderOp.OrderOpId);

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var materialRepo = new Mock<IOperationMaterialStagingRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var configResolver = CreateConfigResolverMock();
        var tglJam = new Mock<ITglJamProvider>();

        OperativeProcedureAuditEntry? recordedAudit = null;
        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        auditRepo.Setup(x => x.GetLatestVersion(orderOp.OrderOpId)).Returns(() => opCase.AggregateVersion);
        auditRepo.Setup(x => x.FindByIdempotencyKey("idem-stage-idemp")).Returns(() => recordedAudit);
        auditRepo.Setup(x => x.Append(It.IsAny<OperativeProcedureAuditEntry>()))
            .Callback<OperativeProcedureAuditEntry>(a => recordedAudit = a);
        materialRepo.Setup(x => x.LoadByOrderOpId(orderOp.OrderOpId)).Returns(MayBe.From(staging));
        tglJam.Setup(x => x.Now).Returns(Now);

        var handler = new KmoMaterialStageHandler(
            opCaseRepo.Object, orderOpRepo.Object, materialRepo.Object,
            auditRepo.Object, configResolver.Object, tglJam.Object);

        var lines = new[]
        {
            new KmoMaterialLine("L-1", "BMHP", "BRG-GAUZE", 2, "BIAYA_RS", "", null, null, false, null, null)
        };

        // Stale version rejected
        var staleAct = () => handler.Handle(
            new KmoMaterialStageCommand(orderOp.OrderOpId, lines, CreateContext(version: 0, idem: "idem-stage-stale")),
            CancellationToken.None);
        var staleEx = await staleAct.Should().ThrowAsync<KmoBusinessException>();
        staleEx.Which.Code.Should().Be("KMO_CONCURRENCY_CONFLICT");
        staleEx.Which.StatusCode.Should().Be(409);

        // First call succeeds
        var first = await handler.Handle(
            new KmoMaterialStageCommand(orderOp.OrderOpId, lines, CreateContext(version: 1, idem: "idem-stage-idemp")),
            CancellationToken.None);
        first.FromIdempotency.Should().BeFalse();
        first.StatusMaterialUsage.Should().Be("STAGED");

        // Idempotent retry returns cached response without re-saving
        var retry = await handler.Handle(
            new KmoMaterialStageCommand(orderOp.OrderOpId, lines, CreateContext(version: 1, idem: "idem-stage-idemp")),
            CancellationToken.None);
        retry.FromIdempotency.Should().BeTrue();
        materialRepo.Verify(x => x.SaveChanges(It.IsAny<OperationMaterialStagingModel>()), Times.Once);

        // Finalized staging cannot be modified via Stage
        staging.MarkFinalized("ACTOR-01", Now);
        var finalizedAct = () => handler.Handle(
            new KmoMaterialStageCommand(orderOp.OrderOpId, lines, CreateContext(version: opCase.AggregateVersion, idem: "idem-stage-after-fin")),
            CancellationToken.None);
        var finalizedEx = await finalizedAct.Should().ThrowAsync<KmoBusinessException>();
        finalizedEx.Which.Code.Should().Be("KMO_INVALID_STATE");
        finalizedEx.Which.StatusCode.Should().Be(409);
    }

    [Fact]
    public async Task Finalize_WhenInsufficientStockOrStaleVersion_ThrowsAndLeavesStagingRetryable()
    {
        var orderOp = CreateOrderOp();
        var opCase = CreateOpCase(orderOp, version: 1);
        var staging = OperationMaterialStagingModel.CreateNew(orderOp.OrderOpId, opCase.Reg.RegId, orderOp.OrderOpId);
        staging.StageLines([
            new OperationMaterialLineModel("L-RS", staging.MaterialId, KmoMaterialLineTypes.Inventory,
                KmoMaterialTypes.Bmhp, "BRG-RS", 5, KmoMaterialCostClassifications.BiayaRs,
                "LYN-FS-OK", "", OperationMaterialLineModel.DefaultDate)
        ]);

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var materialRepo = new Mock<IOperationMaterialStagingRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var postingPort = new Mock<IKmoMaterialPostingPort>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        auditRepo.Setup(x => x.GetLatestVersion(orderOp.OrderOpId)).Returns(1);
        materialRepo.Setup(x => x.LoadByOrderOpId(orderOp.OrderOpId)).Returns(MayBe.From(staging));
        tglJam.Setup(x => x.Now).Returns(Now);

        var handler = new KmoMaterialFinalizeHandler(
            opCaseRepo.Object, orderOpRepo.Object, materialRepo.Object,
            auditRepo.Object, postingPort.Object, tglJam.Object);

        // Stale version rejected before posting
        var staleAct = () => handler.Handle(
            new KmoMaterialFinalizeCommand(orderOp.OrderOpId, CreateContext(version: 0, idem: "idem-fin-stale")),
            CancellationToken.None);
        (await staleAct.Should().ThrowAsync<KmoBusinessException>()).Which.Code.Should().Be("KMO_CONCURRENCY_CONFLICT");
        postingPort.VerifyNoOtherCalls();

        // Insufficient stock throws KMO_MATERIAL_INSUFFICIENT_STOCK and leaves staging intact
        postingPort.Setup(x => x.PostPakaiBrgAsync("LYN-FS-OK", "ACTOR-01", It.IsAny<string>(),
                It.IsAny<IReadOnlyList<KmoPakaiBrgLineRequest>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KmoBusinessException(
                KmoErrorCodes.MaterialInsufficientStock,
                "Stok barang 'BRG-RS' tidak mencukupi.",
                422));

        var stockAct = () => handler.Handle(
            new KmoMaterialFinalizeCommand(orderOp.OrderOpId, CreateContext(version: 1, idem: "idem-fin-stock")),
            CancellationToken.None);
        var stockEx = await stockAct.Should().ThrowAsync<KmoBusinessException>();
        stockEx.Which.Code.Should().Be(KmoErrorCodes.MaterialInsufficientStock);
        stockEx.Which.StatusCode.Should().Be(422);

        staging.MaterialStatus.Should().Be(KmoMaterialStatusDb.Staged);
        materialRepo.Verify(x => x.SaveChanges(It.IsAny<OperationMaterialStagingModel>()), Times.Never);
        opCaseRepo.Verify(x => x.SaveChanges(It.IsAny<OpCaseModel>()), Times.Never);
        auditRepo.Verify(x => x.Append(It.IsAny<OperativeProcedureAuditEntry>()), Times.Never);
    }

    [Fact]
    public async Task Amend_ReversesBothPkAndDuBeforeRepost_AndIsIdempotent()
    {
        var orderOp = CreateOrderOp();
        var opCase = CreateOpCase(orderOp, version: 2);
        var staging = OperationMaterialStagingModel.CreateNew(orderOp.OrderOpId, opCase.Reg.RegId, orderOp.OrderOpId);
        staging.StageLines([
            new OperationMaterialLineModel("L-PK", staging.MaterialId, KmoMaterialLineTypes.Inventory,
                KmoMaterialTypes.Bmhp, "BRG-1", 1, KmoMaterialCostClassifications.BiayaRs,
                "LYN-FS-OK", "", OperationMaterialLineModel.DefaultDate,
                targetStockLayer: KmoTargetStockLayers.Pk, postingReference: "PK-OLD-1", isPosted: true),
            new OperationMaterialLineModel("L-DU", staging.MaterialId, KmoMaterialLineTypes.Inventory,
                KmoMaterialTypes.Implant, "BRG-IMP", 1, KmoMaterialCostClassifications.TagihPasien,
                "LYN-DEPO-OK", "B-1", new DateTime(2028, 1, 1),
                targetStockLayer: KmoTargetStockLayers.Du, postingReference: "DU-OLD-1", isPosted: true)
        ]);
        staging.MarkFinalized("ACTOR-01", Now.AddMinutes(-10));

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var materialRepo = new Mock<IOperationMaterialStagingRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var configResolver = CreateConfigResolverMock();
        var postingPort = new Mock<IKmoMaterialPostingPort>();
        var billingLock = new Mock<IBillingLockValidationService>();
        var tglJam = new Mock<ITglJamProvider>();

        OperativeProcedureAuditEntry? recordedAudit = null;
        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        auditRepo.Setup(x => x.GetLatestVersion(orderOp.OrderOpId)).Returns(() => opCase.AggregateVersion);
        auditRepo.Setup(x => x.FindByIdempotencyKey("idem-amend-dual")).Returns(() => recordedAudit);
        auditRepo.Setup(x => x.Append(It.IsAny<OperativeProcedureAuditEntry>()))
            .Callback<OperativeProcedureAuditEntry>(a => recordedAudit = a);
        materialRepo.Setup(x => x.LoadByOrderOpId(orderOp.OrderOpId)).Returns(MayBe.From(staging));
        billingLock.Setup(x => x.EnsureCanModifyBillingAsync(opCase.Reg.RegId, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        tglJam.Setup(x => x.Now).Returns(Now);

        var callOrder = new List<string>();
        postingPort.Setup(x => x.VoidPakaiBrgAsync("PK-OLD-1", "ACTOR-01", "Koreksi dual", It.IsAny<CancellationToken>()))
            .Callback(() => callOrder.Add("VOID_PK"))
            .Returns(Task.CompletedTask);
        postingPort.Setup(x => x.VoidDirectSaleAsync("DU-OLD-1", "ACTOR-01", "Koreksi dual", Now, It.IsAny<CancellationToken>()))
            .Callback(() => callOrder.Add("VOID_DU"))
            .Returns(Task.CompletedTask);
        postingPort.Setup(x => x.EnsureStockAvailableAsync("BRG-IMP", "LYN-DEPO-OK", 2, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        postingPort.Setup(x => x.PostDirectSaleAsync(opCase.Reg.RegId, It.IsAny<string>(), "LYN-DEPO-OK", "ACTOR-01", Now,
                It.IsAny<IReadOnlyList<KmoDirectSaleLineRequest>>(), It.IsAny<CancellationToken>()))
            .Callback(() => callOrder.Add("POST_DU"))
            .ReturnsAsync("DU-NEW-1");

        var handler = new KmoMaterialAmendHandler(
            opCaseRepo.Object, orderOpRepo.Object, materialRepo.Object, auditRepo.Object,
            configResolver.Object, postingPort.Object, billingLock.Object, tglJam.Object);

        var cmd = new KmoMaterialAmendCommand(
            orderOp.OrderOpId,
            [new KmoMaterialLine("", "IMPLANT", "BRG-IMP", 2, "TAGIH_PASIEN", "LYN-DEPO-OK", "B-2", new DateOnly(2028, 6, 1), false, null, null)],
            "Koreksi dual",
            CreateContext(version: 2, idem: "idem-amend-dual"));

        var first = await handler.Handle(cmd, CancellationToken.None);
        first.FromIdempotency.Should().BeFalse();
        first.StatusMaterialUsage.Should().Be("AMENDED");
        first.PostedPenjualanIds.Should().Equal("DU-NEW-1");
        callOrder.Should().Equal("VOID_PK", "VOID_DU", "POST_DU");

        var retry = await handler.Handle(cmd, CancellationToken.None);
        retry.FromIdempotency.Should().BeTrue();
        postingPort.Verify(x => x.VoidPakaiBrgAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
        postingPort.Verify(x => x.VoidDirectSaleAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
        postingPort.Verify(x => x.PostDirectSaleAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<IReadOnlyList<KmoDirectSaleLineRequest>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Reversal_ReversesPkAndDu_EnforcesBillingLockVersionReasonState_AndIsIdempotent()
    {
        var orderOp = CreateOrderOp();
        var opCase = CreateOpCase(orderOp, version: 2);
        var staging = OperationMaterialStagingModel.CreateNew(orderOp.OrderOpId, opCase.Reg.RegId, orderOp.OrderOpId);
        var pkLine = new OperationMaterialLineModel("L-PK", staging.MaterialId, KmoMaterialLineTypes.Inventory,
            KmoMaterialTypes.Bmhp, "BRG-1", 1, KmoMaterialCostClassifications.BiayaRs,
            "LYN-FS-OK", "", OperationMaterialLineModel.DefaultDate,
            targetStockLayer: KmoTargetStockLayers.Pk, postingReference: "PK-100", isPosted: true);
        var duLine = new OperationMaterialLineModel("L-DU", staging.MaterialId, KmoMaterialLineTypes.Inventory,
            KmoMaterialTypes.Implant, "BRG-IMP", 1, KmoMaterialCostClassifications.TagihPasien,
            "LYN-DEPO-OK", "B-1", new DateTime(2028, 1, 1),
            targetStockLayer: KmoTargetStockLayers.Du, postingReference: "DU-100", isPosted: true);
        staging.StageLines([pkLine, duLine]);

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var materialRepo = new Mock<IOperationMaterialStagingRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var postingPort = new Mock<IKmoMaterialPostingPort>();
        var billingLock = new Mock<IBillingLockValidationService>();
        var tglJam = new Mock<ITglJamProvider>();

        OperativeProcedureAuditEntry? recordedAudit = null;
        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        auditRepo.Setup(x => x.GetLatestVersion(orderOp.OrderOpId)).Returns(() => opCase.AggregateVersion);
        auditRepo.Setup(x => x.FindByIdempotencyKey("idem-rev-1")).Returns(() => recordedAudit);
        auditRepo.Setup(x => x.Append(It.IsAny<OperativeProcedureAuditEntry>()))
            .Callback<OperativeProcedureAuditEntry>(a => recordedAudit = a);
        materialRepo.Setup(x => x.LoadByOrderOpId(orderOp.OrderOpId)).Returns(MayBe.From(staging));
        tglJam.Setup(x => x.Now).Returns(Now);

        var handler = new KmoMaterialReversalHandler(
            opCaseRepo.Object, orderOpRepo.Object, materialRepo.Object, auditRepo.Object,
            postingPort.Object, billingLock.Object, tglJam.Object);

        // Missing reason rejected
        var reasonAct = () => handler.Handle(
            new KmoMaterialReversalCommand(orderOp.OrderOpId, "   ", CreateContext(version: 2, idem: "idem-rev-reason")),
            CancellationToken.None);
        (await reasonAct.Should().ThrowAsync<KmoBusinessException>()).Which.Code.Should().Be("KMO_INVALID_REASON");

        // Stale version rejected
        var staleAct = () => handler.Handle(
            new KmoMaterialReversalCommand(orderOp.OrderOpId, "Batal pakai", CreateContext(version: 1, idem: "idem-rev-stale")),
            CancellationToken.None);
        (await staleAct.Should().ThrowAsync<KmoBusinessException>()).Which.Code.Should().Be("KMO_CONCURRENCY_CONFLICT");

        // Invalid state (STAGED, not FINALIZED/AMENDED) rejected
        billingLock.Setup(x => x.EnsureCanModifyBillingAsync(opCase.Reg.RegId, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var stateAct = () => handler.Handle(
            new KmoMaterialReversalCommand(orderOp.OrderOpId, "Batal pakai", CreateContext(version: 2, idem: "idem-rev-state")),
            CancellationToken.None);
        (await stateAct.Should().ThrowAsync<KmoBusinessException>()).Which.Code.Should().Be("KMO_INVALID_STATE");

        // Finalize staging, then test billing lock rejection
        staging.MarkFinalized("ACTOR-01", Now.AddMinutes(-5));
        billingLock.Setup(x => x.EnsureCanModifyBillingAsync(opCase.Reg.RegId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Billing locked"));
        var lockAct = () => handler.Handle(
            new KmoMaterialReversalCommand(orderOp.OrderOpId, "Batal pakai", CreateContext(version: 2, idem: "idem-rev-locked")),
            CancellationToken.None);
        (await lockAct.Should().ThrowAsync<KmoBusinessException>()).Which.Code.Should().Be("KMO_BILLING_LOCKED");

        // Unlocked billing succeeds: voids PK and DU, transitions back to STAGED, records audit
        billingLock.Setup(x => x.EnsureCanModifyBillingAsync(opCase.Reg.RegId, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var cmd = new KmoMaterialReversalCommand(orderOp.OrderOpId, "Batal pakai", CreateContext(version: 2, idem: "idem-rev-1"));
        var first = await handler.Handle(cmd, CancellationToken.None);

        first.FromIdempotency.Should().BeFalse();
        first.StatusMaterialUsage.Should().Be("STAGED");
        staging.MaterialStatus.Should().Be(KmoMaterialStatusDb.Staged);
        pkLine.ReversalReference.Should().Be("REV:PK-100");
        duLine.ReversalReference.Should().Be("REV:DU-100");
        postingPort.Verify(x => x.VoidPakaiBrgAsync("PK-100", "ACTOR-01", "Batal pakai", It.IsAny<CancellationToken>()), Times.Once);
        postingPort.Verify(x => x.VoidDirectSaleAsync("DU-100", "ACTOR-01", "Batal pakai", Now, It.IsAny<CancellationToken>()), Times.Once);
        materialRepo.Verify(x => x.SaveChanges(staging), Times.Once);
        opCaseRepo.Verify(x => x.SaveChanges(opCase), Times.Once);
        auditRepo.Verify(x => x.Append(It.Is<OperativeProcedureAuditEntry>(a => a.Action == "MATERIAL_REVERSAL")), Times.Once);

        // Idempotent retry returns cached response without re-voiding
        var retry = await handler.Handle(cmd, CancellationToken.None);
        retry.FromIdempotency.Should().BeTrue();
        postingPort.Verify(x => x.VoidPakaiBrgAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
        postingPort.Verify(x => x.VoidDirectSaleAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void OperationController_ExposesSeparateMaterialRoutesAndPolicies()
    {
        var type = typeof(OperationController);

        AssertRouteAndPolicy(type, nameof(OperationController.MaterialStage), "Material/Stage", KmoAuthorizationPolicies.MaterialPolicy);
        AssertRouteAndPolicy(type, nameof(OperationController.MaterialFinalize), "Material/Finalize", KmoAuthorizationPolicies.MaterialPolicy);
        AssertRouteAndPolicy(type, nameof(OperationController.MaterialAmend), "Material/Amend", KmoAuthorizationPolicies.SupervisorOverridePolicy);
        AssertRouteAndPolicy(type, nameof(OperationController.MaterialReversal), "Material/Reversal", KmoAuthorizationPolicies.SupervisorOverridePolicy);
    }

    private static void AssertRouteAndPolicy(Type controllerType, string methodName, string expectedRoute, string expectedPolicy)
    {
        var method = controllerType.GetMethod(methodName);
        method.Should().NotBeNull();
        method!.GetCustomAttribute<HttpPostAttribute>().Should().NotBeNull();
        method.GetCustomAttribute<RouteAttribute>()!.Template.Should().Be(expectedRoute);
        method.GetCustomAttribute<AuthorizeAttribute>()!.Policy.Should().Be(expectedPolicy);
    }

    [Fact]
    public void Repo_RoundTripsAllMaterialTypes_AndEnforcesTraceabilityOnReload()
    {
        var dal = new InMemoryOperationMaterialStagingDal();
        var repo = new OperationMaterialStagingRepo(dal);

        // 1. Stage all 5 MaterialTypes without batch/expiry on traceable types
        var staging = OperationMaterialStagingModel.CreateNew("ORD-RT-1", "REG-RT-1", "ORD-RT-1");
        staging.StageLines([
            new OperationMaterialLineModel("L-BMHP", staging.MaterialId, KmoMaterialLineTypes.Inventory,
                KmoMaterialTypes.Bmhp, "BRG-BMHP", 2, KmoMaterialCostClassifications.BiayaRs,
                "LYN-FS-OK", "", OperationMaterialLineModel.DefaultDate),
            new OperationMaterialLineModel("L-ANES", staging.MaterialId, KmoMaterialLineTypes.Inventory,
                KmoMaterialTypes.Anesthetic, "BRG-ANES", 1, KmoMaterialCostClassifications.TagihPasien,
                "LYN-DEPO-OK", "", OperationMaterialLineModel.DefaultDate),
            new OperationMaterialLineModel("L-NARC", staging.MaterialId, KmoMaterialLineTypes.Inventory,
                KmoMaterialTypes.Narcotic, "BRG-NARC", 1, KmoMaterialCostClassifications.TagihPasien,
                "LYN-DEPO-OK", "", OperationMaterialLineModel.DefaultDate),
            new OperationMaterialLineModel("L-IMP", staging.MaterialId, KmoMaterialLineTypes.Inventory,
                KmoMaterialTypes.Implant, "BRG-IMP", 1, KmoMaterialCostClassifications.TagihPasien,
                "LYN-DEPO-OK", "", OperationMaterialLineModel.DefaultDate),
            new OperationMaterialLineModel("L-BLD", staging.MaterialId, KmoMaterialLineTypes.Blood,
                KmoMaterialTypes.Blood, "", 2, KmoMaterialCostClassifications.BiayaRs,
                "", "", OperationMaterialLineModel.DefaultDate, bloodComponent: "PRC", bloodBagNumber: "BAG-RT-1")
        ]);

        repo.SaveChanges(staging);

        var reloadedIncomplete = repo.LoadByOrderOpId("ORD-RT-1").GetValueOrDefault();
        reloadedIncomplete.Should().NotBeNull();
        reloadedIncomplete!.Lines.Select(x => (x.MaterialLineId, x.MaterialType)).Should().BeEquivalentTo([
            ("L-BMHP", KmoMaterialTypes.Bmhp),
            ("L-ANES", KmoMaterialTypes.Anesthetic),
            ("L-NARC", KmoMaterialTypes.Narcotic),
            ("L-IMP", KmoMaterialTypes.Implant),
            ("L-BLD", KmoMaterialTypes.Blood)
        ]);

        var act = () => reloadedIncomplete.ValidateForFinalize();
        var ex = act.Should().Throw<KmoBusinessException>().Which;
        ex.Code.Should().Be(KmoErrorCodes.ImplantTraceabilityIncomplete);

        // 2. Stage with mandatory PhysicalNoBatch & PhysicalTglEd and verify round-trip passes
        reloadedIncomplete.StageLines([
            new OperationMaterialLineModel("L-BMHP", reloadedIncomplete.MaterialId, KmoMaterialLineTypes.Inventory,
                KmoMaterialTypes.Bmhp, "BRG-BMHP", 2, KmoMaterialCostClassifications.BiayaRs,
                "LYN-FS-OK", "", OperationMaterialLineModel.DefaultDate),
            new OperationMaterialLineModel("L-ANES", reloadedIncomplete.MaterialId, KmoMaterialLineTypes.Inventory,
                KmoMaterialTypes.Anesthetic, "BRG-ANES", 1, KmoMaterialCostClassifications.TagihPasien,
                "LYN-DEPO-OK", "B-ANES-1", new DateTime(2027, 6, 1)),
            new OperationMaterialLineModel("L-NARC", reloadedIncomplete.MaterialId, KmoMaterialLineTypes.Inventory,
                KmoMaterialTypes.Narcotic, "BRG-NARC", 1, KmoMaterialCostClassifications.TagihPasien,
                "LYN-DEPO-OK", "B-NARC-1", new DateTime(2027, 9, 1)),
            new OperationMaterialLineModel("L-IMP", reloadedIncomplete.MaterialId, KmoMaterialLineTypes.Inventory,
                KmoMaterialTypes.Implant, "BRG-IMP", 1, KmoMaterialCostClassifications.TagihPasien,
                "LYN-DEPO-OK", "B-IMP-1", new DateTime(2028, 1, 1)),
            new OperationMaterialLineModel("L-BLD", reloadedIncomplete.MaterialId, KmoMaterialLineTypes.Blood,
                KmoMaterialTypes.Blood, "", 2, KmoMaterialCostClassifications.BiayaRs,
                "", "", OperationMaterialLineModel.DefaultDate, bloodComponent: "PRC", bloodBagNumber: "BAG-RT-1")
        ]);

        repo.SaveChanges(reloadedIncomplete);

        var reloadedComplete = repo.LoadByOrderOpId("ORD-RT-1").GetValueOrDefault();
        reloadedComplete.Should().NotBeNull();
        reloadedComplete!.Invoking(x => x.ValidateForFinalize()).Should().NotThrow();
        reloadedComplete.Lines.Single(x => x.MaterialLineId == "L-IMP").MaterialType.Should().Be(KmoMaterialTypes.Implant);
        reloadedComplete.Lines.Single(x => x.MaterialLineId == "L-ANES").MaterialType.Should().Be(KmoMaterialTypes.Anesthetic);
        reloadedComplete.Lines.Single(x => x.MaterialLineId == "L-NARC").MaterialType.Should().Be(KmoMaterialTypes.Narcotic);
        reloadedComplete.Lines.Single(x => x.MaterialLineId == "L-BMHP").MaterialType.Should().Be(KmoMaterialTypes.Bmhp);
        reloadedComplete.Lines.Single(x => x.MaterialLineId == "L-BLD").MaterialType.Should().Be(KmoMaterialTypes.Blood);
    }

    [Fact]
    public void DalAndRepo_RoundTripAllMaterialTypes_OnLocalDbSqlServer()
    {
        var root = FindRepositoryRoot();
        var opCaseSql = File.ReadAllText(Path.Combine(root, "src", "bilreg", "Bilreg.SqlDb", "BedUsageContext", "KamarOperasiFeature", "BILRG_OpCase.sql"));
        var migrationSql = File.ReadAllText(Path.Combine(root, "src", "bilreg", "Bilreg.SqlDb", "BedUsageContext", "KamarOperasiFeature", "BILRG_KMO_OperativeProcedure_P1S02.sql"));

        var dbName = $"KmoMaterialRt_{Guid.NewGuid():N}";
        const string masterConnStr = "Server=(localdb)\\MSSQLLocalDB;Database=master;Integrated Security=true;TrustServerCertificate=true;";
        var dbConnStr = $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Integrated Security=true;TrustServerCertificate=true;";

        using (var masterConn = new SqlConnection(masterConnStr))
        {
            masterConn.Execute($"CREATE DATABASE [{dbName}];");
        }

        try
        {
            using (var dbConn = new SqlConnection(dbConnStr))
            {
                dbConn.Execute(opCaseSql);
                dbConn.Execute(migrationSql);
            }

            var dal = new OperationMaterialStagingDal(dbConnStr);
            var repo = new OperationMaterialStagingRepo(dal);

            var staging = OperationMaterialStagingModel.CreateNew("ORD-SQL-1", "REG-SQL-1", "ORD-SQL-1");
            staging.StageLines([
                new OperationMaterialLineModel("LS-BMHP", staging.MaterialId, KmoMaterialLineTypes.Inventory,
                    KmoMaterialTypes.Bmhp, "BRG-1", 2, KmoMaterialCostClassifications.BiayaRs,
                    "LYN-FS", "", OperationMaterialLineModel.DefaultDate),
                new OperationMaterialLineModel("LS-ANES", staging.MaterialId, KmoMaterialLineTypes.Inventory,
                    KmoMaterialTypes.Anesthetic, "BRG-2", 1, KmoMaterialCostClassifications.TagihPasien,
                    "LYN-DEPO", "", OperationMaterialLineModel.DefaultDate),
                new OperationMaterialLineModel("LS-NARC", staging.MaterialId, KmoMaterialLineTypes.Inventory,
                    KmoMaterialTypes.Narcotic, "BRG-3", 1, KmoMaterialCostClassifications.TagihPasien,
                    "LYN-DEPO", "", OperationMaterialLineModel.DefaultDate),
                new OperationMaterialLineModel("LS-IMP", staging.MaterialId, KmoMaterialLineTypes.Inventory,
                    KmoMaterialTypes.Implant, "BRG-4", 1, KmoMaterialCostClassifications.TagihPasien,
                    "LYN-DEPO", "", OperationMaterialLineModel.DefaultDate),
                new OperationMaterialLineModel("LS-BLD", staging.MaterialId, KmoMaterialLineTypes.Blood,
                    KmoMaterialTypes.Blood, "", 1, KmoMaterialCostClassifications.BiayaRs,
                    "", "", OperationMaterialLineModel.DefaultDate, bloodComponent: "PRC", bloodBagNumber: "BAG-SQL-1")
            ]);

            repo.SaveChanges(staging);

            var reloaded = repo.LoadByOrderOpId("ORD-SQL-1").GetValueOrDefault();
            reloaded.Should().NotBeNull();
            reloaded!.Lines.Select(x => (x.MaterialLineId, x.MaterialType)).Should().BeEquivalentTo([
                ("LS-BMHP", KmoMaterialTypes.Bmhp),
                ("LS-ANES", KmoMaterialTypes.Anesthetic),
                ("LS-NARC", KmoMaterialTypes.Narcotic),
                ("LS-IMP", KmoMaterialTypes.Implant),
                ("LS-BLD", KmoMaterialTypes.Blood)
            ]);

            var ex = reloaded.Invoking(x => x.ValidateForFinalize())
                .Should().Throw<KmoBusinessException>().Which;
            ex.Code.Should().Be(KmoErrorCodes.ImplantTraceabilityIncomplete);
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

    private sealed class InMemoryOperationMaterialStagingDal : IOperationMaterialStagingDal
    {
        private OperationMaterialStagingDto? _header;
        private List<OperationMaterialLineDto> _lines = [];

        public OperationMaterialStagingDto? GetHeaderByOrderOpId(string orderOpId) =>
            _header is not null && _header.OrderOpId == orderOpId ? _header : null;

        public IReadOnlyList<OperationMaterialLineDto> ListLines(string materialId) =>
            _lines.Where(x => x.MaterialId == materialId).ToList();

        public void Save(OperationMaterialStagingDto header, IReadOnlyList<OperationMaterialLineDto> lines)
        {
            _header = header;
            _lines = lines.ToList();
        }
    }
}
