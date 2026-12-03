using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Application.Shared.EmrLabelFeature;
using FluentAssertions;
using Moq;
using Xunit;

namespace Bilreg.Test.LabContext.LabResultFeature;

public class LabEmrLabelDeliveredHandlerTest
{
    private readonly Mock<ILabResultEmrLabelUpdater> _updaterMock = new();

    private LabEmrLabelDeliveredHandler CreateSut() => new(_updaterMock.Object);

    [Fact]
    public void SourceContext_ShouldBeLabHasilLab()
    {
        CreateSut().SourceContext.Should().Be("Lab.HasilLab");
    }

    [Fact]
    public async Task HandleAsync_WhenEmrLabelIdIsPresent_CallsUpdateEmrLabelIdByBillingTindakanId()
    {
        var evt = new EmrLabelDeliveredEvent(
            QueueId: "ELQ000000001",
            SourceContext: "Lab.HasilLab",
            RegId: "RG00000001",
            ReffId: "TDK0000001",
            LabelTypeId: "06",
            EmrLabelId: "01JEMRLABEL000000000000001",
            DeliveredAt: new DateTime(2026, 12, 3, 15, 0, 0));

        await CreateSut().HandleAsync(evt);

        _updaterMock.Verify(
            x => x.UpdateEmrLabelIdByBillingTindakanId("TDK0000001", "01JEMRLABEL000000000000001"),
            Times.Once);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task HandleAsync_WhenEmrLabelIdIsNullOrWhitespace_DoesNotCallUpdater(string? emrLabelId)
    {
        var evt = new EmrLabelDeliveredEvent(
            QueueId: "ELQ000000001",
            SourceContext: "Lab.HasilLab",
            RegId: "RG00000001",
            ReffId: "TDK0000001",
            LabelTypeId: "06",
            EmrLabelId: emrLabelId,
            DeliveredAt: new DateTime(2026, 12, 3, 15, 0, 0));

        await CreateSut().HandleAsync(evt);

        _updaterMock.Verify(
            x => x.UpdateEmrLabelIdByBillingTindakanId(It.IsAny<string>(), It.IsAny<string>()),
            Times.Never);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task HandleAsync_WhenReffIdIsEmptyOrWhitespace_DoesNotCallUpdater(string reffId)
    {
        var evt = new EmrLabelDeliveredEvent(
            QueueId: "ELQ000000001",
            SourceContext: "Lab.HasilLab",
            RegId: "RG00000001",
            ReffId: reffId,
            LabelTypeId: "06",
            EmrLabelId: "01JEMRLABEL000000000000001",
            DeliveredAt: new DateTime(2026, 12, 3, 15, 0, 0));

        await CreateSut().HandleAsync(evt);

        _updaterMock.Verify(
            x => x.UpdateEmrLabelIdByBillingTindakanId(It.IsAny<string>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task HandleAsync_WhenEventIsNull_ThrowsArgumentNullException()
    {
        var act = async () => await CreateSut().HandleAsync(null!);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }
}
