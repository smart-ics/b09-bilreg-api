using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature;

public class OpCaseModelExtensionTest
{
    private static OrderOpModel CreateSampleOrderOp(UrgencyLevelEnum urgency = UrgencyLevelEnum.Elective)
    {
        var reg = RegModel.Default;
        var layanan = new LayananReff("LYN-001", "Klinik Bedah");
        var dokterPengorder = new PpaReff("DOC-ORD", "dr. Pengorder, Sp.B");
        var sut = OrderOpModel.CreateByReg(reg, layanan, dokterPengorder, "user-nurse", new DateTime(2026, 10, 16, 9, 0, 0));
        sut.SetProsedur("Apendektomi", "Drainase", KlasifikasiOperasiEnum.Sedang);
        sut.SetUrgencyLevel(urgency);
        return sut;
    }

    private static ScheduleOpModel CreateSampleSchedule(OrderOpModel orderOp)
    {
        var leader = new PpaType(
            "DOC-LEAD",
            "dr. Leader, Sp.B",
            "Sp.B",
            SmfType.Default,
            GroupSpesialisType.Default,
            [new PpaLayananType(new LayananReff("LY1", "OK"), true)],
            [new PpaSatTugasType(new SatTugasType("ST1", "Dokter", ProfesiType.Dokter), true)],
            []);

        return ScheduleOpModel.CreateFromOrder(
            orderOp,
            "user-sch",
            KamarType.Default,
            leader,
            DateTime.Today.AddDays(1),
            new DateTime(2026, 10, 16, 10, 0, 0));
    }

    private static OpCaseModel CreatePreOpClearedCase(UrgencyLevelEnum urgency = UrgencyLevelEnum.Elective)
    {
        var orderOp = CreateSampleOrderOp(urgency);
        var sut = OpCaseModel.Create(orderOp, new DateTime(2026, 10, 16, 8, 0, 0));
        var schedule = CreateSampleSchedule(orderOp);
        sut.Schedule(schedule, new DateTime(2026, 10, 16, 9, 0, 0));
        sut.PreOpClear("user-preop", new DateTime(2026, 10, 16, 9, 30, 0));
        return sut;
    }

    [Fact]
    public void StatusMaterialUsageEnum_ShouldContainAllRequiredValues()
    {
        Enum.GetNames<StatusMaterialUsageEnum>().Should().BeEquivalentTo(new[]
        {
            "NO_MATERIAL",
            "STAGED",
            "POSTED_TO_INV",
            "PENDING_MATERIAL_FINALIZATION"
        });
    }

    [Fact]
    public void Create_ShouldInitializeExtensionFieldsWithSafeDefaults()
    {
        var sut = OpCaseModel.Create(CreateSampleOrderOp(), new DateTime(2026, 10, 16, 8, 0, 0));

        sut.StatusMaterialUsage.Should().Be("NO_MATERIAL");
        sut.BillingStatus.Should().Be("PENDING");
        sut.StatusBilling.Should().Be("PENDING");
        sut.EmrStatus.Should().Be("NOT_STARTED");
        sut.StatusEmr.Should().Be("NOT_STARTED");
        sut.RoomIn.Should().BeNull();
        sut.RoomOut.Should().BeNull();
        sut.OccupancyDuration.Should().BeNull();
        sut.EarlyExitStatus.Should().BeEmpty();
        sut.EarlyExitDoctorId.Should().BeEmpty();
        sut.EarlyExitNotes.Should().BeEmpty();
    }

    [Theory]
    [InlineData(StatusMaterialUsageEnum.NO_MATERIAL, "NO_MATERIAL")]
    [InlineData(StatusMaterialUsageEnum.STAGED, "STAGED")]
    [InlineData(StatusMaterialUsageEnum.POSTED_TO_INV, "POSTED_TO_INV")]
    [InlineData(StatusMaterialUsageEnum.PENDING_MATERIAL_FINALIZATION, "PENDING_MATERIAL_FINALIZATION")]
    public void UpdateMaterialStatus_WithEnum_ShouldSetExpectedStatusAndIncrementVersion(
        StatusMaterialUsageEnum status,
        string expected)
    {
        var sut = OpCaseModel.Create(CreateSampleOrderOp());
        var initialVersion = sut.AggregateVersion;

        sut.UpdateMaterialStatus(status);

        sut.StatusMaterialUsage.Should().Be(expected);
        sut.AggregateVersion.Should().Be(initialVersion + 1);
    }

    [Fact]
    public void UpdateMaterialStatus_WithWhitespace_ShouldFallbackToNoMaterial()
    {
        var sut = OpCaseModel.Create(CreateSampleOrderOp());
        sut.UpdateMaterialStatus("  staged  ");
        sut.StatusMaterialUsage.Should().Be("STAGED");

        sut.UpdateMaterialStatus("   ");
        sut.StatusMaterialUsage.Should().Be("NO_MATERIAL");
    }

    [Fact]
    public void RoomMilestones_WhenStartedAndFinished_ShouldComputeRoomInRoomOutAndOccupancyDuration()
    {
        var sut = CreatePreOpClearedCase();
        var roomIn = new DateTime(2026, 10, 16, 10, 0, 0);
        var roomOut = new DateTime(2026, 10, 16, 11, 45, 0);

        sut.StartIntraOp(roomIn);

        sut.RoomIn.Should().Be(roomIn);
        sut.RoomOut.Should().BeNull();
        sut.OccupancyDuration.Should().BeNull();

        sut.SetWhoChecklist(true, true, true, "SPEC-01");
        sut.SetActualTeam([
            ("DOC-1", "OPERATOR", true),
            ("DOC-2", "ANESTESI", true),
            ("NS-1", "PERAWAT", true)
        ]);
        sut.FinishIntraOp(roomOut);

        sut.RoomIn.Should().Be(roomIn);
        sut.RoomOut.Should().Be(roomOut);
        sut.OccupancyDuration.Should().Be(TimeSpan.FromMinutes(105));
        sut.BillingStatus.Should().Be("BILLED");
        sut.StatusBilling.Should().Be("BILLED");
    }

    [Fact]
    public void SaveProgress_WithUpdatedRoomIn_ShouldUpdateRoomInAndOccupancyDuration()
    {
        var sut = CreatePreOpClearedCase();
        var initialRoomIn = new DateTime(2026, 10, 16, 10, 0, 0);
        var correctedRoomIn = new DateTime(2026, 10, 16, 10, 15, 0);
        var roomOut = new DateTime(2026, 10, 16, 11, 15, 0);

        sut.StartIntraOp(initialRoomIn);
        sut.SaveProgress(correctedRoomIn, new Dictionary<string, string?> { ["note"] = "adjusted" });

        sut.RoomIn.Should().Be(correctedRoomIn);

        sut.SetWhoChecklist(true, true, true, null);
        sut.SetActualTeam([
            ("DOC-1", "OPERATOR", true),
            ("DOC-2", "ANESTESI", true),
            ("NS-1", "PERAWAT", true)
        ]);
        sut.FinishIntraOp(roomOut);

        sut.OccupancyDuration.Should().Be(TimeSpan.FromHours(1));
    }

    [Fact]
    public void CrossDomainStatus_UpdateBillingAndEmrStatus_ShouldSyncPropertiesAndIncrementVersion()
    {
        var sut = OpCaseModel.Create(CreateSampleOrderOp());
        var v0 = sut.AggregateVersion;

        sut.UpdateBillingStatus("  closed ");
        sut.BillingStatus.Should().Be("CLOSED");
        sut.StatusBilling.Should().Be("CLOSED");
        sut.AggregateVersion.Should().Be(v0 + 1);

        sut.UpdateEmrStatus(" signed_off ");
        sut.EmrStatus.Should().Be("SIGNED_OFF");
        sut.StatusEmr.Should().Be("SIGNED_OFF");
        sut.AggregateVersion.Should().Be(v0 + 2);
    }

    [Fact]
    public void StartIntraOp_WithCitoOverride_ShouldSetEmrStatusPendingSignOff()
    {
        var orderOp = CreateSampleOrderOp(UrgencyLevelEnum.Cito);
        var sut = OpCaseModel.Create(orderOp);
        sut.Schedule(CreateSampleSchedule(orderOp));

        sut.StartIntraOp(
            new DateTime(2026, 10, 16, 10, 0, 0),
            citoOverride: true,
            citoOverrideReason: "Perdarahan masif membutuhkan operasi segera");

        sut.EmrStatus.Should().Be("PENDING_EMR_SIGNOFF");
        sut.StatusEmr.Should().Be("PENDING_EMR_SIGNOFF");
    }

    [Fact]
    public void EarlyExit_ShouldSetEarlyExitFieldsRoomOutOccupancyDurationAndStatuses()
    {
        var sut = CreatePreOpClearedCase();
        var roomIn = new DateTime(2026, 10, 16, 10, 0, 0);
        var roomOut = new DateTime(2026, 10, 16, 10, 35, 0);
        sut.StartIntraOp(roomIn);

        sut.EarlyExit(roomOut, "  DOC-LEAD  ", "  Pasien mengalami bradikardi berat sebelum insisi  ", hasConfirmedTariffs: true);

        sut.OrderOpState.Should().Be(OpCaseStateEnum.RecoveryStarted);
        sut.RoomIn.Should().Be(roomIn);
        sut.RoomOut.Should().Be(roomOut);
        sut.OccupancyDuration.Should().Be(TimeSpan.FromMinutes(35));
        sut.EarlyExitStatus.Should().Be("EARLY_EXIT_PENDING_EMR");
        sut.EarlyExitDoctorId.Should().Be("DOC-LEAD");
        sut.EarlyExitNotes.Should().Be("Pasien mengalami bradikardi berat sebelum insisi");
        sut.EarlyExitReason.Should().Be("Pasien mengalami bradikardi berat sebelum insisi");
        sut.EmrStatus.Should().Be("EARLY_EXIT_PENDING_EMR");
        sut.BillingStatus.Should().Be("BILLED");
    }

    [Fact]
    public void EarlyExit_WithoutConfirmedTariffs_ShouldSetBillingStatusNoBilling()
    {
        var sut = CreatePreOpClearedCase();
        sut.StartIntraOp(new DateTime(2026, 10, 16, 10, 0, 0));

        sut.EarlyExit(new DateTime(2026, 10, 16, 10, 20, 0), "DOC-LEAD", "Operasi dibatalkan karena kondisi hemodinamik");

        sut.BillingStatus.Should().Be("NO_BILLING");
        sut.EarlyExitStatus.Should().Be("EARLY_EXIT_PENDING_EMR");
    }

    [Fact]
    public void ApplyEmrCallback_AfterEarlyExit_ShouldTransitionEarlyExitStatusAndEmrStatusToAbortedVerified()
    {
        var sut = CreatePreOpClearedCase();
        sut.StartIntraOp(new DateTime(2026, 10, 16, 10, 0, 0));
        sut.EarlyExit(new DateTime(2026, 10, 16, 10, 30, 0), "DOC-LEAD", "Kondisi pasien tidak stabil untuk anestesi");

        sut.ApplyEmrCallback("EMR-REF-99", "SIGNED_OFF");

        sut.EmrReferenceId.Should().Be("EMR-REF-99");
        sut.EmrStatus.Should().Be("ABORTED_VERIFIED");
        sut.EarlyExitStatus.Should().Be("ABORTED_VERIFIED");
    }

    [Fact]
    public void EarlyExit_WithInvalidInputs_ShouldThrowKmoBusinessException()
    {
        var sut = CreatePreOpClearedCase();
        var roomIn = new DateTime(2026, 10, 16, 10, 0, 0);
        sut.StartIntraOp(roomIn);

        FluentActions.Invoking(() => sut.EarlyExit(roomIn, "DOC-1", "Alasan cukup panjang"))
            .Should().Throw<KmoBusinessException>()
            .Where(ex => ex.Code == "KMO_INVALID_TIMESTAMP");

        FluentActions.Invoking(() => sut.EarlyExit(roomIn.AddMinutes(10), " ", "Alasan cukup panjang"))
            .Should().Throw<KmoBusinessException>()
            .Where(ex => ex.Code == "KMO_INVALID_EARLY_EXIT");

        FluentActions.Invoking(() => sut.EarlyExit(roomIn.AddMinutes(10), "DOC-1", "Pendek"))
            .Should().Throw<KmoBusinessException>()
            .Where(ex => ex.Code == "KMO_INVALID_EARLY_EXIT");
    }
}
