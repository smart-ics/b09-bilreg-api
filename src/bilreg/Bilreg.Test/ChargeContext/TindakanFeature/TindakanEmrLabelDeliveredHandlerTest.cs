using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.Shared.EmrLabelFeature;
using FluentAssertions;
using Moq;
using Xunit;

namespace Bilreg.Test.ChargeContext.TindakanFeature;

public class TindakanEmrLabelDeliveredHandlerTest
{
    private readonly Mock<ITindakanEmrLabelUpdater> _updaterMock = new();
    private readonly Mock<IEmrLabelOutboundEnqueueService> _enqueueServiceMock = new();

    private TindakanEmrLabelDeliveredHandler CreateSut(bool withEnqueueService = true) =>
        withEnqueueService
            ? new(_updaterMock.Object, _enqueueServiceMock.Object)
            : new(_updaterMock.Object);

    [Fact]
    public void SourceContext_ShouldBeChargeTindakan()
    {
        CreateSut().SourceContext.Should().Be("Charge.Tindakan");
    }

    [Fact]
    public async Task HandleAsync_WhenTindakanIsActive_UpdatesEmrLabelIdAndDoesNotEnqueueDelete()
    {
        _updaterMock
            .Setup(x => x.TryUpdateEmrLabelIdIfActive("TDK0000001", "01JEMRLABEL000000000000001"))
            .Returns(true);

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
            x => x.TryUpdateEmrLabelIdIfActive("TDK0000001", "01JEMRLABEL000000000000001"),
            Times.Once);
        _enqueueServiceMock.Verify(
            x => x.CancelOrEnqueueDelete(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string?>(),
                It.IsAny<DateTime>()),
            Times.Never);
    }

    [Fact]
    public async Task HandleAsync_WhenTindakanAlreadyVoided_CallsCancelOrEnqueueDelete()
    {
        _updaterMock
            .Setup(x => x.TryUpdateEmrLabelIdIfActive("TDK0000001", "01JEMRLABEL000000000000001"))
            .Returns(false);

        var deliveredAt = new DateTime(2026, 12, 3, 15, 0, 0);
        var evt = new EmrLabelDeliveredEvent(
            QueueId: "ELQ000000001",
            SourceContext: "Charge.Tindakan",
            RegId: "RG00000001",
            ReffId: "TDK0000001",
            LabelTypeId: "09",
            EmrLabelId: "01JEMRLABEL000000000000001",
            DeliveredAt: deliveredAt);

        await CreateSut().HandleAsync(evt);

        _updaterMock.Verify(
            x => x.TryUpdateEmrLabelIdIfActive("TDK0000001", "01JEMRLABEL000000000000001"),
            Times.Once);
        _enqueueServiceMock.Verify(
            x => x.CancelOrEnqueueDelete(
                "RG00000001",
                "TDK0000001",
                "09",
                "Charge.Tindakan",
                "01JEMRLABEL000000000000001",
                deliveredAt),
            Times.Once);
    }

    [Fact]
    public async Task HandleAsync_WhenTindakanAlreadyVoidedAndEnqueueServiceIsNull_DoesNotThrow()
    {
        _updaterMock
            .Setup(x => x.TryUpdateEmrLabelIdIfActive("TDK0000001", "01JEMRLABEL000000000000001"))
            .Returns(false);

        var evt = new EmrLabelDeliveredEvent(
            QueueId: "ELQ000000001",
            SourceContext: "Charge.Tindakan",
            RegId: "RG00000001",
            ReffId: "TDK0000001",
            LabelTypeId: "09",
            EmrLabelId: "01JEMRLABEL000000000000001",
            DeliveredAt: new DateTime(2026, 12, 3, 15, 0, 0));

        var act = async () => await CreateSut(withEnqueueService: false).HandleAsync(evt);

        await act.Should().NotThrowAsync();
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
            x => x.TryUpdateEmrLabelIdIfActive(It.IsAny<string>(), It.IsAny<string>()),
            Times.Never);
        _enqueueServiceMock.Verify(
            x => x.CancelOrEnqueueDelete(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string?>(),
                It.IsAny<DateTime>()),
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
            x => x.TryUpdateEmrLabelIdIfActive(It.IsAny<string>(), It.IsAny<string>()),
            Times.Never);
        _enqueueServiceMock.Verify(
            x => x.CancelOrEnqueueDelete(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string?>(),
                It.IsAny<DateTime>()),
            Times.Never);
    }

    [Fact]
    public async Task HandleAsync_WhenEventIsNull_ThrowsArgumentNullException()
    {
        var act = async () => await CreateSut().HandleAsync(null!);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }
}
