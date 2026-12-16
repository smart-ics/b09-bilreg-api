using Bilreg.Api.Consumers;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.Shared.EmrOrderImpleFeature;
using FluentAssertions;
using MassTransit;
using Microsoft.Extensions.Logging;
using Moq;
using MyHospital.MsgContract.Emr.MedisEvents;
using Xunit;

namespace Bilreg.Test.ChargeContext.TindakanFeature;

public class ChartOrderTindakanConsumerTest
{
    private readonly Mock<IEmrOrderTdkGateway> _gatewayMock = new();
    private readonly Mock<IEmrOrderTdkAutoGenerateService> _autoGenerateMock = new();
    private readonly Mock<ITindakanTimelineRefreshPublisher> _publisherMock = new();
    private readonly Mock<ILogger<ChartOrderTindakanConsumer>> _loggerMock = new();

    private ChartOrderTindakanConsumer CreateSut() => new(
        _gatewayMock.Object,
        _autoGenerateMock.Object,
        _publisherMock.Object,
        _loggerMock.Object);

    [Fact]
    public async Task ConsumeChartAdded_CallsAutoGenerateAndPublishesOrderChangedForAllValidOrders()
    {
        var sut = CreateSut();
        var orders = new List<EmrOrderTdkDto>
        {
            new() { ChartId = "CH01", ChartOrderId = "CO01", RegId = "REG01", LayananId = "LAY01" }
        };

        _gatewayMock
            .Setup(x => x.GetByChartAsync("CH01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkQueryResult(true, orders));
        _autoGenerateMock
            .Setup(x => x.TryAutoGenerateByChartAsync("CH01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkAutoGenerateResult([])); // e.g. non-Umum/BPJS manual order

        var contextMock = new Mock<ConsumeContext<ChartAddedNotifEvent>>();
        contextMock.SetupGet(x => x.Message).Returns(new ChartAddedNotifEvent("CH01"));
        contextMock.SetupGet(x => x.CancellationToken).Returns(CancellationToken.None);

        await sut.Consume(contextMock.Object);

        _autoGenerateMock.Verify(
            x => x.TryAutoGenerateByChartAsync("CH01", It.IsAny<CancellationToken>()),
            Times.Once);
        _publisherMock.Verify(
            x => x.PublishRefreshHint("REG01", "LAY01", "OrderChanged", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ConsumeChartUpdated_CallsAutoGenerateAndPublishesOrderChanged()
    {
        var sut = CreateSut();
        var orders = new List<EmrOrderTdkDto>
        {
            new() { ChartId = "CH01", ChartOrderId = "CO01", RegId = "REG01", LayananId = "LAY01" }
        };

        _gatewayMock
            .Setup(x => x.GetByChartAsync("CH01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkQueryResult(true, orders));
        _autoGenerateMock
            .Setup(x => x.TryAutoGenerateByChartAsync("CH01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkAutoGenerateResult(["CO01"]));

        var contextMock = new Mock<ConsumeContext<ChartUpdatedNotifEvent>>();
        contextMock.SetupGet(x => x.Message).Returns(new ChartUpdatedNotifEvent("CH01"));
        contextMock.SetupGet(x => x.CancellationToken).Returns(CancellationToken.None);

        await sut.Consume(contextMock.Object);

        _autoGenerateMock.Verify(
            x => x.TryAutoGenerateByChartAsync("CH01", It.IsAny<CancellationToken>()),
            Times.Once);
        _publisherMock.Verify(
            x => x.PublishRefreshHint("REG01", "LAY01", "OrderChanged", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ConsumeChartAdded_WhenGatewayFails_ThrowsToTriggerMassTransitRetry()
    {
        var sut = CreateSut();
        _gatewayMock
            .Setup(x => x.GetByChartAsync("CH01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkQueryResult(false, [], "EMR25 timeout"));

        var contextMock = new Mock<ConsumeContext<ChartAddedNotifEvent>>();
        contextMock.SetupGet(x => x.Message).Returns(new ChartAddedNotifEvent("CH01"));
        contextMock.SetupGet(x => x.CancellationToken).Returns(CancellationToken.None);

        var act = async () => await sut.Consume(contextMock.Object);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*EMR25 timeout*");
    }
}
