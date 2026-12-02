using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Test.LabContext.LabResultFeature;

public class LabEmrLabelQueueProcessorTest
{
    private readonly Mock<ILabEmrLabelOutboundQueueRepo> _queueRepo = new();
    private readonly Mock<ILabEmrLabelGateway> _gateway = new();
    private readonly Mock<ILogger<LabEmrLabelQueueProcessor>> _logger = new();

    private LabEmrLabelQueueProcessor CreateSut() =>
        new(_queueRepo.Object, _gateway.Object, _logger.Object);

    private static LabEmrLabelOutboundQueueModel CreatePendingQueue(
        string orderId = "LAB00000001",
        string discipline = "PK",
        string payloadJson = "{\"reffId\":\"TU001\"}")
        => LabEmrLabelOutboundQueueModel.Create(
            orderId: orderId,
            resultDocumentId: "LRD00000001",
            versionNo: 1,
            billingTindakanId: "TU001",
            discipline: discipline,
            payloadJson: payloadJson,
            createdAt: new DateTime(2026, 11, 30, 10, 0, 0));

    [Fact]
    public async Task ProcessOne_Success_MarksProcessingThenSucceeded()
    {
        var queue = CreatePendingQueue();
        var observedStatuses = new List<LabEmrLabelQueueStatusEnum>();

        _queueRepo.Setup(x => x.LoadEntity(It.IsAny<ILabEmrLabelOutboundQueueKey>()))
            .Returns((ILabEmrLabelOutboundQueueKey key) =>
                key.QueueId == queue.QueueId
                    ? MayBe.From(queue)
                    : MayBe<LabEmrLabelOutboundQueueModel>.None);

        _queueRepo.Setup(x => x.SaveChanges(It.IsAny<LabEmrLabelOutboundQueueModel>()))
            .Callback<LabEmrLabelOutboundQueueModel>(q => observedStatuses.Add(q.Status));

        _gateway.Setup(x => x.SyncHasilLab(queue.PayloadJson, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LabEmrLabelGatewayResult(true, null));

        var result = await CreateSut().ProcessOne(queue.QueueId);

        result.Success.Should().BeTrue();
        result.QueueId.Should().Be(queue.QueueId);
        result.ErrorMessage.Should().BeNull();
        observedStatuses.Should().Equal(
            LabEmrLabelQueueStatusEnum.Processing,
            LabEmrLabelQueueStatusEnum.Succeeded);
        queue.Status.Should().Be(LabEmrLabelQueueStatusEnum.Succeeded);
        queue.LastError.Should().BeEmpty();
        queue.RetryCount.Should().Be(0);
    }

    [Fact]
    public async Task ProcessOne_Failure_MarksFailedIncrementsRetryAndLogsWarning()
    {
        var queue = CreatePendingQueue();

        _queueRepo.Setup(x => x.LoadEntity(It.IsAny<ILabEmrLabelOutboundQueueKey>()))
            .Returns(MayBe.From(queue));
        _gateway.Setup(x => x.SyncHasilLab(queue.PayloadJson, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LabEmrLabelGatewayResult(false, "EMR syncHasilLab gagal: HTTP 500 Internal Server Error"));

        var result = await CreateSut().ProcessOne(queue.QueueId);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("HTTP 500");
        queue.Status.Should().Be(LabEmrLabelQueueStatusEnum.Failed);
        queue.RetryCount.Should().Be(1);
        queue.LastError.Should().Contain("HTTP 500");

        _logger.Verify(
            x => x.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, _) => v.ToString()!.Contains(queue.QueueId)),
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task ProcessOne_GatewayThrows_MarksFailedAndDoesNotLeaveProcessing()
    {
        var queue = CreatePendingQueue();

        _queueRepo.Setup(x => x.LoadEntity(It.IsAny<ILabEmrLabelOutboundQueueKey>()))
            .Returns(MayBe.From(queue));
        _gateway.Setup(x => x.SyncHasilLab(queue.PayloadJson, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Connection refused"));

        var result = await CreateSut().ProcessOne(queue.QueueId);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("Connection refused");
        queue.Status.Should().Be(LabEmrLabelQueueStatusEnum.Failed);
        queue.RetryCount.Should().Be(1);
        queue.LastError.Should().Contain("Connection refused");
    }

    [Fact]
    public async Task ProcessOne_RetryFromFailed_SucceedsAndClearsLastError()
    {
        var queue = LabEmrLabelOutboundQueueModel.Rehydrate(
            queueId: "LEQ-RETRY-1",
            orderId: "LAB00000002",
            resultDocumentId: "LRD00000002",
            versionNo: 1,
            billingTindakanId: "TU002",
            discipline: "PA",
            payloadJson: "{\"reffId\":\"TU002\"}",
            status: LabEmrLabelQueueStatusEnum.Failed,
            retryCount: 2,
            lastError: "Previous timeout",
            createdAt: new DateTime(2026, 11, 30, 9, 0, 0),
            lastRetryAt: new DateTime(2026, 11, 30, 9, 5, 0),
            processedAt: new DateTime(2026, 11, 30, 9, 5, 0));

        _queueRepo.Setup(x => x.LoadEntity(It.IsAny<ILabEmrLabelOutboundQueueKey>()))
            .Returns(MayBe.From(queue));
        _gateway.Setup(x => x.SyncHasilLab(queue.PayloadJson, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LabEmrLabelGatewayResult(true, null));

        var result = await CreateSut().ProcessOne(queue.QueueId);

        result.Success.Should().BeTrue();
        queue.Status.Should().Be(LabEmrLabelQueueStatusEnum.Succeeded);
        queue.RetryCount.Should().Be(2);
        queue.LastError.Should().BeEmpty();
    }

    [Fact]
    public async Task ProcessOne_AlreadySucceeded_SkipsGatewayCall()
    {
        var queue = LabEmrLabelOutboundQueueModel.Rehydrate(
            queueId: "LEQ-DONE-1",
            orderId: "LAB00000003",
            resultDocumentId: "LRD00000003",
            versionNo: 1,
            billingTindakanId: "TU003",
            discipline: "MICRO",
            payloadJson: "{\"reffId\":\"TU003\"}",
            status: LabEmrLabelQueueStatusEnum.Succeeded,
            retryCount: 0,
            lastError: string.Empty,
            createdAt: new DateTime(2026, 11, 30, 9, 0, 0),
            lastRetryAt: new DateTime(3000, 1, 1),
            processedAt: new DateTime(2026, 11, 30, 9, 1, 0));

        _queueRepo.Setup(x => x.LoadEntity(It.IsAny<ILabEmrLabelOutboundQueueKey>()))
            .Returns(MayBe.From(queue));

        var result = await CreateSut().ProcessOne(queue.QueueId);

        result.Success.Should().BeTrue();
        _gateway.Verify(x => x.SyncHasilLab(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _queueRepo.Verify(x => x.SaveChanges(It.IsAny<LabEmrLabelOutboundQueueModel>()), Times.Never);
    }

    [Fact]
    public async Task ProcessOne_QueueNotFound_ThrowsException()
    {
        _queueRepo.Setup(x => x.LoadEntity(It.IsAny<ILabEmrLabelOutboundQueueKey>()))
            .Returns(MayBe<LabEmrLabelOutboundQueueModel>.None);

        var act = () => CreateSut().ProcessOne("LEQ-MISSING");

        await act.Should().ThrowAsync<Exception>()
            .WithMessage("*LEQ-MISSING*not found*");
    }

    private static LabEmrLabelOutboundQueueModel CreatePendingQueueWithId(
        string queueId,
        string orderId,
        string payloadJson)
        => LabEmrLabelOutboundQueueModel.Rehydrate(
            queueId: queueId,
            orderId: orderId,
            resultDocumentId: "LRD00000001",
            versionNo: 1,
            billingTindakanId: "TU001",
            discipline: "PK",
            payloadJson: payloadJson,
            status: LabEmrLabelQueueStatusEnum.Pending,
            retryCount: 0,
            lastError: string.Empty,
            createdAt: new DateTime(2026, 11, 30, 10, 0, 0),
            lastRetryAt: new DateTime(3000, 1, 1),
            processedAt: new DateTime(3000, 1, 1));

    [Fact]
    public async Task ProcessBatch_MixedOutcomes_ReturnsAccurateSummary()
    {
        var q1 = CreatePendingQueueWithId("LEQ-BATCH-1", orderId: "LAB01", payloadJson: "{\"id\":1}");
        var q2 = CreatePendingQueueWithId("LEQ-BATCH-2", orderId: "LAB02", payloadJson: "{\"id\":2}");
        var q3 = CreatePendingQueueWithId("LEQ-BATCH-3", orderId: "LAB03", payloadJson: "{\"id\":3}");

        var map = new Dictionary<string, LabEmrLabelOutboundQueueModel>
        {
            [q1.QueueId] = q1,
            [q2.QueueId] = q2,
            [q3.QueueId] = q3
        };

        _queueRepo.Setup(x => x.ListProcessable(20, 5))
            .Returns([q1, q2, q3]);
        _queueRepo.Setup(x => x.LoadEntity(It.IsAny<ILabEmrLabelOutboundQueueKey>()))
            .Returns((ILabEmrLabelOutboundQueueKey k) =>
                map.TryGetValue(k.QueueId, out var q)
                    ? MayBe.From(q)
                    : MayBe<LabEmrLabelOutboundQueueModel>.None);

        _gateway.Setup(x => x.SyncHasilLab(q1.PayloadJson, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LabEmrLabelGatewayResult(true, null));
        _gateway.Setup(x => x.SyncHasilLab(q2.PayloadJson, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LabEmrLabelGatewayResult(false, "timeout"));
        _gateway.Setup(x => x.SyncHasilLab(q3.PayloadJson, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LabEmrLabelGatewayResult(true, null));

        var batchResult = await CreateSut().ProcessBatch(20, 5);

        batchResult.ProcessedCount.Should().Be(3);
        batchResult.SucceededCount.Should().Be(2);
        batchResult.FailedCount.Should().Be(1);
        q1.Status.Should().Be(LabEmrLabelQueueStatusEnum.Succeeded);
        q2.Status.Should().Be(LabEmrLabelQueueStatusEnum.Failed);
        q2.RetryCount.Should().Be(1);
        q3.Status.Should().Be(LabEmrLabelQueueStatusEnum.Succeeded);
    }

    [Fact]
    public async Task ProcessBatch_CustomBatchSizeAndMaxRetryCount_PassesToRepo()
    {
        _queueRepo.Setup(x => x.ListProcessable(10, 7))
            .Returns([]);

        var batchResult = await CreateSut().ProcessBatch(batchSize: 10, maxRetryCount: 7);

        batchResult.ProcessedCount.Should().Be(0);
        batchResult.SucceededCount.Should().Be(0);
        batchResult.FailedCount.Should().Be(0);
        _queueRepo.Verify(x => x.ListProcessable(10, 7), Times.Once);
    }
}
