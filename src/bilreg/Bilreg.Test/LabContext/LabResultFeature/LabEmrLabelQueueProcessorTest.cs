using System.Text.Json;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Test.LabContext.LabOrderFeature;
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

    [Fact]
    public async Task ProcessOne_UnverifiedQueueWhenDocAlreadyVerified_SkipsGatewayAndMarksSucceeded()
    {
        var resultDocRepo = new Mock<ILabResultDocumentRepo>();
        var labOrderRepo = new Mock<ILabOrderRepo>();
        var payloadBuilder = new LabEmrLabelPayloadBuilder();

        var sut = new LabEmrLabelQueueProcessor(
            _queueRepo.Object,
            _gateway.Object,
            resultDocRepo.Object,
            labOrderRepo.Object,
            payloadBuilder,
            _logger.Object);

        var order = LabOrderTestSupport.CreateEmrOrder("LAB-STALE-1");
        order.MarkCharged("TU-STALE-1", "U1");

        var doc = LabResultDocumentModel.CreateInitial(order.OrderId, new AuditInfoType("U1", DateTime.Now));
        doc.RecordResult(LabResultSourceEnum.Manual, [LabResultTestSupport.Capture(numeric: 13.2m)], "U1");
        doc.MarkRecorded("U1");
        doc.Verify("DR-SPPK", DateTime.Now, "OK");

        var queue = LabEmrLabelOutboundQueueModel.Create(
            order.OrderId,
            doc.ResultDocumentId,
            versionNo: 1,
            billingTindakanId: "TU-STALE-1",
            discipline: "PK",
            payloadJson: "{\"orderId\":\"LAB-STALE-1\",\"isVerified\":false}");

        _queueRepo.Setup(x => x.LoadEntity(It.IsAny<ILabEmrLabelOutboundQueueKey>()))
            .Returns(MayBe.From(queue));
        resultDocRepo.Setup(x => x.LoadByOrderId(order.OrderId))
            .Returns(MayBe.From(doc));

        var result = await sut.ProcessOne(queue.QueueId);

        result.Success.Should().BeTrue();
        queue.Status.Should().Be(LabEmrLabelQueueStatusEnum.Succeeded);
        _gateway.Verify(x => x.SyncHasilLab(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _queueRepo.Verify(x => x.SaveChanges(queue), Times.Once);
    }

    [Fact]
    public async Task ProcessOne_OlderVersionQueueWhenNewerVersionExists_SkipsGatewayAndMarksSucceeded()
    {
        var resultDocRepo = new Mock<ILabResultDocumentRepo>();
        var labOrderRepo = new Mock<ILabOrderRepo>();
        var payloadBuilder = new LabEmrLabelPayloadBuilder();

        var sut = new LabEmrLabelQueueProcessor(
            _queueRepo.Object,
            _gateway.Object,
            resultDocRepo.Object,
            labOrderRepo.Object,
            payloadBuilder,
            _logger.Object);

        var docV2 = LabResultDocumentModel.Load(
            "LRD-V2",
            "LAB-STALE-2",
            versionNo: 2,
            isCurrentVersion: true,
            LabResultSourceEnum.Manual,
            LabResultStatusEnum.Recorded,
            DateTime.Now,
            "U1",
            new DateTime(3000, 1, 1),
            "",
            "Revisi",
            DateTime.Now,
            "U1",
            "LRD-V1",
            AuditTrailType.Create("U1", DateTime.Now),
            [new LabResultItemModel(1, "MLC0001", "LTD0001", "Hemoglobin", "HB", "Hemoglobin", 1, LabResultTypeEnum.Numeric, 14.0m, "", "", "", "g/dL", "12-16", true, LabResultFlagEnum.Normal)]);

        var queueV1 = LabEmrLabelOutboundQueueModel.Create(
            "LAB-STALE-2",
            "LRD-V1",
            versionNo: 1,
            billingTindakanId: "TU-STALE-2",
            discipline: "PK",
            payloadJson: "{\"orderId\":\"LAB-STALE-2\",\"isVerified\":true}");

        _queueRepo.Setup(x => x.LoadEntity(It.IsAny<ILabEmrLabelOutboundQueueKey>()))
            .Returns(MayBe.From(queueV1));
        resultDocRepo.Setup(x => x.LoadByOrderId("LAB-STALE-2"))
            .Returns(MayBe.From(docV2));

        var result = await sut.ProcessOne(queueV1.QueueId);

        result.Success.Should().BeTrue();
        queueV1.Status.Should().Be(LabEmrLabelQueueStatusEnum.Succeeded);
        _gateway.Verify(x => x.SyncHasilLab(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ProcessOne_RecordedQueueRebuildsLatestDocumentPayload_DispatchesFreshPayload()
    {
        var resultDocRepo = new Mock<ILabResultDocumentRepo>();
        var labOrderRepo = new Mock<ILabOrderRepo>();
        var payloadBuilder = new LabEmrLabelPayloadBuilder();

        var sut = new LabEmrLabelQueueProcessor(
            _queueRepo.Object,
            _gateway.Object,
            resultDocRepo.Object,
            labOrderRepo.Object,
            payloadBuilder,
            _logger.Object);

        var order = LabOrderTestSupport.CreateEmrOrder("LAB-FRESH-1");
        order.MarkCharged("TU-FRESH-1", "U1");

        var latestDoc = LabResultDocumentModel.CreateInitial(order.OrderId, new AuditInfoType("U1", DateTime.Now));
        latestDoc.RecordResult(LabResultSourceEnum.Manual, [LabResultTestSupport.Capture(numeric: 15.1m)], "U1");
        latestDoc.MarkRecorded("U1");

        var staleQueue = LabEmrLabelOutboundQueueModel.Create(
            order.OrderId,
            latestDoc.ResultDocumentId,
            versionNo: 1,
            billingTindakanId: "TU-FRESH-1",
            discipline: "PK",
            payloadJson: "{\"orderId\":\"LAB-FRESH-1\",\"isVerified\":false,\"pkItems\":[{\"resultValue\":\"Hasil Menyusul\",\"isPending\":true}]}");

        _queueRepo.Setup(x => x.LoadEntity(It.IsAny<ILabEmrLabelOutboundQueueKey>()))
            .Returns(MayBe.From(staleQueue));
        resultDocRepo.Setup(x => x.LoadByOrderId(order.OrderId))
            .Returns(MayBe.From(latestDoc));
        labOrderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>()))
            .Returns(MayBe.From(order));

        string? sentJson = null;
        _gateway.Setup(x => x.SyncHasilLab(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<string, CancellationToken>((json, _) => sentJson = json)
            .ReturnsAsync(new LabEmrLabelGatewayResult(true, null));

        var result = await sut.ProcessOne(staleQueue.QueueId);

        result.Success.Should().BeTrue();
        sentJson.Should().NotBeNull();
        var sentPayload = JsonSerializer.Deserialize<LabEmrLabelSyncPayload>(
            sentJson!,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        sentPayload!.IsVerified.Should().BeFalse();
        sentPayload.PkItems.Should().ContainSingle();
        sentPayload.PkItems[0].IsPending.Should().BeFalse();
        sentPayload.PkItems[0].ResultValue.Should().Be("15.1");
    }

    [Fact]
    public async Task ProcessBatch_MultipleItemsForSameOrder_SupersedesOlderAndDispatchesOnlyLatest()
    {
        var qOlder = LabEmrLabelOutboundQueueModel.Rehydrate(
            queueId: "LEQ-ORD-1",
            orderId: "LAB-SAME-1",
            resultDocumentId: "LRD-1",
            versionNo: 1,
            billingTindakanId: "TU-1",
            discipline: "PK",
            payloadJson: "{\"isVerified\":false}",
            status: LabEmrLabelQueueStatusEnum.Pending,
            retryCount: 0,
            lastError: string.Empty,
            createdAt: new DateTime(2026, 12, 1, 10, 0, 0),
            lastRetryAt: new DateTime(3000, 1, 1),
            processedAt: new DateTime(3000, 1, 1));

        var qNewer = LabEmrLabelOutboundQueueModel.Rehydrate(
            queueId: "LEQ-ORD-2",
            orderId: "LAB-SAME-1",
            resultDocumentId: "LRD-1",
            versionNo: 1,
            billingTindakanId: "TU-1",
            discipline: "PK",
            payloadJson: "{\"isVerified\":true}",
            status: LabEmrLabelQueueStatusEnum.Pending,
            retryCount: 0,
            lastError: string.Empty,
            createdAt: new DateTime(2026, 12, 1, 10, 5, 0),
            lastRetryAt: new DateTime(3000, 1, 1),
            processedAt: new DateTime(3000, 1, 1));

        var map = new Dictionary<string, LabEmrLabelOutboundQueueModel>
        {
            [qOlder.QueueId] = qOlder,
            [qNewer.QueueId] = qNewer
        };

        _queueRepo.Setup(x => x.ListProcessable(20, 5)).Returns([qOlder, qNewer]);
        _queueRepo.Setup(x => x.LoadEntity(It.IsAny<ILabEmrLabelOutboundQueueKey>()))
            .Returns((ILabEmrLabelOutboundQueueKey k) =>
                map.TryGetValue(k.QueueId, out var q)
                    ? MayBe.From(q)
                    : MayBe<LabEmrLabelOutboundQueueModel>.None);

        _gateway.Setup(x => x.SyncHasilLab(qNewer.PayloadJson, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LabEmrLabelGatewayResult(true, null));

        var batchResult = await CreateSut().ProcessBatch(20, 5);

        batchResult.ProcessedCount.Should().Be(2);
        batchResult.SucceededCount.Should().Be(2);
        batchResult.FailedCount.Should().Be(0);
        qOlder.Status.Should().Be(LabEmrLabelQueueStatusEnum.Succeeded);
        qNewer.Status.Should().Be(LabEmrLabelQueueStatusEnum.Succeeded);
        _gateway.Verify(x => x.SyncHasilLab(qOlder.PayloadJson, It.IsAny<CancellationToken>()), Times.Never);
        _gateway.Verify(x => x.SyncHasilLab(qNewer.PayloadJson, It.IsAny<CancellationToken>()), Times.Once);
    }
}
