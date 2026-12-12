using Bilreg.Application.IgdContext.TindakanIgdFeature;
using Bilreg.Application.Shared.EmrLabelFeature;
using FluentAssertions;
using Moq;
using Xunit;

namespace Bilreg.Test.IgdContext.TindakanIgdFeature;

public class TindakanIgdEmrLabelDeliveredHandlerTest
{
    private readonly Mock<ITindakanIgdEmrLabelUpdater> _updaterMock = new();
    private readonly Mock<IEmrLabelOutboundEnqueueService> _enqueueServiceMock = new();

    private TindakanIgdEmrLabelDeliveredHandler CreateSut(bool withEnqueueService = true) =>
        withEnqueueService
            ? new(_updaterMock.Object, _enqueueServiceMock.Object)
            : new(_updaterMock.Object);

    [Fact]
    public void SourceContext_ShouldBeIgdTindakan()
    {
        CreateSut().SourceContext.Should().Be("Igd.Tindakan");
    }

    [Fact]
    public async Task HandleAsync_WhenTindakanIgdExists_UpdatesEmrLabelIdAndDoesNotEnqueueDelete()
    {
        _updaterMock
            .Setup(x => x.TryUpdateEmrLabelIdIfExists("TKI000000001", "01JEMRLABEL000000000000001"))
            .Returns(true);

        var evt = new EmrLabelDeliveredEvent(
            QueueId: "ELQ000000001",
            SourceContext: "Igd.Tindakan",
            RegId: "RG00000001",
            ReffId: "TKI000000001",
            LabelTypeId: "09",
            EmrLabelId: "01JEMRLABEL000000000000001",
            DeliveredAt: new DateTime(2026, 12, 9, 10, 0, 0));

        await CreateSut().HandleAsync(evt);

        _updaterMock.Verify(
            x => x.TryUpdateEmrLabelIdIfExists("TKI000000001", "01JEMRLABEL000000000000001"),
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
    public async Task HandleAsync_WhenTindakanIgdAlreadyDeleted_CallsCancelOrEnqueueDelete()
    {
        _updaterMock
            .Setup(x => x.TryUpdateEmrLabelIdIfExists("TKI000000001", "01JEMRLABEL000000000000001"))
            .Returns(false);

        var deliveredAt = new DateTime(2026, 12, 9, 10, 0, 0);
        var evt = new EmrLabelDeliveredEvent(
            QueueId: "ELQ000000001",
            SourceContext: "Igd.Tindakan",
            RegId: "RG00000001",
            ReffId: "TKI000000001",
            LabelTypeId: "09",
            EmrLabelId: "01JEMRLABEL000000000000001",
            DeliveredAt: deliveredAt);

        await CreateSut().HandleAsync(evt);

        _updaterMock.Verify(
            x => x.TryUpdateEmrLabelIdIfExists("TKI000000001", "01JEMRLABEL000000000000001"),
            Times.Once);
        _enqueueServiceMock.Verify(
            x => x.CancelOrEnqueueDelete(
                "RG00000001",
                "TKI000000001",
                "09",
                "Igd.Tindakan",
                "01JEMRLABEL000000000000001",
                deliveredAt),
            Times.Once);
    }

    [Fact]
    public async Task HandleAsync_WhenTindakanIgdAlreadyDeletedAndEnqueueServiceIsNull_DoesNotThrow()
    {
        _updaterMock
            .Setup(x => x.TryUpdateEmrLabelIdIfExists("TKI000000001", "01JEMRLABEL000000000000001"))
            .Returns(false);

        var evt = new EmrLabelDeliveredEvent(
            QueueId: "ELQ000000001",
            SourceContext: "Igd.Tindakan",
            RegId: "RG00000001",
            ReffId: "TKI000000001",
            LabelTypeId: "09",
            EmrLabelId: "01JEMRLABEL000000000000001",
            DeliveredAt: new DateTime(2026, 12, 9, 10, 0, 0));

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
            SourceContext: "Igd.Tindakan",
            RegId: "RG00000001",
            ReffId: "TKI000000001",
            LabelTypeId: "09",
            EmrLabelId: emrLabelId,
            DeliveredAt: new DateTime(2026, 12, 9, 10, 0, 0));

        await CreateSut().HandleAsync(evt);

        _updaterMock.Verify(
            x => x.TryUpdateEmrLabelIdIfExists(It.IsAny<string>(), It.IsAny<string>()),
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
            SourceContext: "Igd.Tindakan",
            RegId: "RG00000001",
            ReffId: "",
            LabelTypeId: "09",
            EmrLabelId: "01JEMRLABEL000000000000001",
            DeliveredAt: new DateTime(2026, 12, 9, 10, 0, 0));

        await CreateSut().HandleAsync(evt);

        _updaterMock.Verify(
            x => x.TryUpdateEmrLabelIdIfExists(It.IsAny<string>(), It.IsAny<string>()),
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
