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
/// and recording <c>Succeeded</c> or <c>Failed</c> outcomes.
/// </summary>
public class LabEmrLabelQueueProcessor
{
    public const int DefaultBatchSize = 20;
    public const int DefaultMaxRetryCount = 5;

    private readonly ILabEmrLabelOutboundQueueRepo _queueRepo;
    private readonly ILabEmrLabelGateway _gateway;
    private readonly ILogger<LabEmrLabelQueueProcessor> _logger;

    public LabEmrLabelQueueProcessor(
        ILabEmrLabelOutboundQueueRepo queueRepo,
        ILabEmrLabelGateway gateway,
        ILogger<LabEmrLabelQueueProcessor>? logger = null)
    {
        _queueRepo = queueRepo ?? throw new ArgumentNullException(nameof(queueRepo));
        _gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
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

        queue.MarkProcessing();
        using (var trans = TransHelper.NewScope())
        {
            _queueRepo.SaveChanges(queue);
            trans.Complete();
        }

        LabEmrLabelGatewayResult sendResult;
        try
        {
            sendResult = await _gateway.SyncHasilLab(queue.PayloadJson, cancellationToken);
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
        var succeeded = 0;
        var failed = 0;

        foreach (var item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await ProcessOne(item.QueueId, cancellationToken);
            if (result.Success)
                succeeded++;
            else
                failed++;
        }

        return new LabEmrLabelProcessBatchResult(items.Count, succeeded, failed);
    }
}

public record LabEmrLabelProcessItemResult(string QueueId, bool Success, string? ErrorMessage);

public record LabEmrLabelProcessBatchResult(int ProcessedCount, int SucceededCount, int FailedCount);
