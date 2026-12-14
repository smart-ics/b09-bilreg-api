using System.Reflection;
using Bilreg.Api.Authorization;
using Bilreg.Api.Controllers.BedUsageContext.KamarOperasiFeature;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;
using Bilreg.Application.BedUsageContext.WardFeature;
using Bilreg.Application.PaymentContext.TataRekeningFeature;
using Bilreg.Application.PaymentContext.TataRekeningFeature.UseCases;
using Bilreg.Application.Shared;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.PaymentContext.TataRekeningFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature.UseCases;

public class KmoPacuAndEmrCommandsTest
{
    private static readonly DateTime Now = new(2026, 12, 11, 14, 0, 0);

    private static KmoCommandContext CreateContext(long version = 0, string idem = "idem-pacu-1", string actor = "PACU-01") =>
        new(actor, idem, version, new KmoAuditContext("PelaksanaanOperasi", "pacu test", "corr-pacu-1"));

    private static OrderOpModel CreateOrderOp(
        string orderOpId = "ORD-P1",
        string regId = "REG-P1",
        PostOpCareUnitEnum postOpCareUnit = PostOpCareUnitEnum.Ward)
    {
        var pasien = new PasienReff("PAS-1", "Pasien PACU", new DateOnly(1990, 1, 1), "L");
        var reg = new RegReff(regId, "PAS-1", "Pasien PACU");
        var dokter = new PpaReff("PPA-DOC-1", "Dr. Bedah");
        var tarif = new TarifReff("TRF-01", "Appendectomy");
        var layanan = new LayananReff("LYN-OK", "Kamar Operasi");
        return new OrderOpModel(
            orderOpId, Now.AddHours(-3), AuditTrailType.Create("USR-1", Now.AddHours(-3)),
            pasien, reg, Icd10Type.Default, JenisOperasiType.Default, "Appendectomy",
            UrgencyLevelEnum.Elective, tarif, dokter, 60, Now.AddHours(-2), "-", dokter, layanan,
            postOpCareUnit: postOpCareUnit);
    }

    private static OpCaseModel CreateOpCase(
        OrderOpModel orderOp,
        OpCaseStateEnum state = OpCaseStateEnum.RecoveryStarted,
        string statusMaterial = KmoMaterialStatusDb.NoMaterial,
        string statusEmr = "NOT_STARTED",
        string emrRef = "",
        long version = 0) =>
        new(
            orderOp.OrderOpId, orderOp.ToReff(), orderOp.Pasien, orderOp.NamaOperasi,
            orderOp.Reg, orderOp.UrgencyLevel, ScheduleOpReff.Default, DischargeOpReff.Default,
            new DuranteOpReff(Now.AddHours(-2), Now.AddHours(-1)),
            state, [], [],
            statusMaterialUsage: statusMaterial,
            statusBilling: "BILLED",
            statusEmr: statusEmr,
            roomInDate: Now.AddHours(-2),
            roomOutDate: Now.AddHours(-1),
            emrReferenceId: emrRef,
            aggregateVersion: version);

    private static OperationMaterialStagingModel CreateStagedMaterial(
        string orderOpId,
        string regId,
        string materialType = KmoMaterialTypes.Implant,
        string physicalNoBatch = "BATCH-01",
        DateTime? physicalTglEd = null)
    {
        var staging = OperationMaterialStagingModel.CreateNew(orderOpId, regId, orderOpId);
        staging.StageLines([
            new OperationMaterialLineModel(
                materialLineId: "LINE-1",
                materialId: staging.MaterialId,
                lineType: KmoMaterialLineTypes.Inventory,
                materialType: materialType,
                brgId: "BRG-IMP-1",
                quantity: 1,
                costClassification: KmoMaterialCostClassifications.TagihPasien,
                sourceServiceId: "LYN-DEPO-OK",
                physicalNoBatch: physicalNoBatch,
                physicalTglEd: physicalTglEd ?? new DateTime(2028, 12, 31))
        ]);
        return staging;
    }

    [Fact]
    public async Task PacuProgress_SavesRecoveryNotesAndTransferDestination_DuringRecoveryStarted()
    {
        var orderOp = CreateOrderOp();
        var opCase = CreateOpCase(orderOp, OpCaseStateEnum.RecoveryStarted, version: 2);
        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var kamarRepo = new Mock<IKamarRepo>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        auditRepo.Setup(x => x.GetLatestVersion(orderOp.OrderOpId)).Returns(2);
        kamarRepo.Setup(x => x.LoadEntity(It.IsAny<IKamarKey>()))
            .Returns(MayBe.From(new KamarType("KMR-01", "Mawar 01", new BangsalReff("B-1", "Bangsal"), new KelasReff("K-1", "Kelas 1"))));
        tglJam.Setup(x => x.Now).Returns(Now);

        var handler = new KmoPacuProgressHandler(
            opCaseRepo.Object, orderOpRepo.Object, auditRepo.Object, tglJam.Object, kamarRepo.Object);

        var res = await handler.Handle(
            new KmoPacuProgressCommand(orderOp.OrderOpId, "Pasien sadar baik, hemodinamik stabil", KmoPacuDestination.InpatientWard, "KMR-01", CreateContext(2)),
            CancellationToken.None);

        res.State.Should().Be(KmoOperationState.RecoveryStarted);
        res.AggregateVersion.Should().Be(3);
        var savedPacu = opCase.GetPacuProgress();
        savedPacu.RecoveryNotes.Should().Be("Pasien sadar baik, hemodinamik stabil");
        savedPacu.TransferDestination.Should().Be(nameof(KmoPacuDestination.InpatientWard));
        savedPacu.KamarId.Should().Be("KMR-01");
        opCaseRepo.Verify(x => x.SaveChanges(opCase), Times.Once);
        auditRepo.Verify(x => x.Append(It.Is<OperativeProcedureAuditEntry>(a => a.Action == "PACU_PROGRESS")), Times.Once);
    }

    [Fact]
    public async Task PacuProgress_Blocks_WhenNotRecoveryStarted()
    {
        var orderOp = CreateOrderOp();
        var opCase = CreateOpCase(orderOp, OpCaseStateEnum.OpStarted, version: 1);
        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        auditRepo.Setup(x => x.GetLatestVersion(orderOp.OrderOpId)).Returns(1);

        var handler = new KmoPacuProgressHandler(opCaseRepo.Object, orderOpRepo.Object, auditRepo.Object, tglJam.Object);

        var act = () => handler.Handle(
            new KmoPacuProgressCommand(orderOp.OrderOpId, "Observasi", KmoPacuDestination.RecoveryRoom, null, CreateContext(1)),
            CancellationToken.None);

        var ex = await act.Should().ThrowAsync<KmoBusinessException>();
        ex.Which.Code.Should().Be("KMO_INVALID_STATE");
        ex.Which.StatusCode.Should().Be(409);
    }

    [Fact]
    public async Task Discharge_BlocksUnfinishedMaterial_WithKmoMaterialNotFinalized()
    {
        var orderOp = CreateOrderOp();
        var opCase = CreateOpCase(orderOp, OpCaseStateEnum.RecoveryStarted, KmoMaterialStatusDb.Staged, version: 1);
        var staging = CreateStagedMaterial(orderOp.OrderOpId, orderOp.Reg.RegId);

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var dischargeRepo = new Mock<IDischargeOpRepo>();
        var kamarRepo = new Mock<IKamarRepo>();
        var materialRepo = new Mock<IOperationMaterialStagingRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        materialRepo.Setup(x => x.LoadByOrderOpId(orderOp.OrderOpId)).Returns(MayBe.From(staging));
        auditRepo.Setup(x => x.GetLatestVersion(orderOp.OrderOpId)).Returns(1);

        var handler = new KmoDischargeHandler(
            opCaseRepo.Object, orderOpRepo.Object, dischargeRepo.Object, kamarRepo.Object,
            materialRepo.Object, auditRepo.Object, tglJam.Object);

        var act = () => handler.Handle(
            new KmoDischargeCommand(orderOp.OrderOpId, CreateContext(1), KamarId: "KMR-01"),
            CancellationToken.None);

        var ex = await act.Should().ThrowAsync<KmoBusinessException>();
        ex.Which.Code.Should().Be(KmoErrorCodes.MaterialNotFinalized);
        ex.Which.StatusCode.Should().Be(422);
        dischargeRepo.Verify(x => x.SaveChanges(It.IsAny<DischargeOpModel>()), Times.Never);
    }

    [Fact]
    public async Task Discharge_Odc_SupportsOptionalKamarId_AndEmrPendingDoesNotBlock()
    {
        var orderOp = CreateOrderOp();
        var opCase = CreateOpCase(
            orderOp,
            OpCaseStateEnum.RecoveryStarted,
            statusMaterial: KmoMaterialStatusDb.NoMaterial,
            statusEmr: "PENDING_EMR_SIGNOFF",
            version: 1);
        opCase.SavePacuProgress("ODC stabil", nameof(KmoPacuDestination.Odc), null);

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var dischargeRepo = new Mock<IDischargeOpRepo>();
        var kamarRepo = new Mock<IKamarRepo>();
        var materialRepo = new Mock<IOperationMaterialStagingRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        materialRepo.Setup(x => x.LoadByOrderOpId(orderOp.OrderOpId)).Returns(MayBe<OperationMaterialStagingModel>.None);
        auditRepo.Setup(x => x.GetLatestVersion(orderOp.OrderOpId)).Returns(2);
        tglJam.Setup(x => x.Now).Returns(Now);

        DischargeOpModel? savedDischarge = null;
        dischargeRepo.Setup(x => x.SaveChanges(It.IsAny<DischargeOpModel>())).Callback<DischargeOpModel>(d => savedDischarge = d);

        var handler = new KmoDischargeHandler(
            opCaseRepo.Object, orderOpRepo.Object, dischargeRepo.Object, kamarRepo.Object,
            materialRepo.Object, auditRepo.Object, tglJam.Object);

        var res = await handler.Handle(
            new KmoDischargeCommand(orderOp.OrderOpId, CreateContext(2), KamarId: null),
            CancellationToken.None);

        res.State.Should().Be(KmoOperationState.Discharged);
        res.StatusEmr.Should().Be("PENDING_EMR_SIGNOFF");
        savedDischarge.Should().NotBeNull();
        savedDischarge!.KamarTujuan.KamarId.Should().Be("-");
        kamarRepo.Verify(x => x.LoadEntity(It.IsAny<IKamarKey>()), Times.Never);
    }

    [Fact]
    public async Task EmergencyOverride_RequiresStagedMaterial_AndPhysicalTraceability()
    {
        var orderOp = CreateOrderOp();
        var opCase = CreateOpCase(orderOp, OpCaseStateEnum.RecoveryStarted, KmoMaterialStatusDb.Staged, version: 1);
        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var materialRepo = new Mock<IOperationMaterialStagingRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        auditRepo.Setup(x => x.GetLatestVersion(orderOp.OrderOpId)).Returns(1);
        tglJam.Setup(x => x.Now).Returns(Now);

        // Case 1: No staged material
        materialRepo.Setup(x => x.LoadByOrderOpId(orderOp.OrderOpId)).Returns(MayBe<OperationMaterialStagingModel>.None);
        var handler = new KmoEmergencyDischargeOverrideHandler(
            opCaseRepo.Object, orderOpRepo.Object, materialRepo.Object, auditRepo.Object, tglJam.Object);

        var actNoMaterial = () => handler.Handle(
            new KmoEmergencyDischargeOverrideCommand(orderOp.OrderOpId, "Stok komputer kosong karena selisih shift", CreateContext(1, "idem-ov-1")),
            CancellationToken.None);
        (await actNoMaterial.Should().ThrowAsync<KmoBusinessException>()).Which.Code.Should().Be(KmoErrorCodes.MaterialNotFinalized);

        // Case 2: Implant without physical batch/ED
        var missingTraceability = CreateStagedMaterial(orderOp.OrderOpId, orderOp.Reg.RegId, KmoMaterialTypes.Implant, physicalNoBatch: "", physicalTglEd: OperationMaterialLineModel.DefaultDate);
        materialRepo.Setup(x => x.LoadByOrderOpId(orderOp.OrderOpId)).Returns(MayBe.From(missingTraceability));

        var actNoBatch = () => handler.Handle(
            new KmoEmergencyDischargeOverrideCommand(orderOp.OrderOpId, "Stok komputer kosong karena selisih shift", CreateContext(1, "idem-ov-2")),
            CancellationToken.None);
        (await actNoBatch.Should().ThrowAsync<KmoBusinessException>()).Which.Code.Should().Be(KmoErrorCodes.ImplantTraceabilityIncomplete);
    }

    [Fact]
    public async Task EmergencyOverride_SetsPendingMaterialFinalization_AllowsDischarge_AndRetryIsIdempotent()
    {
        var orderOp = CreateOrderOp();
        var opCase = CreateOpCase(orderOp, OpCaseStateEnum.RecoveryStarted, KmoMaterialStatusDb.Staged, version: 1);
        var staging = CreateStagedMaterial(orderOp.OrderOpId, orderOp.Reg.RegId);

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var materialRepo = new Mock<IOperationMaterialStagingRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var dischargeRepo = new Mock<IDischargeOpRepo>();
        var kamarRepo = new Mock<IKamarRepo>();
        var configResolver = new Mock<IKmoConfigResolver>();
        var tglJam = new Mock<ITglJamProvider>();

        OperativeProcedureAuditEntry? savedAudit = null;
        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        materialRepo.Setup(x => x.LoadByOrderOpId(orderOp.OrderOpId)).Returns(MayBe.From(staging));
        auditRepo.Setup(x => x.GetLatestVersion(orderOp.OrderOpId)).Returns(1);
        auditRepo.Setup(x => x.FindByIdempotencyKey("idem-ov-ok")).Returns(() => savedAudit);
        auditRepo.Setup(x => x.Append(It.IsAny<OperativeProcedureAuditEntry>()))
            .Callback<OperativeProcedureAuditEntry>(a => savedAudit = a);
        configResolver.Setup(x => x.ResolvePendingMaterialSlaHours()).Returns(12);
        tglJam.Setup(x => x.Now).Returns(Now);

        var overrideHandler = new KmoEmergencyDischargeOverrideHandler(
            opCaseRepo.Object, orderOpRepo.Object, materialRepo.Object, auditRepo.Object, tglJam.Object, configResolver.Object);

        var cmd = new KmoEmergencyDischargeOverrideCommand(
            orderOp.OrderOpId,
            "Pasien emergency transfer ke ICU sebelum posting stok selesai",
            CreateContext(1, "idem-ov-ok", "SPV-01"));

        var first = await overrideHandler.Handle(cmd, CancellationToken.None);

        first.FromIdempotency.Should().BeFalse();
        first.StatusMaterialUsage.Should().Be(KmoMaterialStatusDb.PendingMaterialFinalization);
        staging.MaterialStatus.Should().Be(KmoMaterialStatusDb.PendingMaterialFinalization);
        staging.FinalizedBy.Should().Be("SPV-01");
        staging.OverrideReason.Should().Be("Pasien emergency transfer ke ICU sebelum posting stok selesai");
        staging.PendingDueAt.Should().Be(Now.AddHours(12));
        staging.Lines.Should().OnlyContain(l => !l.IsPosted && string.IsNullOrEmpty(l.PostingReference));

        // Retry with same idempotency key returns cached response without re-mutating
        var retry = await overrideHandler.Handle(cmd, CancellationToken.None);
        retry.FromIdempotency.Should().BeTrue();
        retry.StatusMaterialUsage.Should().Be(KmoMaterialStatusDb.PendingMaterialFinalization);
        materialRepo.Verify(x => x.SaveChanges(It.IsAny<OperationMaterialStagingModel>()), Times.Once);

        // Subsequent Discharge succeeds while PENDING_MATERIAL_FINALIZATION stays visible
        auditRepo.Setup(x => x.GetLatestVersion(orderOp.OrderOpId)).Returns(opCase.AggregateVersion);
        var dischargeHandler = new KmoDischargeHandler(
            opCaseRepo.Object, orderOpRepo.Object, dischargeRepo.Object, kamarRepo.Object,
            materialRepo.Object, auditRepo.Object, tglJam.Object);

        var discharged = await dischargeHandler.Handle(
            new KmoDischargeCommand(orderOp.OrderOpId, CreateContext(opCase.AggregateVersion, "idem-disch-after-ov")),
            CancellationToken.None);

        discharged.State.Should().Be(KmoOperationState.Discharged);
        discharged.StatusMaterialUsage.Should().Be(KmoMaterialStatusDb.PendingMaterialFinalization);
    }

    [Fact]
    public async Task CloseBill_BlocksPendingMaterial_ForDirectAndTransitivelyMergedRegIds_AndAllowsEmrPending()
    {
        var mergeRepo = new Mock<IMergeBillingRepo>();
        var pendingLookup = new Mock<IKmoPendingMaterialLookup>();

        // Merge graph: REG-A -> REG-B -> REG-MAIN (with cycle guard REG-MAIN -> REG-A)
        mergeRepo.Setup(x => x.GetMergedSourceRegIds("REG-MAIN")).Returns(["REG-B"]);
        mergeRepo.Setup(x => x.GetMergedSourceRegIds("REG-B")).Returns(["REG-A"]);
        mergeRepo.Setup(x => x.GetMergedSourceRegIds("REG-A")).Returns(["REG-MAIN"]);

        pendingLookup.Setup(x => x.FindPendingMaterialsByRegIds(
                It.Is<IReadOnlyCollection<string>>(ids => ids.Contains("REG-MAIN") && ids.Contains("REG-B") && ids.Contains("REG-A"))))
            .Returns([new KmoPendingMaterialRef("ORD-A", "REG-A", KmoMaterialStatusDb.PendingMaterialFinalization)]);

        var guardService = new KmoBillingGuardService(mergeRepo.Object, pendingLookup.Object);
        var tataRekeningRepo = new Mock<ITataRekeningRepo>();
        var unitOfWork = new Mock<IUnitOfWork>();

        var closeHandler = new CloseBillHandler(tataRekeningRepo.Object, unitOfWork.Object, guardService);

        var actBlocked = () => closeHandler.Handle(new CloseBillCommand("REG-MAIN"), CancellationToken.None);
        var ex = await actBlocked.Should().ThrowAsync<KmoBusinessException>();
        ex.Which.Code.Should().Be(KmoErrorCodes.MaterialNotFinalized);
        ex.Which.StatusCode.Should().Be(422);
        tataRekeningRepo.Verify(x => x.LoadEntity(It.IsAny<IRegKey>()), Times.Never);

        // When no pending material exists (e.g., only EMR sign-off is pending), CloseBill succeeds
        pendingLookup.Setup(x => x.FindPendingMaterialsByRegIds(It.IsAny<IReadOnlyCollection<string>>())).Returns([]);
        var tr = Bilreg.Test.PaymentContext.TataRekeningFeature.TataRekeningTestDataBuilder.Hydrate(
            "REG-MAIN",
            TataRekeningStatusEnum.Opened,
            Bilreg.Test.PaymentContext.TataRekeningFeature.TataRekeningTestDataBuilder.CreateBill("BILL-C", "REG-MAIN", 10_000m));
        tataRekeningRepo.Setup(x => x.LoadEntity(It.Is<IRegKey>(k => k.RegId == "REG-MAIN"))).Returns(MayBe.From(tr));
        unitOfWork.Setup(x => x.Begin()).Returns(Mock.Of<IUnitOfWorkScope>());

        var closeRes = await closeHandler.Handle(new CloseBillCommand("REG-MAIN"), CancellationToken.None);
        closeRes.Summary.Status.Should().Be(TataRekeningStatusEnum.Closed);
    }

    [Fact]
    public async Task EmrCallback_ValidatesMatchingReferenceAndDoctor_AndUpdatesOnlyEmrFields()
    {
        var orderOp = CreateOrderOp();
        var opCase = CreateOpCase(
            orderOp,
            OpCaseStateEnum.RecoveryStarted,
            statusMaterial: KmoMaterialStatusDb.PendingMaterialFinalization,
            statusEmr: "EARLY_EXIT_PENDING_EMR",
            emrRef: "EMR-REF-1",
            version: 3);

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        auditRepo.Setup(x => x.GetLatestVersion(orderOp.OrderOpId)).Returns(3);
        tglJam.Setup(x => x.Now).Returns(Now);

        var handler = new KmoEmrCallbackHandler(opCaseRepo.Object, orderOpRepo.Object, auditRepo.Object, tglJam.Object);

        // Mismatched reference
        var actBadRef = () => handler.Handle(
            new KmoEmrCallbackCommand(orderOp.OrderOpId, "EMR-WRONG", "PPA-DOC-1", "SIGNED_OFF", CreateContext(3, "idem-emr-1")),
            CancellationToken.None);
        (await actBadRef.Should().ThrowAsync<KmoBusinessException>()).Which.Code.Should().Be("KMO_EMR_REFERENCE_MISMATCH");

        // Mismatched doctor
        var actBadDoc = () => handler.Handle(
            new KmoEmrCallbackCommand(orderOp.OrderOpId, "EMR-REF-1", "PPA-OTHER", "SIGNED_OFF", CreateContext(3, "idem-emr-2")),
            CancellationToken.None);
        (await actBadDoc.Should().ThrowAsync<KmoBusinessException>()).Which.Code.Should().Be("KMO_EMR_DOCTOR_MISMATCH");

        // Valid callback updates ONLY EMR fields
        var res = await handler.Handle(
            new KmoEmrCallbackCommand(orderOp.OrderOpId, "EMR-REF-1", "PPA-DOC-1", "SIGNED_OFF", CreateContext(3, "idem-emr-3")),
            CancellationToken.None);

        res.StatusEmr.Should().Be("ABORTED_VERIFIED");
        res.State.Should().Be(KmoOperationState.RecoveryStarted);
        res.StatusMaterialUsage.Should().Be(KmoMaterialStatusDb.PendingMaterialFinalization);
        res.StatusBilling.Should().Be("BILLED");
        opCase.EmrReferenceId.Should().Be("EMR-REF-1");
    }

    [Fact]
    public async Task GuardPrecedence_VersionCheckBeforeStateCheck_AndStateCheckBeforeMaterialGuard()
    {
        var orderOp = CreateOrderOp();
        var opCase = CreateOpCase(orderOp, OpCaseStateEnum.OpStarted, KmoMaterialStatusDb.Staged, version: 5);
        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var dischargeRepo = new Mock<IDischargeOpRepo>();
        var kamarRepo = new Mock<IKamarRepo>();
        var materialRepo = new Mock<IOperationMaterialStagingRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        auditRepo.Setup(x => x.GetLatestVersion(orderOp.OrderOpId)).Returns(5);

        var handler = new KmoDischargeHandler(
            opCaseRepo.Object, orderOpRepo.Object, dischargeRepo.Object, kamarRepo.Object,
            materialRepo.Object, auditRepo.Object, tglJam.Object);

        // Stale version fails first with KMO_CONCURRENCY_CONFLICT even though state & material are also invalid
        var actStale = () => handler.Handle(new KmoDischargeCommand(orderOp.OrderOpId, CreateContext(2, "idem-prec-1")), CancellationToken.None);
        (await actStale.Should().ThrowAsync<KmoBusinessException>()).Which.Code.Should().Be("KMO_CONCURRENCY_CONFLICT");

        // Matching version but wrong state fails with KMO_INVALID_STATE before checking material guard
        var actWrongState = () => handler.Handle(new KmoDischargeCommand(orderOp.OrderOpId, CreateContext(5, "idem-prec-2")), CancellationToken.None);
        (await actWrongState.Should().ThrowAsync<KmoBusinessException>()).Which.Code.Should().Be("KMO_INVALID_STATE");
    }

    [Fact]
    public void OperationController_ExposesTargetPacuAndEmrRoutes_WithExpectedPolicies()
    {
        var controllerType = typeof(OperationController);

        void AssertRoute(string methodName, string expectedRoute, string expectedPolicy)
        {
            var method = controllerType.GetMethod(methodName);
            method.Should().NotBeNull($"Method {methodName} must exist");
            var route = method!.GetCustomAttribute<RouteAttribute>();
            route.Should().NotBeNull();
            route!.Template.Should().Be(expectedRoute);
            var auth = method.GetCustomAttribute<AuthorizeAttribute>();
            auth.Should().NotBeNull();
            auth!.Policy.Should().Be(expectedPolicy);
        }

        AssertRoute(nameof(OperationController.PacuProgress), "PacuProgress", KmoAuthorizationPolicies.PacuPolicy);
        AssertRoute(nameof(OperationController.Discharge), "Discharge", KmoAuthorizationPolicies.PacuPolicy);
        AssertRoute(nameof(OperationController.EmergencyDischargeOverride), "EmergencyDischargeOverride", KmoAuthorizationPolicies.SupervisorOverridePolicy);
        AssertRoute(nameof(OperationController.EmrCallback), "EmrCallback", KmoAuthorizationPolicies.EmrCallbackPolicy);
    }
}
