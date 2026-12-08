using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using FluentAssertions;
using Moq;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature.UseCases;

public class OkPreOpClearanceListPendingEmrHandlerTest
{
    private readonly Mock<IPreOpClearanceRepo> _clearanceRepoMock = new();

    private OkPreOpClearanceListPendingEmrHandler CreateSut() =>
        new(_clearanceRepoMock.Object);

    private static PreOpClearanceModel CreatePendingOverride(
        string scheduleOpId,
        string orderOpId,
        string dokterOverrideId,
        string recordedByUserId)
    {
        var model = PreOpClearanceModel.Create(
            scheduleOpId, orderOpId, "REG-001", 1,
            "PRW-01", dokterOverrideId, recordedByUserId, new DateTime(2026, 12, 8, 8, 0, 0));
        model.EmergencyOverride(
            dokterOverrideId,
            "Bypass CITO karena ancaman nyawa pasien",
            recordedByUserId,
            new DateTime(2026, 12, 8, 8, 5, 0),
            UrgencyLevelEnum.Cito,
            isAuthorizedDokterPpa: true);
        return model;
    }

    [Fact]
    public async Task Handle_WithoutFilter_ReturnsAllPendingEmrItems()
    {
        var item1 = CreatePendingOverride("SCH-001", "ORD-001", "DOC-01", "perawat-01");
        var item2 = CreatePendingOverride("SCH-002", "ORD-002", "DOC-02", "perawat-02");

        _clearanceRepoMock.Setup(x => x.ListPendingEmrSignOff(null))
            .Returns([item1, item2]);

        var result = (await CreateSut().Handle(
            new OkPreOpClearanceListPendingEmrQuery(),
            CancellationToken.None)).ToList();

        result.Should().HaveCount(2);
        result[0].ClearanceId.Should().Be(item1.ClearanceId);
        result[0].ClearanceStatus.Should().Be("EMERGENCY_OVERRIDDEN");
        result[0].StatusSignOffOverrideEmr.Should().Be("PENDING_EMR_SIGNOFF");
        result[0].DokterOverrideId.Should().Be("DOC-01");
        result[0].OverrideRecordedByUserId.Should().Be("perawat-01");
        result[0].AlasanOverride.Should().Be("Bypass CITO karena ancaman nyawa pasien");
        result[0].CompletedAt.Should().Be(new DateTime(2026, 12, 8, 8, 5, 0));

        result[1].DokterOverrideId.Should().Be("DOC-02");
        _clearanceRepoMock.Verify(x => x.ListPendingEmrSignOff(null), Times.Once);
    }

    [Fact]
    public async Task Handle_WithDokterOverrideIdFilter_TrimsAndForwardsFilter()
    {
        var item = CreatePendingOverride("SCH-001", "ORD-001", "DOC-01", "perawat-01");
        _clearanceRepoMock.Setup(x => x.ListPendingEmrSignOff("DOC-01"))
            .Returns([item]);

        var result = (await CreateSut().Handle(
            new OkPreOpClearanceListPendingEmrQuery("  DOC-01  "),
            CancellationToken.None)).ToList();

        result.Should().ContainSingle();
        result[0].DokterOverrideId.Should().Be("DOC-01");
        _clearanceRepoMock.Verify(x => x.ListPendingEmrSignOff("DOC-01"), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenNoPendingItems_ReturnsEmptyList()
    {
        _clearanceRepoMock.Setup(x => x.ListPendingEmrSignOff(null))
            .Returns([]);

        var result = await CreateSut().Handle(
            new OkPreOpClearanceListPendingEmrQuery("   "),
            CancellationToken.None);

        result.Should().BeEmpty();
        _clearanceRepoMock.Verify(x => x.ListPendingEmrSignOff(null), Times.Once);
    }
}
