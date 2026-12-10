using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.Shared.EmrLabelFeature;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.Shared.EmrLabelFeature;

public class EmrLabelQueueProcessorTest
{
    private readonly Mock<IEmrLabelOutboundQueueRepo> _queueRepo = new();
    private readonly Mock<IEmrLabelOutboundGateway> _gateway = new();
    private readonly Mock<ILogger<EmrLabelQueueProcessor>> _logger = new();

    private EmrLabelQueueProcessor CreateSut(params IEmrLabelDeliveredHandler[] handlers) =>
        new(_queueRepo.Object, _gateway.Object, handlers, _logger.Object);

    private static EmrLabelOutboundQueueModel CreatePendingQueue(
        string regId = "RG00000001",
        string reffId = "TU0000000001",
        string labelTypeId = "09",
        string sourceContext = "Charge.Tindakan",
        string payloadJson = "{\"reffId\":\"TU0000000001\"}")
        => EmrLabelOutboundQueueModel.Create(
            regId: regId,
            reffId: reffId,
            labelTypeId: labelTypeId,
            sourceContext: sourceContext,
            payloadJson: payloadJson,
            createdAt: new DateTime(2026, 12, 3, 10, 0, 0));

    [Fact]
    public async Task ProcessOne_Success_InvokesMatchingCallbackAndDeletesQueueAtomically()
    {
        var queue = CreatePendingQueue();
        var observedSteps = new List<string>();
        EmrLabelDeliveredEvent? capturedEvent = null;

        _queueRepo
            .Setup(x => x.LoadEntity(It.Is<IEmrLabelOutboundQueueKey>(k => k.QueueId == queue.QueueId)))
            .Returns(MayBe.From(queue));
        _queueRepo
            .Setup(x => x.SaveChanges(It.IsAny<EmrLabelOutboundQueueModel>()))
            .Callback<EmrLabelOutboundQueueModel>(q => observedSteps.Add($"Save:{q.Status}"));
        _queueRepo
            .Setup(x => x.DeleteEntity(It.Is<IEmrLabelOutboundQueueKey>(k => k.QueueId == queue.QueueId)))
            .Callback<IEmrLabelOutboundQueueKey>(_ => observedSteps.Add("Delete"));

        _gateway
            .Setup(x => x.Send(queue.TargetEndpoint, queue.PayloadJson, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrLabelGatewayResult(true, null, "LBL01JTEST123"));

        var matchingHandler = new Mock<IEmrLabelDeliveredHandler>();
        matchingHandler.SetupGet(x => x.SourceContext).Returns("Charge.Tindakan");
        matchingHandler
            .Setup(x => x.HandleAsync(It.IsAny<EmrLabelDeliveredEvent>(), It.IsAny<CancellationToken>()))
            .Callback<EmrLabelDeliveredEvent, CancellationToken>((evt, _) =>
            {
                capturedEvent = evt;
                observedSteps.Add("Callback");
            })
            .Returns(Task.CompletedTask);

        var otherHandler = new Mock<IEmrLabelDeliveredHandler>();
        otherHandler.SetupGet(x => x.SourceContext).Returns("Other.Context");

        var result = await CreateSut(matchingHandler.Object, otherHandler.Object).ProcessOne(queue.QueueId);

        result.Success.Should().BeTrue();
        result.QueueId.Should().Be(queue.QueueId);
        result.ErrorMessage.Should().BeNull();
        result.EmrLabelId.Should().Be("LBL01JTEST123");

        observedSteps.Should().Equal("Save:Processing", "Callback", "Delete");
        capturedEvent.Should().NotBeNull();
        capturedEvent!.QueueId.Should().Be(queue.QueueId);
        capturedEvent.SourceContext.Should().Be("Charge.Tindakan");
        capturedEvent.RegId.Should().Be("RG00000001");
        capturedEvent.ReffId.Should().Be("TU0000000001");
        capturedEvent.LabelTypeId.Should().Be("09");
        capturedEvent.EmrLabelId.Should().Be("LBL01JTEST123");

        otherHandler.Verify(
            x => x.HandleAsync(It.IsAny<EmrLabelDeliveredEvent>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _queueRepo.Verify(
            x => x.DeleteEntity(It.Is<IEmrLabelOutboundQueueKey>(k => k.QueueId == queue.QueueId)),
            Times.Once);
    }

    [Fact]
    public async Task ProcessOne_WhenCallbackThrows_DoesNotDeleteAndMarksFailed()
    {
        var queue = CreatePendingQueue();

        _queueRepo
            .Setup(x => x.LoadEntity(It.Is<IEmrLabelOutboundQueueKey>(k => k.QueueId == queue.QueueId)))
            .Returns(MayBe.From(queue));

        _gateway
            .Setup(x => x.Send(queue.TargetEndpoint, queue.PayloadJson, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrLabelGatewayResult(true, null, "LBL01JTEST123"));

        var failingHandler = new Mock<IEmrLabelDeliveredHandler>();
        failingHandler.SetupGet(x => x.SourceContext).Returns("Charge.Tindakan");
        failingHandler
            .Setup(x => x.HandleAsync(It.IsAny<EmrLabelDeliveredEvent>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("DB update failed"));

        var result = await CreateSut(failingHandler.Object).ProcessOne(queue.QueueId);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("DB update failed");
        queue.Status.Should().Be(EmrLabelQueueStatusEnum.Failed);
        queue.RetryCount.Should().Be(1);
        queue.LastError.Should().Contain("DB update failed");

        _queueRepo.Verify(x => x.DeleteEntity(It.IsAny<IEmrLabelOutboundQueueKey>()), Times.Never);
        _queueRepo.Verify(x => x.SaveChanges(queue), Times.Exactly(2));
    }

    [Fact]
    public async Task ProcessOne_WhenGatewayReturnsFailure_MarksFailedAndDoesNotDelete()
    {
        var queue = CreatePendingQueue();

        _queueRepo
            .Setup(x => x.LoadEntity(It.Is<IEmrLabelOutboundQueueKey>(k => k.QueueId == queue.QueueId)))
            .Returns(MayBe.From(queue));

        _gateway
            .Setup(x => x.Send(queue.TargetEndpoint, queue.PayloadJson, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrLabelGatewayResult(false, "HTTP 500 Internal Server Error"));

        var handler = new Mock<IEmrLabelDeliveredHandler>();
        handler.SetupGet(x => x.SourceContext).Returns("Charge.Tindakan");

        var result = await CreateSut(handler.Object).ProcessOne(queue.QueueId);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Be("HTTP 500 Internal Server Error");
        queue.Status.Should().Be(EmrLabelQueueStatusEnum.Failed);
        queue.RetryCount.Should().Be(1);
        queue.LastError.Should().Be("HTTP 500 Internal Server Error");

        handler.Verify(
            x => x.HandleAsync(It.IsAny<EmrLabelDeliveredEvent>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _queueRepo.Verify(x => x.DeleteEntity(It.IsAny<IEmrLabelOutboundQueueKey>()), Times.Never);
        _queueRepo.Verify(x => x.SaveChanges(queue), Times.Exactly(2));
    }

    [Fact]
    public async Task ProcessOne_WhenGatewayThrows_MarksFailedAndDoesNotLeaveProcessing()
    {
        var queue = CreatePendingQueue();

        _queueRepo
            .Setup(x => x.LoadEntity(It.Is<IEmrLabelOutboundQueueKey>(k => k.QueueId == queue.QueueId)))
            .Returns(MayBe.From(queue));

        _gateway
            .Setup(x => x.Send(queue.TargetEndpoint, queue.PayloadJson, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Connection refused"));

        var result = await CreateSut().ProcessOne(queue.QueueId);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("Connection refused");
        queue.Status.Should().Be(EmrLabelQueueStatusEnum.Failed);
        queue.RetryCount.Should().Be(1);
        queue.LastError.Should().Contain("Connection refused");
        _queueRepo.Verify(x => x.DeleteEntity(It.IsAny<IEmrLabelOutboundQueueKey>()), Times.Never);
    }

    [Fact]
    public async Task ProcessBatch_FaultIsolatedPerItem_ContinuesProcessingRemainingItems()
    {
        var item1 = CreatePendingQueue(reffId: "TU001", payloadJson: "{\"id\":1}");
        var item2 = CreatePendingQueue(reffId: "TU002", payloadJson: "{\"id\":2}");
        var item3 = CreatePendingQueue(reffId: "TU003", payloadJson: "{\"id\":3}");

        _queueRepo
            .Setup(x => x.ListProcessable(20, 5))
            .Returns([item1, item2, item3]);

        _queueRepo
            .Setup(x => x.LoadEntity(It.Is<IEmrLabelOutboundQueueKey>(k => k.QueueId == item1.QueueId)))
            .Returns(MayBe.From(item1));
        _queueRepo
            .Setup(x => x.LoadEntity(It.Is<IEmrLabelOutboundQueueKey>(k => k.QueueId == item2.QueueId)))
            .Returns(MayBe.From(item2));
        _queueRepo
            .Setup(x => x.LoadEntity(It.Is<IEmrLabelOutboundQueueKey>(k => k.QueueId == item3.QueueId)))
            .Throws(new InvalidOperationException("Unexpected load error"));

        _gateway
            .Setup(x => x.Send(item1.TargetEndpoint, item1.PayloadJson, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrLabelGatewayResult(false, "HTTP 503"));
        _gateway
            .Setup(x => x.Send(item2.TargetEndpoint, item2.PayloadJson, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrLabelGatewayResult(true, null, "LBL002"));

        var batchResult = await CreateSut().ProcessBatch(20, 5);

        batchResult.ProcessedCount.Should().Be(3);
        batchResult.SucceededCount.Should().Be(1);
        batchResult.FailedCount.Should().Be(2);

        item1.Status.Should().Be(EmrLabelQueueStatusEnum.Failed);
        _queueRepo.Verify(
            x => x.DeleteEntity(It.Is<IEmrLabelOutboundQueueKey>(k => k.QueueId == item2.QueueId)),
            Times.Once);
    }

    [Fact]
    public async Task ProcessOne_DeleteOperation_Success_CallsGatewayDeleteAndDeletesQueueWithoutCallback()
    {
        var queue = EmrLabelOutboundQueueModel.Create(
            regId: "RG00000001",
            reffId: "TU0000000001",
            labelTypeId: "09",
            sourceContext: "Charge.Tindakan",
            payloadJson: "{}",
            targetEndpoint: "DELETE api/Label/LBL01JTEST",
            createdAt: new DateTime(2026, 12, 9, 10, 0, 0));

        _queueRepo
            .Setup(x => x.LoadEntity(It.Is<IEmrLabelOutboundQueueKey>(k => k.QueueId == queue.QueueId)))
            .Returns(MayBe.From(queue));
        _gateway
            .Setup(x => x.Delete("api/Label/LBL01JTEST", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrLabelGatewayResult(true, null, null));

        var handler = new Mock<IEmrLabelDeliveredHandler>();
        handler.SetupGet(x => x.SourceContext).Returns("Charge.Tindakan");

        var result = await CreateSut(handler.Object).ProcessOne(queue.QueueId);

        result.Success.Should().BeTrue();
        result.QueueId.Should().Be(queue.QueueId);
        result.ErrorMessage.Should().BeNull();
        result.EmrLabelId.Should().BeNull();

        _gateway.Verify(x => x.Delete("api/Label/LBL01JTEST", It.IsAny<CancellationToken>()), Times.Once);
        _gateway.Verify(
            x => x.Send(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
        handler.Verify(
            x => x.HandleAsync(It.IsAny<EmrLabelDeliveredEvent>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _queueRepo.Verify(
            x => x.DeleteEntity(It.Is<IEmrLabelOutboundQueueKey>(k => k.QueueId == queue.QueueId)),
            Times.Once);
    }

    [Fact]
    public async Task ProcessOne_DeleteOperation_WhenGatewayFails_MarksFailedAndDoesNotDelete()
    {
        var queue = EmrLabelOutboundQueueModel.Create(
            regId: "RG00000001",
            reffId: "TU0000000001",
            labelTypeId: "09",
            sourceContext: "Charge.Tindakan",
            payloadJson: "{}",
            targetEndpoint: "DELETE api/Label/RG00000001/TU0000000001",
            createdAt: new DateTime(2026, 12, 9, 10, 0, 0));

        _queueRepo
            .Setup(x => x.LoadEntity(It.Is<IEmrLabelOutboundQueueKey>(k => k.QueueId == queue.QueueId)))
            .Returns(MayBe.From(queue));
        _gateway
            .Setup(x => x.Delete("api/Label/RG00000001/TU0000000001", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrLabelGatewayResult(false, "HTTP 500 Internal Server Error"));

        var result = await CreateSut().ProcessOne(queue.QueueId);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Be("HTTP 500 Internal Server Error");
        queue.Status.Should().Be(EmrLabelQueueStatusEnum.Failed);
        queue.RetryCount.Should().Be(1);
        _queueRepo.Verify(x => x.DeleteEntity(It.IsAny<IEmrLabelOutboundQueueKey>()), Times.Never);
        _queueRepo.Verify(x => x.SaveChanges(queue), Times.Exactly(2));
    }
}
