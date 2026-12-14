using Bilreg.Api.Controllers.BedUsageContext.KamarOperasiFeature;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;
using Bilreg.Application.BedUsageContext.WardFeature;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.ChargeContext.TarifFeature;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.PaymentContext.TataRekeningFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.PaymentContext.RekapCetakFeature;
using Bilreg.Domain.PaymentContext.TataRekeningFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Nuna.Lib.ActionResultHelper;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature.UseCases;

public class OperationCockpitQueryTest
{
    private static readonly DateOnly BusinessDate = new(2026, 12, 11);
    private static readonly DateTime NowLocal = new(2026, 12, 11, 10, 0, 0);

    private sealed class FixedTimeProvider(DateTime localNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(localNow, TimeSpan.Zero);
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private static KmoCockpitCaseSource MakeSourceCase(
        string orderOpId,
        string regId,
        string pasienId,
        string patientName,
        OpCaseStateEnum state,
        DateTime orderDate,
        DateTime? scheduledDate = null,
        DateTime? roomInDate = null,
        DateTime? dischargedDate = null,
        bool cito = false,
        string materialStatus = "NO_MATERIAL",
        DateTime? pendingDueAt = null,
        string scheduleOpId = "SCH-1",
        string namaOperasi = "Appendectomy",
        string dokterOperatorName = "Dr. Bedah",
        string dokterPengorderName = "Dr. Pengorder") =>
        new(
            OrderOpId: orderOpId,
            RegId: regId,
            PasienId: pasienId,
            PatientName: patientName,
            NamaOperasi: namaOperasi,
            DokterPengorderId: "PPA-0",
            DokterPengorderName: dokterPengorderName,
            DokterOperatorId: "PPA-1",
            DokterOperatorName: dokterOperatorName,
            ScheduleOpId: scheduleOpId,
            OrderDate: orderDate,
            PreferedDate: scheduledDate ?? orderDate,
            ScheduledDate: scheduledDate ?? new DateTime(3000, 1, 1),
            StartedDate: roomInDate ?? new DateTime(3000, 1, 1),
            FinishedDate: new DateTime(3000, 1, 1),
            DischargedDate: dischargedDate ?? new DateTime(3000, 1, 1),
            RoomInDate: roomInDate ?? new DateTime(3000, 1, 1),
            RoomOutDate: new DateTime(3000, 1, 1),
            OrderOpState: (int)state,
            UrgencyLevel: (int)(cito ? UrgencyLevelEnum.Cito : UrgencyLevelEnum.Elective),
            StatusMaterialUsage: materialStatus,
            StatusBilling: "PENDING",
            StatusEmr: "NOT_STARTED",
            WhoChecklistJson: "{\"timeOutComplete\":true,\"signOutComplete\":true,\"gauzeAndInstrumentCountMatch\":true}",
            EmrReferenceId: "",
            MaterialId: materialStatus == "NO_MATERIAL" ? "" : $"MAT-{orderOpId}",
            MaterialStatus: materialStatus,
            MaterialVersion: 1,
            PendingDueAt: pendingDueAt ?? new DateTime(3000, 1, 1));

    private static GetKmoCockpitListHandler CreateListHandler(
        out Mock<IKmoOperationSourceReader> sourceReader,
        out Mock<IPreOpClearanceRepo> preOpRepo,
        out Mock<IScheduleOpRepo> scheduleRepo,
        out Mock<IMergeBillingRepo> mergeRepo,
        out Mock<IKmoConfigResolver> configResolver,
        KmoCockpitCompositionOptions? options = null)
    {
        sourceReader = new Mock<IKmoOperationSourceReader>();
        preOpRepo = new Mock<IPreOpClearanceRepo>();
        scheduleRepo = new Mock<IScheduleOpRepo>();
        mergeRepo = new Mock<IMergeBillingRepo>();
        configResolver = new Mock<IKmoConfigResolver>();

        preOpRepo.Setup(x => x.GetLatestByOrderOpId(It.IsAny<string>())).Returns(MayBe<PreOpClearanceModel>.None);
        scheduleRepo.Setup(x => x.LoadEntity(It.IsAny<IScheduleOpKey>())).Returns(MayBe<ScheduleOpModel>.None);
        mergeRepo.Setup(x => x.GetTargetRegId(It.IsAny<string>())).Returns((string?)null);
        mergeRepo.Setup(x => x.GetMergedSourceRegIds(It.IsAny<string>())).Returns(Array.Empty<string>());
        configResolver.Setup(x => x.ResolvePendingMaterialSlaHours()).Returns(24);

        return new GetKmoCockpitListHandler(
            sourceReader.Object,
            preOpRepo.Object,
            scheduleRepo.Object,
            mergeRepo.Object,
            configResolver.Object,
            options: options,
            timeProvider: new FixedTimeProvider(NowLocal));
    }

    [Fact]
    public async Task CockpitList_SupportsSixOperationalStatusesAndExcludesCancelledByDefault()
    {
        var handler = CreateListHandler(out var sourceReader, out _, out _, out _, out _);
        var today = BusinessDate.ToDateTime(new TimeOnly(8, 0));

        sourceReader.Setup(x => x.ListCockpitSourceCases(BusinessDate, false, true)).Returns([
            MakeSourceCase("OP-1", "REG-1", "PAS-1", "Pasien 1", OpCaseStateEnum.Requested, today),
            MakeSourceCase("OP-2", "REG-2", "PAS-2", "Pasien 2", OpCaseStateEnum.Scheduled, today, today),
            MakeSourceCase("OP-3", "REG-3", "PAS-3", "Pasien 3", OpCaseStateEnum.PreOpCleared, today, today),
            MakeSourceCase("OP-4", "REG-4", "PAS-4", "Pasien 4", OpCaseStateEnum.OpStarted, today, today, today),
            MakeSourceCase("OP-5", "REG-5", "PAS-5", "Pasien 5", OpCaseStateEnum.RecoveryStarted, today, today, today),
            MakeSourceCase("OP-6", "REG-6", "PAS-6", "Pasien 6", OpCaseStateEnum.Discharged, today, today, today, today.AddHours(2)),
            MakeSourceCase("OP-7", "REG-7", "PAS-7", "Pasien 7", OpCaseStateEnum.Cancelled, today)
        ]);

        var res = await handler.Handle(new GetKmoCockpitListQuery(new KmoCockpitListRequest(BusinessDate), "corr-list"), CancellationToken.None);

        res.Total.Should().Be(6);
        res.CorrelationId.Should().Be("corr-list");
        res.Items.Select(x => x.State).Should().BeEquivalentTo(new[]
        {
            KmoOperationState.Requested,
            KmoOperationState.Scheduled,
            KmoOperationState.PreOpCleared,
            KmoOperationState.OpStarted,
            KmoOperationState.RecoveryStarted,
            KmoOperationState.Discharged
        });
    }

    [Fact]
    public async Task CockpitList_OvernightRules_IncludeOrExcludePriorDateActiveOperations()
    {
        var handler = CreateListHandler(out var sourceReader, out _, out _, out _, out _);
        var yesterday = BusinessDate.AddDays(-1).ToDateTime(new TimeOnly(22, 0));
        var today = BusinessDate.ToDateTime(new TimeOnly(9, 0));

        var cases = new[]
        {
            MakeSourceCase("OP-OVN", "REG-OVN", "PAS-1", "Overnight Patient", OpCaseStateEnum.OpStarted, yesterday, yesterday, yesterday),
            MakeSourceCase("OP-TOD", "REG-TOD", "PAS-2", "Today Patient", OpCaseStateEnum.Scheduled, today, today)
        };

        sourceReader.Setup(x => x.ListCockpitSourceCases(BusinessDate, true, true)).Returns(cases);
        sourceReader.Setup(x => x.ListCockpitSourceCases(BusinessDate, false, true)).Returns(cases);

        var withOvernight = await handler.Handle(
            new GetKmoCockpitListQuery(new KmoCockpitListRequest(BusinessDate, IncludeOvernight: true)),
            CancellationToken.None);

        withOvernight.Items.Should().Contain(x => x.OrderOpId == "OP-OVN" && x.IsOvernight);
        withOvernight.Items.Should().Contain(x => x.OrderOpId == "OP-TOD" && !x.IsOvernight);

        var withoutOvernight = await handler.Handle(
            new GetKmoCockpitListQuery(new KmoCockpitListRequest(BusinessDate, IncludeOvernight: false)),
            CancellationToken.None);

        withoutOvernight.Items.Should().NotContain(x => x.OrderOpId == "OP-OVN");
        withoutOvernight.Items.Should().Contain(x => x.OrderOpId == "OP-TOD");
    }

    [Fact]
    public async Task CockpitList_CrossDatePendingMaterialWorklist_ExposesSlaElapsedAndBreached()
    {
        var handler = CreateListHandler(out var sourceReader, out _, out _, out _, out _);
        var twoDaysAgo = BusinessDate.AddDays(-2).ToDateTime(new TimeOnly(10, 0));
        var yesterday = BusinessDate.AddDays(-1).ToDateTime(new TimeOnly(20, 0));

        // NowLocal is 2026-12-11 10:00
        // OP-BREACH: due 2026-12-10 08:00 (started 2026-12-09 08:00 -> elapsed 50h, breached = true)
        // OP-ACTIVE: due 2026-12-11 20:00 (started 2026-12-10 20:00 -> elapsed 14h, breached = false)
        sourceReader.Setup(x => x.ListCockpitSourceCases(BusinessDate, false, true)).Returns([
            MakeSourceCase("OP-BREACH", "REG-B", "PAS-B", "Breached Patient", OpCaseStateEnum.Discharged,
                twoDaysAgo, twoDaysAgo, twoDaysAgo, twoDaysAgo.AddHours(2),
                materialStatus: "PENDING_MATERIAL_FINALIZATION",
                pendingDueAt: new DateTime(2026, 12, 10, 8, 0, 0)),
            MakeSourceCase("OP-ACTIVE", "REG-A", "PAS-A", "Active SLA Patient", OpCaseStateEnum.Discharged,
                yesterday, yesterday, yesterday, yesterday.AddHours(2),
                materialStatus: "PENDING_MATERIAL_FINALIZATION",
                pendingDueAt: new DateTime(2026, 12, 11, 20, 0, 0))
        ]);

        var res = await handler.Handle(
            new GetKmoCockpitListQuery(new KmoCockpitListRequest(BusinessDate, IncludePendingMaterial: true)),
            CancellationToken.None);

        var breached = res.Items.Single(x => x.OrderOpId == "OP-BREACH");
        breached.MaterialStatus.Should().Be(KmoMaterialStatus.PendingMaterialFinalization);
        breached.SlaBreached.Should().BeTrue();
        breached.SlaElapsedHours.Should().Be(50);

        var active = res.Items.Single(x => x.OrderOpId == "OP-ACTIVE");
        active.SlaBreached.Should().BeFalse();
        active.SlaElapsedHours.Should().Be(14);
    }

    [Fact]
    public async Task CockpitList_KeywordScopeAndCitoAndMergedRegReferences_FilterAccurately()
    {
        var handler = CreateListHandler(out var sourceReader, out _, out var scheduleRepo, out var mergeRepo, out _);
        var today = BusinessDate.ToDateTime(new TimeOnly(8, 0));

        sourceReader.Setup(x => x.ListCockpitSourceCases(BusinessDate, false, true)).Returns([
            MakeSourceCase("OP-1", "REG-MAIN", "PAS-1", "Budi Santoso", OpCaseStateEnum.Scheduled, today, today,
                cito: true, scheduleOpId: "SCH-1", namaOperasi: "Laparotomy", dokterOperatorName: "Dr. Andi"),
            MakeSourceCase("OP-2", "REG-OTHER", "PAS-2", "Siti Aminah", OpCaseStateEnum.Scheduled, today, today,
                cito: false, scheduleOpId: "SCH-2", namaOperasi: "Cataract", dokterOperatorName: "Dr. Citra")
        ]);

        var kamar = new KamarReff("OK-01", "Kamar OK Anggrek");
        var sched1 = new ScheduleOpModel("SCH-1", today, AuditTrailType.Default,
            new OrderOpReff("OP-1", today, "Laparotomy"),
            new PasienReff("PAS-1", "Budi Santoso", new DateOnly(1990, 1, 1), "L"),
            UrgencyLevelEnum.Cito, 60, today, kamar, new RegReff("REG-MAIN", "PAS-1", "Budi Santoso"),
            new PpaReff("PPA-1", "Dr. Andi"), today, today.AddHours(1), OpCaseStateEnum.Scheduled, [], isDraft: false);
        scheduleRepo.Setup(x => x.LoadEntity(It.Is<IScheduleOpKey>(k => k.ScheduleOpId == "SCH-1"))).Returns(MayBe.From(sched1));

        mergeRepo.Setup(x => x.GetTargetRegId("REG-MAIN")).Returns("REG-MERGED-TARGET");
        mergeRepo.Setup(x => x.GetMergedSourceRegIds("REG-MAIN")).Returns(new[] { "REG-SRC-99" });

        // Search by merged source reg id + CITO filter
        var byMerged = await handler.Handle(
            new GetKmoCockpitListQuery(new KmoCockpitListRequest(BusinessDate, Keyword: "REG-SRC-99", Cito: true)),
            CancellationToken.None);
        byMerged.Items.Should().ContainSingle(x => x.OrderOpId == "OP-1");
        byMerged.Items[0].MergedTargetRegId.Should().Be("REG-MERGED-TARGET");
        byMerged.Items[0].MergedSourceRegIds.Should().Contain("REG-SRC-99");

        // Search by room name
        var byRoom = await handler.Handle(
            new GetKmoCockpitListQuery(new KmoCockpitListRequest(BusinessDate, Keyword: "Anggrek")),
            CancellationToken.None);
        byRoom.Items.Should().ContainSingle(x => x.OrderOpId == "OP-1");
    }

    [Fact]
    public async Task CockpitList_WhenDependencyFailsOrTimesOut_MapsConsistentKmoBusinessException()
    {
        var handlerFail = CreateListHandler(out var sourceReader, out var preOpRepo, out _, out _, out _);
        var today = BusinessDate.ToDateTime(new TimeOnly(8, 0));
        sourceReader.Setup(x => x.ListCockpitSourceCases(BusinessDate, false, true))
            .Returns([MakeSourceCase("OP-1", "REG-1", "PAS-1", "Pasien 1", OpCaseStateEnum.Scheduled, today, today)]);
        preOpRepo.Setup(x => x.GetLatestByOrderOpId("OP-1")).Throws(new InvalidOperationException("PreOp DB down"));

        var failAct = () => handlerFail.Handle(
            new GetKmoCockpitListQuery(new KmoCockpitListRequest(BusinessDate), "corr-fail"),
            CancellationToken.None);
        var failEx = (await failAct.Should().ThrowAsync<KmoBusinessException>()).Which;
        failEx.Code.Should().Be("KMO_DEPENDENCY_FAILURE");
        failEx.StatusCode.Should().Be(502);

        var handlerTimeout = CreateListHandler(out var sourceReader2, out var preOpRepo2, out _, out _, out _,
            new KmoCockpitCompositionOptions { Timeout = TimeSpan.FromMilliseconds(40), MaxConcurrency = 2 });
        sourceReader2.Setup(x => x.ListCockpitSourceCases(BusinessDate, false, true))
            .Returns([MakeSourceCase("OP-1", "REG-1", "PAS-1", "Pasien 1", OpCaseStateEnum.Scheduled, today, today)]);
        preOpRepo2.Setup(x => x.GetLatestByOrderOpId("OP-1")).Returns(() =>
        {
            Thread.Sleep(1000);
            return MayBe<PreOpClearanceModel>.None;
        });

        var timeoutAct = () => handlerTimeout.Handle(
            new GetKmoCockpitListQuery(new KmoCockpitListRequest(BusinessDate), "corr-timeout"),
            CancellationToken.None);
        var timeoutEx = (await timeoutAct.Should().ThrowAsync<KmoBusinessException>()).Which;
        timeoutEx.Code.Should().Be("KMO_DEPENDENCY_TIMEOUT");
        timeoutEx.StatusCode.Should().Be(504);
    }

    [Fact]
    public async Task Detail_ComposesAllCapabilitiesIncludingReadOnlyOrderOpResourcesAndMergedBilling()
    {
        var pasien = new PasienReff("PAS-1", "Pasien Detail", new DateOnly(1988, 5, 1), "P");
        var regReff = new RegReff("REG-1", "PAS-1", "Pasien Detail");
        var dokterOp = new PpaReff("PPA-1", "Dr. Bedah");
        var dokterReq = new PpaReff("PPA-0", "Dr. Pengorder");
        var layanan = new LayananReff("LYN-OK", "OK Central");
        var tarifReff = new TarifReff("TRF-1", "Appendectomy");
        var orderOp = new OrderOpModel(
            "OP-1", NowLocal.AddHours(-3), AuditTrailType.Default,
            pasien, regReff, Icd10Type.Default, JenisOperasiType.Default, "Appendectomy",
            UrgencyLevelEnum.Cito, tarifReff, dokterOp, 90, NowLocal, "C-Arm", dokterReq, layanan);

        var sched = new ScheduleOpModel(
            "SCH-1", NowLocal.AddHours(-2), AuditTrailType.Default,
            orderOp.ToReff(), pasien, UrgencyLevelEnum.Cito, 90, NowLocal,
            new KamarReff("OK-1", "OK 1"), regReff, dokterOp,
            NowLocal, NowLocal.AddMinutes(90), OpCaseStateEnum.OpStarted, [], isDraft: false);

        var opCase = new OpCaseModel(
            "OP-1", orderOp.ToReff(), pasien, "Appendectomy", regReff, UrgencyLevelEnum.Cito,
            sched.ToReff(), DischargeOpReff.Default, new DuranteOpReff(NowLocal.AddMinutes(-30), new DateTime(3000, 1, 1)),
            OpCaseStateEnum.OpStarted, [], [],
            statusMaterialUsage: "STAGED", statusBilling: "PENDING", statusEmr: "NOT_STARTED",
            whoChecklistJson: "{\"timeOutComplete\":true,\"signOutComplete\":false,\"gauzeAndInstrumentCountMatch\":false}",
            actualTeamJson: "[{\"actorId\":\"PPA-1\",\"role\":\"SURGEON\",\"coreTeam\":true}]",
            roomInDate: NowLocal.AddMinutes(-30),
            aggregateVersion: 3);

        var orderOpRepo = new Mock<IOrderOpRepo>();
        var opCaseRepo = new Mock<IOpCaseRepo>();
        var resourceRepo = new Mock<IOrderOpResourceRepo>();
        var preOpRepo = new Mock<IPreOpClearanceRepo>();
        var scheduleRepo = new Mock<IScheduleOpRepo>();
        var dischargeRepo = new Mock<IDischargeOpRepo>();
        var auditRepo = new Mock<IOperativeProcedureAuditRepo>();
        var sourceReader = new Mock<IKmoOperationSourceReader>();
        var configResolver = new Mock<IKmoConfigResolver>();
        var regRepo = new Mock<IRegRepo>();
        var kamarRepo = new Mock<IKamarRepo>();
        var layananRepo = new Mock<ILayananRepo>();
        var tarifRepo = new Mock<ITarifRepo>();
        var nilaiTarifRepo = new Mock<INilaiTarifRepo>();
        var tarifBarangRepo = new Mock<ITarifBarangRepo>();
        var tindakanRepo = new Mock<ITindakanRepo>();
        var tataRekeningRepo = new Mock<ITataRekeningRepo>();
        var mergeBillingRepo = new Mock<IMergeBillingRepo>();
        var brgRepo = new Mock<IBrgRepo>();

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(orderOp));
        opCaseRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe.From(opCase));
        resourceRepo.Setup(x => x.ListData("OP-1")).Returns([
            new OrderOpResourceDto("RES-1", "OP-1", "SCH-1", 2, "IMPLANT", "Plate Titanium", 1, "PCS", "Steril")
        ]);
        auditRepo.Setup(x => x.GetLatestVersion("OP-1")).Returns(3);
        configResolver.Setup(x => x.ResolveFloorStockLayananId()).Returns("LYN-FS");
        configResolver.Setup(x => x.ResolveDepoFarmasiLayananId()).Returns("LYN-DEPO");
        configResolver.Setup(x => x.ResolvePendingMaterialSlaHours()).Returns(24);
        sourceReader.Setup(x => x.GetMaterialStaging("OP-1")).Returns(new KmoMaterialStagingSource(
            new KmoMaterialStagingHeaderSource("MAT-1", "OP-1", "REG-1", "OP-1", "STAGED", 1, new DateTime(3000, 1, 1), "", new DateTime(3000, 1, 1), ""),
            [new KmoMaterialStagingLineSource("LN-1", "MAT-1", "INVENTORY", "BRG-1", 2m, "BIAYA_RS", "LYN-FS", "B01", new DateTime(2027, 12, 31), "", "", "", "", 1, false)]));
        preOpRepo.Setup(x => x.GetLatestByOrderOpId("OP-1")).Returns(MayBe<PreOpClearanceModel>.None);
        scheduleRepo.Setup(x => x.LoadEntity(It.IsAny<IScheduleOpKey>())).Returns(MayBe.From(sched));
        regRepo.Setup(x => x.LoadEntity(It.IsAny<IRegKey>())).Returns(MayBe<RegModel>.None);
        kamarRepo.Setup(x => x.LoadEntity(It.IsAny<IKamarKey>())).Returns(MayBe<KamarType>.None);
        layananRepo.Setup(x => x.LoadEntity(It.IsAny<ILayananKey>())).Returns(MayBe<LayananType>.None);
        tarifRepo.Setup(x => x.LoadEntity(It.IsAny<ITarifKey>())).Returns(MayBe<TarifType>.None);
        nilaiTarifRepo.Setup(x => x.LoadFirstActiveRate(It.IsAny<ITarifKey>())).Returns(MayBe<NilaiTarifType>.None);
        tarifBarangRepo.Setup(x => x.ListData(It.IsAny<ITarifKey>())).Returns(Array.Empty<TarifBarangType>());
        tindakanRepo.Setup(x => x.ListData(It.IsAny<IRegKey>())).Returns(Array.Empty<TindakanView>());
        tataRekeningRepo.Setup(x => x.LoadEntity(It.IsAny<IRegKey>())).Returns(MayBe<TataRekeningModel>.None);
        mergeBillingRepo.Setup(x => x.GetTargetRegId("REG-1")).Returns("REG-TARGET");
        mergeBillingRepo.Setup(x => x.GetMergedSourceRegIds("REG-1")).Returns(new[] { "REG-OLD" });
        brgRepo.Setup(x => x.LoadEntity(It.IsAny<IBrgKey>())).Returns(MayBe<IBrg>.None);

        var handler = new GetKmoCockpitDetailHandler(
            orderOpRepo.Object, opCaseRepo.Object, resourceRepo.Object, preOpRepo.Object,
            scheduleRepo.Object, dischargeRepo.Object, auditRepo.Object, sourceReader.Object,
            configResolver.Object, regRepo.Object, kamarRepo.Object, layananRepo.Object,
            tarifRepo.Object, nilaiTarifRepo.Object, tarifBarangRepo.Object, tindakanRepo.Object,
            tataRekeningRepo.Object, mergeBillingRepo.Object, brgRepo.Object,
            timeProvider: new FixedTimeProvider(NowLocal));

        var detail = await handler.Handle(new GetKmoCockpitDetailQuery("OP-1", "corr-det"), CancellationToken.None);

        detail.OrderOpId.Should().Be("OP-1");
        detail.RegId.Should().Be("REG-1");
        detail.State.Should().Be(KmoOperationState.OpStarted);
        detail.MaterialStatus.Should().Be(KmoMaterialStatus.Staged);
        detail.AggregateVersion.Should().Be(3);
        detail.CorrelationId.Should().Be("corr-det");
        detail.Workbench.Should().NotBeNull();
        detail.OrderOp.Should().NotBeNull();
        detail.OrderOpResources.Should().ContainSingle(r => r.OrderOpResourceId == "RES-1");
        detail.Milestones.Should().NotBeNull();
        detail.Team.Should().NotBeNull();
        detail.WhoChecklist.Should().NotBeNull();
        detail.Tariff.Should().NotBeNull();
        detail.Material.Should().NotBeNull();
        detail.Pacu.Should().NotBeNull();
        detail.Emr.Should().NotBeNull();
        detail.Billing.Should().NotBeNull();
    }

    [Fact]
    public async Task OperationController_CockpitListAndDetail_SendQueriesWithCorrelationId()
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(x => x.Send(It.IsAny<GetKmoCockpitListQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new KmoCockpitListResponse([], 0, BusinessDate, "hdr-corr"));
        mediator.Setup(x => x.Send(It.IsAny<GetKmoCockpitDetailQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new KmoCockpitDetailResponse(
                "OP-1", "REG-1", KmoOperationState.Scheduled, KmoMaterialStatus.NoMaterial, 1,
                new KmoReadiness(true, false, true, false), null, null, null, null, null, null, null,
                CorrelationId: "hdr-corr"));

        var controller = new OperationController(mediator.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };
        controller.HttpContext.Request.Headers["X-Correlation-ID"] = "hdr-corr";

        var listResult = await controller.CockpitList(BusinessDate, "budi", KmoOperationState.Scheduled, true, true, true);
        var okList = listResult.Should().BeOfType<OkObjectResult>().Subject;
        okList.Value.Should().BeOfType<JSendOk>();

        var detailResult = await controller.Detail("OP-1");
        var okDetail = detailResult.Should().BeOfType<OkObjectResult>().Subject;
        okDetail.Value.Should().BeOfType<JSendOk>();

        mediator.Verify(x => x.Send(
            It.Is<GetKmoCockpitListQuery>(q => q.CorrelationId == "hdr-corr" && q.Request.BusinessDate == BusinessDate && q.Request.Keyword == "budi"),
            It.IsAny<CancellationToken>()), Times.Once);
        mediator.Verify(x => x.Send(
            It.Is<GetKmoCockpitDetailQuery>(q => q.OrderOpId == "OP-1" && q.CorrelationId == "hdr-corr"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void CockpitJsonParsers_SupportBothPascalCaseAndCamelCasePayloads()
    {
        var pascalWho = KmoCockpitComposer.ParseWhoChecklist(
            "{\"TimeOutComplete\":true,\"SignOutComplete\":true,\"GauzeAndInstrumentCountMatch\":true,\"SpecimenReference\":\"SPEC-PASCAL\"}");
        pascalWho.IsComplete.Should().BeTrue();
        pascalWho.SpecimenReference.Should().Be("SPEC-PASCAL");

        var camelWho = KmoCockpitComposer.ParseWhoChecklist(
            "{\"timeOutComplete\":true,\"signOutComplete\":false,\"gauzeAndInstrumentCountMatch\":false,\"specimenReference\":\"SPEC-CAMEL\"}");
        camelWho.TimeOutComplete.Should().BeTrue();
        camelWho.IsComplete.Should().BeFalse();
        camelWho.SpecimenReference.Should().Be("SPEC-CAMEL");

        var camelTeam = KmoCockpitComposer.ParseActualTeam(
            "[{\"actorId\":\"PPA-1\",\"role\":\"SURGEON\",\"coreTeam\":true}]");
        camelTeam.Should().ContainSingle();
        camelTeam[0].ActorId.Should().Be("PPA-1");
        camelTeam[0].Role.Should().Be("SURGEON");
        camelTeam[0].CoreTeam.Should().BeTrue();

        var pascalTeam = KmoCockpitComposer.ParseActualTeam(
            "[{\"ActorId\":\"PPA-2\",\"Role\":\"NURSE\",\"CoreTeam\":true}]");
        pascalTeam.Should().ContainSingle();
        pascalTeam[0].ActorId.Should().Be("PPA-2");
        pascalTeam[0].Role.Should().Be("NURSE");
        pascalTeam[0].CoreTeam.Should().BeTrue();
    }

    [Fact]
    public async Task Detail_WhenOrderNotFoundOrDependencyFails_MapsKmoBusinessException()
    {
        var orderOpRepo = new Mock<IOrderOpRepo>();
        var opCaseRepo = new Mock<IOpCaseRepo>();
        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe<OrderOpModel>.None);
        opCaseRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Returns(MayBe<OpCaseModel>.None);

        var handlerNotFound = new GetKmoCockpitDetailHandler(
            orderOpRepo.Object,
            opCaseRepo.Object,
            Mock.Of<IOrderOpResourceRepo>(),
            Mock.Of<IPreOpClearanceRepo>(),
            Mock.Of<IScheduleOpRepo>(),
            Mock.Of<IDischargeOpRepo>(),
            Mock.Of<IOperativeProcedureAuditRepo>(),
            Mock.Of<IKmoOperationSourceReader>(),
            Mock.Of<IKmoConfigResolver>(),
            Mock.Of<IRegRepo>(),
            Mock.Of<IKamarRepo>(),
            Mock.Of<ILayananRepo>(),
            Mock.Of<ITarifRepo>(),
            Mock.Of<INilaiTarifRepo>(),
            Mock.Of<ITarifBarangRepo>(),
            Mock.Of<ITindakanRepo>(),
            Mock.Of<ITataRekeningRepo>(),
            Mock.Of<IMergeBillingRepo>(),
            Mock.Of<IBrgRepo>(),
            timeProvider: new FixedTimeProvider(NowLocal));

        var notFoundEx = (await Assert.ThrowsAsync<KmoBusinessException>(() =>
            handlerNotFound.Handle(new GetKmoCockpitDetailQuery("OP-MISSING", "corr-404"), CancellationToken.None)));
        notFoundEx.Code.Should().Be("KMO_ORDER_NOT_FOUND");
        notFoundEx.StatusCode.Should().Be(404);

        orderOpRepo.Setup(x => x.LoadEntity(It.IsAny<IOrderOpKey>())).Throws(new InvalidOperationException("KMO DB unavailable"));
        var depEx = (await Assert.ThrowsAsync<KmoBusinessException>(() =>
            handlerNotFound.Handle(new GetKmoCockpitDetailQuery("OP-ERR", "corr-502"), CancellationToken.None)));
        depEx.Code.Should().Be("KMO_DEPENDENCY_FAILURE");
        depEx.StatusCode.Should().Be(502);
    }
}
