using Bilreg.Api.Controllers.BedUsageContext.KamarOperasiFeature;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;
using Bilreg.Application.BedUsageContext.WardFeature;
using Bilreg.Application.ChargeContext.TarifFeature;
using Bilreg.Application.ChargeContext.TindakanFeature.UseCases;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using MediatR;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature.UseCases;

public class KmoIntraOpCommandsTest
{
    private static readonly DateTime RoomInAt = new(2026, 12, 11, 8, 0, 0);
    private static readonly DateTime RoomOutAt = new(2026, 12, 11, 9, 30, 0);

    private static KmoCommandContext CreateContext(long version = 0, string idem = "idem-1", KmoStateGuard? guard = null) =>
        new("ACTOR-01", idem, version, new KmoAuditContext("PelaksanaanOperasi", "test", "corr-1"), guard);

    private static OrderOpModel CreateOrderOp(
        string orderOpId = "ORD-1",
        UrgencyLevelEnum urgency = UrgencyLevelEnum.Elective,
        string tarifId = "TRF-01")
    {
        var pasien = new PasienReff("PAS-1", "Pasien Uji", new DateOnly(1990, 1, 1), "L");
        var reg = new RegReff("REG-1", "PAS-1", "Pasien Uji");
        var dokter = new PpaReff("PPA-1", "Dr. Bedah");
        var tarif = new TarifReff(tarifId, "Appendectomy");
        var layanan = new LayananReff("LYN-OK", "Kamar Operasi");
        return new OrderOpModel(
            orderOpId, new DateTime(2026, 12, 11, 7, 0, 0), AuditTrailType.Create("USR-1", RoomInAt),
            pasien, reg, Icd10Type.Default, JenisOperasiType.Default, "Appendectomy",
            urgency, tarif, dokter, 60, RoomInAt, "-", dokter, layanan);
    }

    private static ScheduleOpModel CreateScheduleOp(OrderOpModel orderOp, string scheduleId = "SCH-1", string kamarId = "OK-1")
    {
        var kamar = new KamarReff(kamarId, "OK 1");
        var dokter = new PpaReff("PPA-1", "Dr. Bedah");
        var anestesi = new PpaReff("PPA-2", "Dr. Anestesi");
        var perawat = new PpaReff("PPA-3", "Ns. Instrumen");
        var listPpa = new[]
        {
            new ScheduleOpPpaType(1, dokter, ProfesiType.Dokter, GroupSpesialisType.Default),
            new ScheduleOpPpaType(2, anestesi, ProfesiType.Dokter, GroupSpesialisType.Default),
            new ScheduleOpPpaType(3, perawat, ProfesiType.Perawat, GroupSpesialisType.Default)
        };

        return new ScheduleOpModel(
            scheduleId, RoomInAt, AuditTrailType.Create("USR-1", RoomInAt),
            orderOp.ToReff(), orderOp.Pasien, orderOp.UrgencyLevel, 60,
            RoomInAt, kamar, orderOp.Reg, dokter,
            new DateTime(3000, 1, 1), new DateTime(3000, 1, 1),
            OpCaseStateEnum.Scheduled, listPpa, isDraft: false);
    }

    private static OpCaseModel CreateOpCase(OrderOpModel orderOp, ScheduleOpModel scheduleOp, OpCaseStateEnum state, long version = 0)
    {
        var model = new OpCaseModel(
            orderOp.OrderOpId, orderOp.ToReff(), orderOp.Pasien, orderOp.NamaOperasi,
            orderOp.Reg, orderOp.UrgencyLevel, scheduleOp.ToReff(), DischargeOpReff.Default,
            state == OpCaseStateEnum.OpStarted ? new DuranteOpReff(RoomInAt, new DateTime(3000, 1, 1)) : DuranteOpReff.Default,
            state, [], [],
            roomInDate: state == OpCaseStateEnum.OpStarted ? RoomInAt : default,
            aggregateVersion: version);
        return model;
    }

    [Fact]
    public async Task Start_WithClearedPreOp_ShouldRecordRoomInSeedTeamAndResolvePlannedTariff()
    {
        var orderOp = CreateOrderOp();
        var schedule = CreateScheduleOp(orderOp);
        var opCase = CreateOpCase(orderOp, schedule, OpCaseStateEnum.PreOpCleared, version: 0);
        var clearance = new PreOpClearanceModel(
            "CLR-1", schedule.ScheduleOpId, orderOp.OrderOpId, orderOp.Reg.RegId, 1,
            PreOpClearanceStatusEnum.Cleared, [], "VER-1", "PPA-1", RoomInAt,
            "", "", "", AuditTrailType.Create("VER-1", RoomInAt));

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var scheduleRepo = new Mock<IScheduleOpRepo>();
        var clearanceRepo = new Mock<IPreOpClearanceRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        scheduleRepo.Setup(x => x.LoadEntity(It.IsAny<IScheduleOpKey>())).Returns(MayBe.From(schedule));
        scheduleRepo.Setup(x => x.ListActiveSchedulesInRoom("OK-1", RoomInAt)).Returns([]);
        clearanceRepo.Setup(x => x.GetLatestByScheduleOpId("SCH-1")).Returns(MayBe.From(clearance));
        auditRepo.Setup(x => x.GetLatestVersion("ORD-1")).Returns(0);
        tglJam.Setup(x => x.Now).Returns(RoomInAt);

        var sut = new KmoStartHandler(
            opCaseRepo.Object, orderOpRepo.Object, scheduleRepo.Object,
            clearanceRepo.Object, auditRepo.Object, tglJam.Object);

        var result = await sut.Handle(new KmoStartCommand("ORD-1", RoomInAt, CreateContext(0, "idem-start-1")), CancellationToken.None);

        result.State.Should().Be(KmoOperationState.OpStarted);
        result.RoomIn.Should().Be(RoomInAt);
        result.PlannedTariffIds.Should().Contain("TRF-01");
        opCase.ActualTeamJson.Should().Contain("PPA-1").And.Contain("PPA-2").And.Contain("PPA-3");
        opCaseRepo.Verify(x => x.SaveChanges(opCase), Times.Once);
        auditRepo.Verify(x => x.Append(It.Is<OperativeProcedureAuditEntry>(a => a.Action == "START" && a.ActorId == "ACTOR-01")), Times.Once);
    }

    [Fact]
    public async Task Start_WithCitoOverrideOnCitoScheduledCase_ShouldSucceedAndMarkPendingEmrSignOff()
    {
        var orderOp = CreateOrderOp(urgency: UrgencyLevelEnum.Cito);
        var schedule = CreateScheduleOp(orderOp);
        var opCase = CreateOpCase(orderOp, schedule, OpCaseStateEnum.Scheduled, version: 0);

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var scheduleRepo = new Mock<IScheduleOpRepo>();
        var clearanceRepo = new Mock<IPreOpClearanceRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        scheduleRepo.Setup(x => x.LoadEntity(It.IsAny<IScheduleOpKey>())).Returns(MayBe.From(schedule));
        scheduleRepo.Setup(x => x.ListActiveSchedulesInRoom("OK-1", RoomInAt)).Returns([]);
        clearanceRepo.Setup(x => x.GetLatestByScheduleOpId("SCH-1")).Returns(MayBe<PreOpClearanceModel>.None);
        clearanceRepo.Setup(x => x.GetLatestByOrderOpId("ORD-1")).Returns(MayBe<PreOpClearanceModel>.None);
        tglJam.Setup(x => x.Now).Returns(RoomInAt);

        var sut = new KmoStartHandler(
            opCaseRepo.Object, orderOpRepo.Object, scheduleRepo.Object,
            clearanceRepo.Object, auditRepo.Object, tglJam.Object);

        var result = await sut.Handle(
            new KmoStartCommand("ORD-1", RoomInAt, CreateContext(0, "idem-cito"), CitoOverride: true, CitoOverrideReason: "Perdarahan masif emergensi"),
            CancellationToken.None);

        result.State.Should().Be(KmoOperationState.OpStarted);
        result.StatusEmr.Should().Be("PENDING_EMR_SIGNOFF");
    }

    [Fact]
    public async Task Start_WhenRoomIsOccupiedByAnotherStartedCase_ShouldThrowRoomOccupied()
    {
        var orderOp = CreateOrderOp();
        var schedule = CreateScheduleOp(orderOp);
        var opCase = CreateOpCase(orderOp, schedule, OpCaseStateEnum.PreOpCleared);
        var clearance = new PreOpClearanceModel(
            "CLR-1", schedule.ScheduleOpId, orderOp.OrderOpId, orderOp.Reg.RegId, 1,
            PreOpClearanceStatusEnum.Cleared, [], "VER-1", "PPA-1", RoomInAt,
            "", "", "", AuditTrailType.Create("VER-1", RoomInAt));

        var otherScheduleView = new ScheduleOpView(
            "SCH-OTHER", orderOp.Pasien, new OrderOpReff("ORD-OTHER", RoomInAt, "Lainnya"),
            UrgencyLevelEnum.Elective, RoomInAt, 60, new PpaReff("PPA-9", "Dr. Lain"),
            new KamarReff("OK-1", "OK 1"), OpCaseStateEnum.OpStarted, IsVoid: false, IsDraft: false);

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var scheduleRepo = new Mock<IScheduleOpRepo>();
        var clearanceRepo = new Mock<IPreOpClearanceRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        scheduleRepo.Setup(x => x.LoadEntity(It.IsAny<IScheduleOpKey>())).Returns(MayBe.From(schedule));
        scheduleRepo.Setup(x => x.ListActiveSchedulesInRoom("OK-1", RoomInAt)).Returns([otherScheduleView]);
        clearanceRepo.Setup(x => x.GetLatestByScheduleOpId("SCH-1")).Returns(MayBe.From(clearance));

        var sut = new KmoStartHandler(
            opCaseRepo.Object, orderOpRepo.Object, scheduleRepo.Object,
            clearanceRepo.Object, auditRepo.Object, tglJam.Object);

        var act = () => sut.Handle(new KmoStartCommand("ORD-1", RoomInAt, CreateContext(0, "idem-occ")), CancellationToken.None);

        var ex = await act.Should().ThrowAsync<KmoBusinessException>();
        ex.Which.Code.Should().Be(KmoErrorCodes.RoomOccupied);
        ex.Which.StatusCode.Should().Be(409);
    }

    [Fact]
    public async Task SaveProgress_WithStaleVersion_ShouldThrowConcurrencyConflict_AndIdempotentRetryShouldReturnCached()
    {
        var orderOp = CreateOrderOp();
        var schedule = CreateScheduleOp(orderOp);
        var opCase = CreateOpCase(orderOp, schedule, OpCaseStateEnum.OpStarted, version: 2);

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        auditRepo.Setup(x => x.GetLatestVersion("ORD-1")).Returns(2);

        var sut = new KmoSaveProgressHandler(opCaseRepo.Object, orderOpRepo.Object, auditRepo.Object, tglJam.Object);

        var staleAct = () => sut.Handle(
            new KmoSaveProgressCommand("ORD-1", null, new Dictionary<string, string?> { ["note"] = "ok" }, CreateContext(version: 1, idem: "idem-stale")),
            CancellationToken.None);

        (await staleAct.Should().ThrowAsync<KmoBusinessException>()).Which.Code.Should().Be("KMO_CONCURRENCY_CONFLICT");

        var cachedPayload = System.Text.Json.JsonSerializer.Serialize(new KmoOperationResponse("ORD-1", KmoOperationState.OpStarted, RoomInAt, new DateTime(3000, 1, 1), 3));
        auditRepo.Setup(x => x.FindByIdempotencyKey("idem-dup")).Returns(new OperativeProcedureAuditEntry(
            "AUD-1", "ORD-1", "", "SAVE_PROGRESS", "ACTOR-01", RoomInAt, "", "idem-dup", 3, "", cachedPayload));

        var retryResult = await sut.Handle(
            new KmoSaveProgressCommand("ORD-1", null, new Dictionary<string, string?> { ["note"] = "ok" }, CreateContext(version: 1, idem: "idem-dup")),
            CancellationToken.None);

        retryResult.FromIdempotency.Should().BeTrue();
        opCaseRepo.Verify(x => x.SaveChanges(It.IsAny<OpCaseModel>()), Times.Never);
    }

    [Fact]
    public async Task Finish_WithIncompleteWhoChecklist_ShouldThrowSafetyChecklistIncomplete()
    {
        var orderOp = CreateOrderOp();
        var schedule = CreateScheduleOp(orderOp);
        var opCase = CreateOpCase(orderOp, schedule, OpCaseStateEnum.OpStarted, version: 1);
        opCase.SetActualTeam(
        [
            ("PPA-1", "Dokter", true),
            ("PPA-2", "Anestesi", true),
            ("PPA-3", "Perawat", true)
        ]);

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var scheduleRepo = new Mock<IScheduleOpRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var billingService = new Mock<IKmoServiceBillingService>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        scheduleRepo.Setup(x => x.LoadEntity(It.IsAny<IScheduleOpKey>())).Returns(MayBe.From(schedule));
        scheduleRepo.Setup(x => x.ListActiveSchedulesInRoom("OK-1", RoomOutAt)).Returns([]);
        auditRepo.Setup(x => x.GetLatestVersion("ORD-1")).Returns(2);

        var sut = new KmoFinishHandler(
            opCaseRepo.Object, orderOpRepo.Object, scheduleRepo.Object,
            auditRepo.Object, billingService.Object, tglJam.Object);

        var act = () => sut.Handle(new KmoFinishCommand("ORD-1", RoomOutAt, CreateContext(version: 2, idem: "idem-fin-fail")), CancellationToken.None);

        var ex = await act.Should().ThrowAsync<KmoBusinessException>();
        ex.Which.Code.Should().Be(KmoErrorCodes.SafetyChecklistIncomplete);
        billingService.Verify(x => x.PostServiceBillingAsync(It.IsAny<OpCaseModel>(), It.IsAny<OrderOpModel>(), It.IsAny<ScheduleOpModel?>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Finish_WithValidWhoAndCoreTeam_ShouldTransitionToRecoveryStartedAndPostBillingWithSkipAutoBom()
    {
        var orderOp = CreateOrderOp();
        var schedule = CreateScheduleOp(orderOp);
        var opCase = CreateOpCase(orderOp, schedule, OpCaseStateEnum.OpStarted, version: 1);
        opCase.SetWhoChecklist(true, true, true, "SPEC-1");
        opCase.SetActualTeam(
        [
            ("PPA-1", "Dokter", true),
            ("PPA-2", "Anestesi", true),
            ("PPA-3", "Perawat", true)
        ]);

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var scheduleRepo = new Mock<IScheduleOpRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var tglJam = new Mock<ITglJamProvider>();

        var mediator = new Mock<IMediator>();
        var nilaiTarifRepo = new Mock<INilaiTarifRepo>();
        var kamarRepo = new Mock<IKamarRepo>();
        var bangsalRepo = new Mock<IBangsalRepo>();

        var bangsal = new BangsalType("B-OK", "IBS", RoomCatType.Default, new LayananReff("LYN-OK", "Kamar Operasi"));
        var kamar = new KamarType("OK-1", "OK 1", bangsal.ToReff(), KelasType.Default.ToReff());
        var nilaiTarif = new NilaiTarifType("NT-1", "TRF-01", "Appendectomy", TipeTarifType.Default.ToReff(), KelasType.Default.ToReff(), 1000000, []);

        kamarRepo.Setup(x => x.LoadEntity(It.IsAny<IKamarKey>())).Returns(MayBe.From(kamar));
        bangsalRepo.Setup(x => x.LoadEntity(It.IsAny<IBangsalKey>())).Returns(MayBe.From(bangsal));
        nilaiTarifRepo.Setup(x => x.LoadFirstActiveRate(It.IsAny<ITarifKey>())).Returns(MayBe.From(nilaiTarif));
        mediator.Setup(x => x.Send(It.IsAny<TdkCreateTindakanCmd>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TindakanCreateRespose("TDK-001"));

        var billingService = new KmoServiceBillingService(mediator.Object, nilaiTarifRepo.Object, kamarRepo.Object, bangsalRepo.Object);

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        scheduleRepo.Setup(x => x.LoadEntity(It.IsAny<IScheduleOpKey>())).Returns(MayBe.From(schedule));
        scheduleRepo.Setup(x => x.ListActiveSchedulesInRoom("OK-1", RoomOutAt)).Returns([]);
        auditRepo.Setup(x => x.GetLatestVersion("ORD-1")).Returns(3);
        tglJam.Setup(x => x.Now).Returns(RoomOutAt);

        var sut = new KmoFinishHandler(
            opCaseRepo.Object, orderOpRepo.Object, scheduleRepo.Object,
            auditRepo.Object, billingService, tglJam.Object);

        var result = await sut.Handle(new KmoFinishCommand("ORD-1", RoomOutAt, CreateContext(version: 3, idem: "idem-fin-ok")), CancellationToken.None);

        result.State.Should().Be(KmoOperationState.RecoveryStarted);
        result.PostedBillingIds.Should().ContainSingle("TDK-001");
        mediator.Verify(x => x.Send(
            It.Is<TdkCreateTindakanCmd>(c => c.SkipAutoBom && c.NilaiTarifId == "NT-1" && c.LayananId == "LYN-OK"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task EarlyExit_ShouldPermitIncompleteWhoRecordEarlyExitPendingEmrPostConfirmedTariffAndRouteSterileToRsCost()
    {
        var orderOp = CreateOrderOp();
        var schedule = CreateScheduleOp(orderOp);
        var opCase = CreateOpCase(orderOp, schedule, OpCaseStateEnum.OpStarted, version: 1);

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var scheduleRepo = new Mock<IScheduleOpRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var billingService = new Mock<IKmoServiceBillingService>();
        var materialRouter = new Mock<IKmoEarlyExitMaterialRouter>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        scheduleRepo.Setup(x => x.LoadEntity(It.IsAny<IScheduleOpKey>())).Returns(MayBe.From(schedule));
        auditRepo.Setup(x => x.GetLatestVersion("ORD-1")).Returns(1);
        tglJam.Setup(x => x.Now).Returns(RoomOutAt);
        billingService.Setup(x => x.PostServiceBillingAsync(
                opCase, orderOp, schedule,
                It.Is<IReadOnlyList<string>>(ids => ids.Count == 1 && ids[0] == "TRF-PARTIAL"),
                "ACTOR-01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(["TDK-EE-1"]);

        var openedMaterial = new KmoMaterialLine(
            "LINE-1", "BMHP", "BRG-1", 1, "TAGIH_PASIEN", "LYN-OK",
            "BATCH-1", new DateOnly(2028, 1, 1), false, null, null);

        var sut = new KmoEarlyExitHandler(
            opCaseRepo.Object, orderOpRepo.Object, scheduleRepo.Object,
            auditRepo.Object, billingService.Object, materialRouter.Object, tglJam.Object);

        var result = await sut.Handle(new KmoEarlyExitCommand(
            "ORD-1", RoomOutAt, "PPA-1", "Bradikardia intra-op sebelum insisi",
            CreateContext(version: 1, idem: "idem-ee"),
            ConfirmedTariffIds: ["TRF-PARTIAL"],
            OpenedSterileMaterials: [openedMaterial]), CancellationToken.None);

        result.State.Should().Be(KmoOperationState.RecoveryStarted);
        result.StatusEmr.Should().Be("EARLY_EXIT_PENDING_EMR");
        result.PostedBillingIds.Should().ContainSingle("TDK-EE-1");
        opCase.EarlyExitStatus.Should().Be("EARLY_EXIT_PENDING_EMR");
        opCase.EarlyExitDoctorId.Should().Be("PPA-1");
        opCase.EarlyExitNotes.Should().Be("Bradikardia intra-op sebelum insisi");
        opCase.OccupancyDuration.Should().Be(TimeSpan.FromMinutes(90));
        materialRouter.Verify(x => x.RouteOpenedSterileMaterialToRsCost(
            opCase,
            It.Is<IReadOnlyList<KmoMaterialLine>>(l => l.Count == 1 && l[0].LineId == "LINE-1"),
            "ACTOR-01"), Times.Once);
    }

    [Fact]
    public async Task SaveProgress_WithValidVersion_ShouldUpdateProgressRoomInAndAppendAudit()
    {
        var orderOp = CreateOrderOp();
        var schedule = CreateScheduleOp(orderOp);
        var opCase = CreateOpCase(orderOp, schedule, OpCaseStateEnum.OpStarted, version: 1);
        var updatedRoomIn = RoomInAt.AddMinutes(5);

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        auditRepo.Setup(x => x.GetLatestVersion("ORD-1")).Returns(1);
        tglJam.Setup(x => x.Now).Returns(RoomInAt);

        var sut = new KmoSaveProgressHandler(opCaseRepo.Object, orderOpRepo.Object, auditRepo.Object, tglJam.Object);

        var result = await sut.Handle(
            new KmoSaveProgressCommand(
                "ORD-1",
                updatedRoomIn,
                new Dictionary<string, string?> { ["note"] = "insisi awal" },
                CreateContext(version: 1, idem: "idem-save-ok")),
            CancellationToken.None);

        result.RoomIn.Should().Be(updatedRoomIn);
        result.AggregateVersion.Should().Be(2);
        opCase.WhoChecklistJson.Should().Contain("insisi awal");
        opCaseRepo.Verify(x => x.SaveChanges(opCase), Times.Once);
        auditRepo.Verify(x => x.Append(It.Is<OperativeProcedureAuditEntry>(
            a => a.Action == "SAVE_PROGRESS" && a.ActorId == "ACTOR-01" && a.AggregateVersion == 2)), Times.Once);
    }

    [Fact]
    public async Task WhoChecklist_WithCompleteFlags_ShouldSetWhoChecklistModelCompletedAtAndAppendAudit()
    {
        var orderOp = CreateOrderOp();
        var schedule = CreateScheduleOp(orderOp);
        var opCase = CreateOpCase(orderOp, schedule, OpCaseStateEnum.OpStarted, version: 1);

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        auditRepo.Setup(x => x.GetLatestVersion("ORD-1")).Returns(1);
        tglJam.Setup(x => x.Now).Returns(RoomOutAt);

        var sut = new KmoWhoChecklistHandler(opCaseRepo.Object, orderOpRepo.Object, auditRepo.Object, tglJam.Object);

        var result = await sut.Handle(
            new KmoWhoChecklistCommand("ORD-1", true, true, true, "SPEC-PA-01", CreateContext(version: 1, idem: "idem-who-ok")),
            CancellationToken.None);

        result.AggregateVersion.Should().Be(2);
        opCase.WhoChecklist.Should().NotBeNull();
        opCase.WhoChecklist!.IsComplete.Should().BeTrue();
        opCase.WhoChecklist.CompletedAt.Should().Be(RoomOutAt);
        opCase.HasCompleteWhoChecklist().Should().BeTrue();
        opCaseRepo.Verify(x => x.SaveChanges(opCase), Times.Once);
        auditRepo.Verify(x => x.Append(It.Is<OperativeProcedureAuditEntry>(
            a => a.Action == "WHO_CHECKLIST" && a.AggregateVersion == 2)), Times.Once);
    }

    [Fact]
    public async Task WhoChecklist_WithSignOutBeforeTimeOut_ShouldThrowSafetyChecklistIncomplete()
    {
        var orderOp = CreateOrderOp();
        var schedule = CreateScheduleOp(orderOp);
        var opCase = CreateOpCase(orderOp, schedule, OpCaseStateEnum.OpStarted, version: 1);

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        auditRepo.Setup(x => x.GetLatestVersion("ORD-1")).Returns(1);

        var sut = new KmoWhoChecklistHandler(opCaseRepo.Object, orderOpRepo.Object, auditRepo.Object, tglJam.Object);

        var act = () => sut.Handle(
            new KmoWhoChecklistCommand("ORD-1", false, true, false, null, CreateContext(version: 1, idem: "idem-who-fail")),
            CancellationToken.None);

        var ex = await act.Should().ThrowAsync<KmoBusinessException>();
        ex.Which.Code.Should().Be(KmoErrorCodes.SafetyChecklistIncomplete);
        opCaseRepo.Verify(x => x.SaveChanges(It.IsAny<OpCaseModel>()), Times.Never);
    }

    [Fact]
    public async Task ActualTeam_WithValidCoreTeam_ShouldPersistActualTeamModelAndAppendAudit()
    {
        var orderOp = CreateOrderOp();
        var schedule = CreateScheduleOp(orderOp);
        var opCase = CreateOpCase(orderOp, schedule, OpCaseStateEnum.OpStarted, version: 1);

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        auditRepo.Setup(x => x.GetLatestVersion("ORD-1")).Returns(1);
        tglJam.Setup(x => x.Now).Returns(RoomInAt);

        var sut = new KmoActualTeamHandler(opCaseRepo.Object, orderOpRepo.Object, auditRepo.Object, tglJam.Object);

        var members = new List<KmoTeamMember>
        {
            new("PPA-1", "OPERATOR", true),
            new("PPA-2", "ANESTHESIOLOGIST", true),
            new("PPA-3", "NURSE", true),
            new("PPA-4", "ASSISTANT", false)
        };

        var result = await sut.Handle(
            new KmoActualTeamCommand("ORD-1", members, CreateContext(version: 1, idem: "idem-team-ok")),
            CancellationToken.None);

        result.AggregateVersion.Should().Be(2);
        opCase.ActualTeam.Should().NotBeNull();
        opCase.ActualTeam!.HasCoreTeam().Should().BeTrue();
        opCase.HasCoreTeam().Should().BeTrue();
        opCaseRepo.Verify(x => x.SaveChanges(opCase), Times.Once);
        auditRepo.Verify(x => x.Append(It.Is<OperativeProcedureAuditEntry>(
            a => a.Action == "ACTUAL_TEAM" && a.ActorId == "ACTOR-01" && a.AggregateVersion == 2)), Times.Once);
    }

    [Fact]
    public async Task ActualTeam_WithEmptyMembers_ShouldThrowCoreTeamIncomplete()
    {
        var orderOp = CreateOrderOp();
        var schedule = CreateScheduleOp(orderOp);
        var opCase = CreateOpCase(orderOp, schedule, OpCaseStateEnum.OpStarted, version: 1);

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        auditRepo.Setup(x => x.GetLatestVersion("ORD-1")).Returns(1);

        var sut = new KmoActualTeamHandler(opCaseRepo.Object, orderOpRepo.Object, auditRepo.Object, tglJam.Object);

        var act = () => sut.Handle(
            new KmoActualTeamCommand("ORD-1", [], CreateContext(version: 1, idem: "idem-team-empty")),
            CancellationToken.None);

        var ex = await act.Should().ThrowAsync<KmoBusinessException>();
        ex.Which.Code.Should().Be("KMO_CORE_TEAM_INCOMPLETE");
        opCaseRepo.Verify(x => x.SaveChanges(It.IsAny<OpCaseModel>()), Times.Never);
    }

    [Fact]
    public async Task Finish_WithIncompleteCoreTeam_ShouldThrowCoreTeamIncomplete()
    {
        var orderOp = CreateOrderOp();
        var schedule = CreateScheduleOp(orderOp);
        var opCase = CreateOpCase(orderOp, schedule, OpCaseStateEnum.OpStarted, version: 1);
        opCase.SetWhoChecklist(true, true, true, "SPEC-1");
        opCase.SetActualTeam([("PPA-1", "OPERATOR", true)]);

        var opCaseRepo = new Mock<IOpCaseRepo>();
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var scheduleRepo = new Mock<IScheduleOpRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var billingService = new Mock<IKmoServiceBillingService>();
        var tglJam = new Mock<ITglJamProvider>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(orderOp)).Returns(MayBe.From(opCase));
        scheduleRepo.Setup(x => x.LoadEntity(It.IsAny<IScheduleOpKey>())).Returns(MayBe.From(schedule));
        scheduleRepo.Setup(x => x.ListActiveSchedulesInRoom("OK-1", RoomOutAt)).Returns([]);
        auditRepo.Setup(x => x.GetLatestVersion("ORD-1")).Returns(3);

        var sut = new KmoFinishHandler(
            opCaseRepo.Object, orderOpRepo.Object, scheduleRepo.Object,
            auditRepo.Object, billingService.Object, tglJam.Object);

        var act = () => sut.Handle(new KmoFinishCommand("ORD-1", RoomOutAt, CreateContext(version: 3, idem: "idem-fin-team")), CancellationToken.None);

        var ex = await act.Should().ThrowAsync<KmoBusinessException>();
        ex.Which.Code.Should().Be("KMO_CORE_TEAM_INCOMPLETE");
        billingService.Verify(x => x.PostServiceBillingAsync(
            It.IsAny<OpCaseModel>(), It.IsAny<OrderOpModel>(), It.IsAny<ScheduleOpModel?>(),
            It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void CancelStart_ShouldNotBeExposedOnOperationController_AndLegacyCommandShouldBeObsolete()
    {
        typeof(OperationController).GetMethod("CancelStart").Should().BeNull();
        typeof(OkCancelStartOpCommand).GetCustomAttributes(typeof(ObsoleteAttribute), false).Should().NotBeEmpty();
        typeof(OkCancelStartOpHandler).GetCustomAttributes(typeof(ObsoleteAttribute), false).Should().NotBeEmpty();
    }
}
