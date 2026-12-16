using Bilreg.Application.Shared.EmrOrderImpleFeature;
using Bilreg.Domain.Shared.EmrOrderImpleFeature;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.Shared.EmrOrderImpleFeature;

public class EmrOrderImpleQueueProcessorTest
{
    private readonly Mock<IEmrOrderImpleOutboundQueueRepo> _queueRepo = new();
    private readonly Mock<IEmrOrderTdkGateway> _gateway = new();
    private readonly Mock<ILogger<EmrOrderImpleQueueProcessor>> _logger = new();

    private EmrOrderImpleQueueProcessor CreateSut()
        => new(_queueRepo.Object, _gateway.Object, _logger.Object);

    private static EmrOrderImpleOutboundQueueModel CreatePendingQueue(
        string regId = "RG00000001",
        string chartOrderItemId = "COI0000001",
        string impleId = "TU00000001")
        => EmrOrderImpleOutboundQueueModel.Create(
            regId: regId,
            chartOrderItemId: chartOrderItemId,
            impleId: impleId,
            maxRetryCount: 10,
            createdAt: new DateTime(2026, 12, 15, 10, 0, 0));

    [Fact]
    public async Task ProcessOne_WhenDeleteSucceeds_DeletesQueueEntity()
    {
        var queue = CreatePendingQueue();
        var steps = new List<string>();

        _queueRepo
            .Setup(x => x.LoadEntity(It.Is<IEmrOrderImpleOutboundQueueKey>(k => k.QueueId == queue.QueueId)))
            .Returns(MayBe.From(queue));
        _queueRepo
            .Setup(x => x.SaveChanges(It.IsAny<EmrOrderImpleOutboundQueueModel>()))
            .Callback<EmrOrderImpleOutboundQueueModel>(q => steps.Add($"Save:{q.Status}"));
        _queueRepo
            .Setup(x => x.DeleteEntity(It.Is<IEmrOrderImpleOutboundQueueKey>(k => k.QueueId == queue.QueueId)))
            .Callback<IEmrOrderImpleOutboundQueueKey>(_ => steps.Add("Delete"));

        _gateway
            .Setup(x => x.DeleteImplementationAsync(queue.ImpleId, queue.ChartOrderItemId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkDeleteResult(true, null));

        var result = await CreateSut().ProcessOne(queue.QueueId);

        result.Success.Should().BeTrue();
        result.QueueId.Should().Be(queue.QueueId);
        result.ErrorMessage.Should().BeNull();
        steps.Should().Equal("Save:Processing", "Delete");
    }

    [Fact]
    public async Task ProcessOne_WhenDeleteFails_MarksFailedAndIncrementsRetryCount()
    {
        var queue = CreatePendingQueue();

        _queueRepo
            .Setup(x => x.LoadEntity(It.Is<IEmrOrderImpleOutboundQueueKey>(k => k.QueueId == queue.QueueId)))
            .Returns(MayBe.From(queue));
        _gateway
            .Setup(x => x.DeleteImplementationAsync(queue.ImpleId, queue.ChartOrderItemId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkDeleteResult(false, "Timeout contacting EMR25"));

        var result = await CreateSut().ProcessOne(queue.QueueId);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("Timeout contacting EMR25");
        queue.Status.Should().Be(EmrOrderImpleQueueStatusEnum.Failed);
        queue.RetryCount.Should().Be(1);
        queue.LastError.Should().Contain("Timeout contacting EMR25");

        _queueRepo.Verify(x => x.DeleteEntity(It.IsAny<IEmrOrderImpleOutboundQueueKey>()), Times.Never);
        _queueRepo.Verify(x => x.SaveChanges(queue), Times.Exactly(2));
    }

    [Fact]
    public async Task ProcessBatch_ProcessesInFifoOrderAndIsolatesFailures()
    {
        var first = CreatePendingQueue("RG00000001", "COI001", "TU00000001");
        var second = CreatePendingQueue("RG00000002", "COI002", "TU00000002");
        var callOrder = new List<string>();

        _queueRepo
            .Setup(x => x.ListProcessable(20, 10))
            .Returns([first, second]);
        _queueRepo
            .Setup(x => x.LoadEntity(It.Is<IEmrOrderImpleOutboundQueueKey>(k => k.QueueId == first.QueueId)))
            .Returns(MayBe.From(first));
        _queueRepo
            .Setup(x => x.LoadEntity(It.Is<IEmrOrderImpleOutboundQueueKey>(k => k.QueueId == second.QueueId)))
            .Returns(MayBe.From(second));

        _gateway
            .Setup(x => x.DeleteImplementationAsync("TU00000001", "COI001", It.IsAny<CancellationToken>()))
            .Callback(() => callOrder.Add("TU00000001"))
            .ReturnsAsync(new EmrOrderTdkDeleteResult(false, "Network error"));
        _gateway
            .Setup(x => x.DeleteImplementationAsync("TU00000002", "COI002", It.IsAny<CancellationToken>()))
            .Callback(() => callOrder.Add("TU00000002"))
            .ReturnsAsync(new EmrOrderTdkDeleteResult(true, null));

        var batchResult = await CreateSut().ProcessBatch(20, 10);

        batchResult.ProcessedCount.Should().Be(2);
        batchResult.SucceededCount.Should().Be(1);
        batchResult.FailedCount.Should().Be(1);
        callOrder.Should().Equal("TU00000001", "TU00000002");
        _queueRepo.Verify(x => x.DeleteEntity(It.Is<IEmrOrderImpleOutboundQueueKey>(k => k.QueueId == second.QueueId)), Times.Once);
        _queueRepo.Verify(x => x.DeleteEntity(It.Is<IEmrOrderImpleOutboundQueueKey>(k => k.QueueId == first.QueueId)), Times.Never);
    }
}
