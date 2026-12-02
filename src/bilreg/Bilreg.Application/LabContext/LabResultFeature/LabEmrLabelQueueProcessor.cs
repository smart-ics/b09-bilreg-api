using System.Text.Json;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.LabContext.LabResultFeature;

/// <summary>
/// Processes pending and failed-retryable items in <c>BILRG_LabEmrLabelOutboundQueue</c>
/// by marking them <c>Processing</c>, invoking <see cref="ILabEmrLabelGateway"/>,
/// and recording <c>Succeeded</c> or <c>Failed</c> outcomes, while preventing stale
/// unverified payloads from overwriting newer or verified document states.
/// </summary>
public class LabEmrLabelQueueProcessor
{
    public const int DefaultBatchSize = 20;
    public const int DefaultMaxRetryCount = 5;

    private readonly ILabEmrLabelOutboundQueueRepo _queueRepo;
    private readonly ILabEmrLabelGateway _gateway;
    private readonly ILabResultDocumentRepo? _resultDocRepo;
    private readonly ILabOrderRepo? _labOrderRepo;
    private readonly ILabEmrLabelPayloadBuilder? _payloadBuilder;
    private readonly ILogger<LabEmrLabelQueueProcessor> _logger;

    public LabEmrLabelQueueProcessor(
        ILabEmrLabelOutboundQueueRepo queueRepo,
        ILabEmrLabelGateway gateway,
        ILogger<LabEmrLabelQueueProcessor>? logger = null)
        : this(queueRepo, gateway, null!, null!, null!, logger)
    {
    }

    public LabEmrLabelQueueProcessor(
        ILabEmrLabelOutboundQueueRepo queueRepo,
        ILabEmrLabelGateway gateway,
        ILabResultDocumentRepo resultDocRepo,
        ILabOrderRepo labOrderRepo,
        ILabEmrLabelPayloadBuilder payloadBuilder,
        ILogger<LabEmrLabelQueueProcessor>? logger = null)
    {
        _queueRepo = queueRepo ?? throw new ArgumentNullException(nameof(queueRepo));
        _gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
        _resultDocRepo = resultDocRepo;
        _labOrderRepo = labOrderRepo;
        _payloadBuilder = payloadBuilder;
        _logger = logger ?? NullLogger<LabEmrLabelQueueProcessor>.Instance;
    }

    public async Task<LabEmrLabelProcessItemResult> ProcessOne(
        string queueId,
        CancellationToken cancellationToken = default)
    {
        var queue = _queueRepo.LoadEntity(LabEmrLabelOutboundQueueModel.Key(queueId))
            .GetValueOrThrow($"Queue '{queueId}' not found");

        if (queue.Status == LabEmrLabelQueueStatusEnum.Succeeded)
            return new LabEmrLabelProcessItemResult(queue.QueueId, true, null);

        if (TryResolveDispatchPayload(queue, out var payloadToSend, out var staleReason))
        {
            queue.MarkProcessing();
            queue.MarkSucceeded(DateTime.Now);
            using (var trans = TransHelper.NewScope())
            {
                _queueRepo.SaveChanges(queue);
                trans.Complete();
            }

            _logger.LogInformation(
                "LabEmrLabelQueueProcessor skipped stale queue {QueueId} (OrderId: {OrderId}, VersionNo: {VersionNo}): {Reason}",
                queue.QueueId,
                queue.OrderId,
                queue.VersionNo,
                staleReason);

            return new LabEmrLabelProcessItemResult(queue.QueueId, true, null);
        }

        queue.MarkProcessing();
        using (var trans = TransHelper.NewScope())
        {
            _queueRepo.SaveChanges(queue);
            trans.Complete();
        }

        LabEmrLabelGatewayResult sendResult;
        try
        {
            sendResult = await _gateway.SyncHasilLab(payloadToSend, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            sendResult = new LabEmrLabelGatewayResult(false, $"EMR syncHasilLab gagal: {ex.Message}");
        }

        var technicalNow = DateTime.Now;
        if (sendResult.Success)
        {
            queue.MarkSucceeded(technicalNow);
        }
        else
        {
            var errorMessage = sendResult.ErrorMessage ?? "EMR label send failed";
            queue.MarkFailed(errorMessage, technicalNow);
            _logger.LogWarning(
                "LabEmrLabelQueueProcessor failed sending queue {QueueId} (OrderId: {OrderId}, BillingTindakanId: {BillingTindakanId}, Discipline: {Discipline}, RetryCount: {RetryCount}): {ErrorMessage}",
                queue.QueueId,
                queue.OrderId,
                queue.BillingTindakanId,
                queue.Discipline,
                queue.RetryCount,
                errorMessage);
        }

        using (var trans = TransHelper.NewScope())
        {
            _queueRepo.SaveChanges(queue);
            trans.Complete();
        }

        return new LabEmrLabelProcessItemResult(
            queue.QueueId,
            sendResult.Success,
            sendResult.ErrorMessage);
    }

    public async Task<LabEmrLabelProcessBatchResult> ProcessBatch(
        int batchSize,
        int maxRetryCount = DefaultMaxRetryCount,
        CancellationToken cancellationToken = default)
    {
        var effectiveBatchSize = batchSize > 0 ? batchSize : DefaultBatchSize;
        var effectiveMaxRetryCount = maxRetryCount > 0 ? maxRetryCount : DefaultMaxRetryCount;

        var items = _queueRepo.ListProcessable(effectiveBatchSize, effectiveMaxRetryCount).ToList();
        var latestQueueIdByOrder = items
            .GroupBy(x => x.OrderId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(x => x.VersionNo).ThenBy(x => x.CreatedAt).Last().QueueId,
                StringComparer.OrdinalIgnoreCase);

        var succeeded = 0;
        var failed = 0;

        foreach (var item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (latestQueueIdByOrder.TryGetValue(item.OrderId, out var latestQueueId)
                && !string.Equals(item.QueueId, latestQueueId, StringComparison.Ordinal))
            {
                MarkSuperseded(item);
                succeeded++;
                continue;
            }

            var result = await ProcessOne(item.QueueId, cancellationToken);
            if (result.Success)
                succeeded++;
            else
                failed++;
        }

        return new LabEmrLabelProcessBatchResult(items.Count, succeeded, failed);
    }

    private void MarkSuperseded(LabEmrLabelOutboundQueueModel item)
    {
        var queue = _queueRepo.LoadEntity(LabEmrLabelOutboundQueueModel.Key(item.QueueId))
            .Match(onSome: q => q, onNone: () => item);

        if (queue.Status == LabEmrLabelQueueStatusEnum.Succeeded)
            return;

        queue.MarkProcessing();
        queue.MarkSucceeded(DateTime.Now);
        using var trans = TransHelper.NewScope();
        _queueRepo.SaveChanges(queue);
        trans.Complete();

        _logger.LogInformation(
            "LabEmrLabelQueueProcessor superseded older queue {QueueId} (OrderId: {OrderId}, VersionNo: {VersionNo}) by newer queue item in batch.",
            queue.QueueId,
            queue.OrderId,
            queue.VersionNo);
    }

    private bool TryResolveDispatchPayload(
        LabEmrLabelOutboundQueueModel queue,
        out string payloadToSend,
        out string staleReason)
    {
        payloadToSend = queue.PayloadJson;
        staleReason = string.Empty;

        if (_resultDocRepo is null || _labOrderRepo is null || _payloadBuilder is null)
            return false;

        var currentDocOpt = _resultDocRepo.LoadByOrderId(queue.OrderId);
        var currentDoc = currentDocOpt.Match(onSome: d => d, onNone: () => null!);
        if (currentDoc is null)
            return false;

        if (currentDoc.VersionNo > queue.VersionNo)
        {
            staleReason = $"Active document version ({currentDoc.VersionNo}) is newer than queued version ({queue.VersionNo}).";
            return true;
        }

        var queuedIsVerified = IsPayloadVerified(queue.PayloadJson);
        var currentIsVerified = currentDoc.ResultStatus is LabResultStatusEnum.Verified or LabResultStatusEnum.Released;
        if (!queuedIsVerified && currentIsVerified)
        {
            staleReason = $"Active document is already {currentDoc.ResultStatus} while queued payload is unverified.";
            return true;
        }

        var orderOpt = _labOrderRepo.LoadEntity(new OrderIdKey(queue.OrderId));
        var order = orderOpt.Match(onSome: o => o, onNone: () => null!);
        if (order is not null)
        {
            var rebuilt = _payloadBuilder.Build(order, currentDoc);
            payloadToSend = _payloadBuilder.Serialize(rebuilt);
        }

        return false;
    }

    private static bool IsPayloadVerified(string payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
            return true;

        try
        {
            using var doc = JsonDocument.Parse(payloadJson);
            if (doc.RootElement.TryGetProperty("isVerified", out var prop)
                || doc.RootElement.TryGetProperty("IsVerified", out prop))
            {
                return prop.ValueKind == JsonValueKind.True;
            }
        }
        catch (JsonException)
        {
        }

        return true;
    }

    private sealed record OrderIdKey(string OrderId) : ILabOrderKey;
}

public record LabEmrLabelProcessItemResult(string QueueId, bool Success, string? ErrorMessage);

public record LabEmrLabelProcessBatchResult(int ProcessedCount, int SucceededCount, int FailedCount);
