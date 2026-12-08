using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.Shared.EmrLabelFeature;
using FluentAssertions;
using Moq;
using Xunit;

namespace Bilreg.Test.ChargeContext.TindakanFeature;

public class TindakanEmrLabelDeliveredHandlerTest
{
    private readonly Mock<ITindakanEmrLabelUpdater> _updaterMock = new();

    private TindakanEmrLabelDeliveredHandler CreateSut() => new(_updaterMock.Object);

    [Fact]
    public void SourceContext_ShouldBeChargeTindakan()
    {
        CreateSut().SourceContext.Should().Be("Charge.Tindakan");
    }

    [Fact]
    public async Task HandleAsync_WhenEmrLabelIdIsPresent_CallsUpdateEmrLabelId()
    {
        var evt = new EmrLabelDeliveredEvent(
            QueueId: "ELQ000000001",
            SourceContext: "Charge.Tindakan",
            RegId: "RG00000001",
            ReffId: "TDK0000001",
            LabelTypeId: "09",
            EmrLabelId: "01JEMRLABEL000000000000001",
            DeliveredAt: new DateTime(2026, 12, 3, 15, 0, 0));

        await CreateSut().HandleAsync(evt);

        _updaterMock.Verify(
            x => x.UpdateEmrLabelId("TDK0000001", "01JEMRLABEL000000000000001"),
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
            SourceContext: "Charge.Tindakan",
            RegId: "RG00000001",
            ReffId: "TDK0000001",
            LabelTypeId: "09",
            EmrLabelId: emrLabelId,
            DeliveredAt: new DateTime(2026, 12, 3, 15, 0, 0));

        await CreateSut().HandleAsync(evt);

        _updaterMock.Verify(
            x => x.UpdateEmrLabelId(It.IsAny<string>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task HandleAsync_WhenReffIdIsEmpty_DoesNotCallUpdater()
    {
        var evt = new EmrLabelDeliveredEvent(
            QueueId: "ELQ000000001",
            SourceContext: "Charge.Tindakan",
            RegId: "RG00000001",
            ReffId: "",
            LabelTypeId: "09",
            EmrLabelId: "01JEMRLABEL000000000000001",
            DeliveredAt: new DateTime(2026, 12, 3, 15, 0, 0));

        await CreateSut().HandleAsync(evt);

        _updaterMock.Verify(
            x => x.UpdateEmrLabelId(It.IsAny<string>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task HandleAsync_WhenEventIsNull_ThrowsArgumentNullException()
    {
        var act = async () => await CreateSut().HandleAsync(null!);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }
}
