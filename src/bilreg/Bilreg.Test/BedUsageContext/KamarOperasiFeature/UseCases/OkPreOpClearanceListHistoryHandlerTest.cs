using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using FluentAssertions;
using Moq;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature.UseCases;

public class OkPreOpClearanceListHistoryHandlerTest
{
    private readonly Mock<IPreOpClearanceRepo> _clearanceRepoMock = new();

    private OkPreOpClearanceListHistoryHandler CreateSut() =>
        new(_clearanceRepoMock.Object);

    [Fact]
    public async Task Handle_WithValidScheduleOpId_ReturnsOrderedMultiRecordHistory()
    {
        var attempt1 = PreOpClearanceModel.Create(
            "SCH-001", "ORD-001", "REG-001", 1,
            "PRW-01", "DOC-01", "perawat-01", new DateTime(2026, 12, 8, 7, 0, 0));
        attempt1.UpdateChecklist(
            [new(PreOpChecklistItemType.PatientIdentity, ChecklistItemStatusEnum.Failed, "Gelang identitas belum terpasang")],
            "perawat-01",
            new DateTime(2026, 12, 8, 7, 10, 0));
        attempt1.Reject("Hasil lab belum lengkap", "perawat-01", new DateTime(2026, 12, 8, 7, 15, 0));

        var attempt2 = PreOpClearanceModel.Create(
            "SCH-001", "ORD-001", "REG-001", 2,
            "PRW-01", "DOC-01", "perawat-02", new DateTime(2026, 12, 8, 8, 0, 0));
        attempt2.EmergencyOverride(
            "DOC-01",
            "Perdarahan aktif perlu operasi CITO segera",
            "perawat-02",
            new DateTime(2026, 12, 8, 8, 5, 0),
            UrgencyLevelEnum.Cito,
            isAuthorizedDokterPpa: true);
        attempt2.VerifyOverrideFromEmr(
            "DOC-01",
            "Tindakan CITO terverifikasi secara klinis oleh DPJP",
            new DateTime(2026, 12, 8, 10, 0, 0));

        // Return out of order to verify handler sorts by NoUrut ascending
        _clearanceRepoMock.Setup(x => x.ListByScheduleOpId("SCH-001"))
            .Returns([attempt2, attempt1]);

        var result = (await CreateSut().Handle(
            new OkPreOpClearanceListHistoryQuery("  SCH-001  "),
            CancellationToken.None)).ToList();

        result.Should().HaveCount(2);

        result[0].NoUrut.Should().Be(1);
        result[0].ClearanceStatus.Should().Be("NOT_CLEARED");
        result[0].AlasanNotCleared.Should().Be("Hasil lab belum lengkap");
        result[0].StatusSignOffOverrideEmr.Should().Be("NOT_APPLICABLE");
        result[0].ChecklistItems.Should().ContainSingle();

        result[1].NoUrut.Should().Be(2);
        result[1].ClearanceStatus.Should().Be("EMERGENCY_OVERRIDDEN");
        result[1].OverrideRecordedByUserId.Should().Be("perawat-02");
        result[1].StatusSignOffOverrideEmr.Should().Be("VERIFIED_BY_DOCTOR");
        result[1].EmrClinicalReason.Should().Be("Tindakan CITO terverifikasi secara klinis oleh DPJP");
        result[1].EmrSignOffAt.Should().Be(new DateTime(2026, 12, 8, 10, 0, 0));

        _clearanceRepoMock.Verify(x => x.ListByScheduleOpId("SCH-001"), Times.Once);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Handle_WhenScheduleOpIdEmpty_ThrowsArgumentException(string scheduleOpId)
    {
        var act = async () => await CreateSut().Handle(
            new OkPreOpClearanceListHistoryQuery(scheduleOpId),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
        _clearanceRepoMock.Verify(x => x.ListByScheduleOpId(It.IsAny<string>()), Times.Never);
    }
}
