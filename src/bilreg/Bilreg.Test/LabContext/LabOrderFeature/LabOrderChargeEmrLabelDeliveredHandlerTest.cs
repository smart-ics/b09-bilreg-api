using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Application.Shared.EmrLabelFeature;
using FluentAssertions;
using Moq;
using Xunit;

namespace Bilreg.Test.LabContext.LabOrderFeature;

public class LabOrderChargeEmrLabelDeliveredHandlerTest
{
    private readonly Mock<ILabOrderItemEmrLabelUpdater> _updaterMock = new();

    private LabOrderChargeEmrLabelDeliveredHandler CreateSut() => new(_updaterMock.Object);

    [Fact]
    public void SourceContext_ShouldBeLabOrderCharge()
    {
        CreateSut().SourceContext.Should().Be("Lab.OrderCharge");
    }

    [Theory]
    [InlineData("LO2612030001-01", "LO2612030001", 1)]
    [InlineData("LO2612030001-12", "LO2612030001", 12)]
    public async Task HandleAsync_WhenReffIdAndEmrLabelIdAreValid_CallsUpdater(
        string reffId, string expectedOrderId, int expectedItemNo)
    {
        var evt = new EmrLabelDeliveredEvent(
            QueueId: "ELQ000000001",
            SourceContext: "Lab.OrderCharge",
            RegId: "RG00000001",
            ReffId: reffId,
            LabelTypeId: "09",
            EmrLabelId: "01JEMRLABEL000000000000001",
            DeliveredAt: new DateTime(2026, 12, 3, 15, 0, 0));

        await CreateSut().HandleAsync(evt);

        _updaterMock.Verify(
            x => x.UpdateEmrLabelId(expectedOrderId, expectedItemNo, "01JEMRLABEL000000000000001"),
            Times.Once);
    }

    [Fact]
    public async Task HandleAsync_WhenOrderIdContainsHyphen_ParsesUsingLastHyphen()
    {
        var evt = new EmrLabelDeliveredEvent(
            QueueId: "ELQ000000002",
            SourceContext: "Lab.OrderCharge",
            RegId: "RG00000001",
            ReffId: "LO-2612-0001-02",
            LabelTypeId: "09",
            EmrLabelId: "01JEMRLABEL000000000000002",
            DeliveredAt: new DateTime(2026, 12, 3, 15, 5, 0));

        await CreateSut().HandleAsync(evt);

        _updaterMock.Verify(
            x => x.UpdateEmrLabelId("LO-2612-0001", 2, "01JEMRLABEL000000000000002"),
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
            SourceContext: "Lab.OrderCharge",
            RegId: "RG00000001",
            ReffId: "LO2612030001-01",
            LabelTypeId: "09",
            EmrLabelId: emrLabelId,
            DeliveredAt: new DateTime(2026, 12, 3, 15, 0, 0));

        await CreateSut().HandleAsync(evt);

        _updaterMock.Verify(
            x => x.UpdateEmrLabelId(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>()),
            Times.Never);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("LO2612030001")]
    [InlineData("-01")]
    [InlineData("   -01")]
    [InlineData("LO2612030001-")]
    [InlineData("LO2612030001-ABC")]
    [InlineData("LO2612030001-00")]
    [InlineData("LO2612030001-0")]
    [InlineData("LO2612030001-+1")]
    public async Task HandleAsync_WhenReffIdIsEmptyOrInvalidFormat_DoesNotCallUpdater(string reffId)
    {
        var evt = new EmrLabelDeliveredEvent(
            QueueId: "ELQ000000001",
            SourceContext: "Lab.OrderCharge",
            RegId: "RG00000001",
            ReffId: reffId,
            LabelTypeId: "09",
            EmrLabelId: "01JEMRLABEL000000000000001",
            DeliveredAt: new DateTime(2026, 12, 3, 15, 0, 0));

        await CreateSut().HandleAsync(evt);

        _updaterMock.Verify(
            x => x.UpdateEmrLabelId(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task HandleAsync_WhenEventIsNull_ThrowsArgumentNullException()
    {
        var act = async () => await CreateSut().HandleAsync(null!);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }
}
