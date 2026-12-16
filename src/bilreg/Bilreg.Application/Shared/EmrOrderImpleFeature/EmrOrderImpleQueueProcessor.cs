using Bilreg.Domain.Shared.EmrOrderImpleFeature;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.TransactionHelper;

namespace Bilreg.Application.Shared.EmrOrderImpleFeature;

public class EmrOrderImpleQueueProcessor
{
    public const int DefaultBatchSize = 20;
    public const int DefaultMaxRetryCount = EmrOrderImpleOutboundQueueModel.DefaultMaxRetryCount;

    private readonly IEmrOrderImpleOutboundQueueRepo _queueRepo;
    private readonly IEmrOrderTdkGateway _gateway;
    private readonly ILogger<EmrOrderImpleQueueProcessor> _logger;

    public EmrOrderImpleQueueProcessor(
        IEmrOrderImpleOutboundQueueRepo queueRepo,
        IEmrOrderTdkGateway gateway,
        ILogger<EmrOrderImpleQueueProcessor>? logger = null)
    {
        _queueRepo = queueRepo ?? throw new ArgumentNullException(nameof(queueRepo));
        _gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
        _logger = logger ?? NullLogger<EmrOrderImpleQueueProcessor>.Instance;
    }

    public async Task<EmrOrderImpleProcessItemResult> ProcessOne(
        string queueId,
        CancellationToken cancellationToken = default)
    {
        var queue = _queueRepo.LoadEntity(EmrOrderImpleOutboundQueueModel.Key(queueId))
            .GetValueOrThrow($"Queue '{queueId}' not found");

        queue.MarkProcessing();
        using (var trans = TransHelper.NewScope())
        {
            _queueRepo.SaveChanges(queue);
            trans.Complete();
        }

        EmrOrderTdkDeleteResult deleteResult;
        try
        {
            deleteResult = await _gateway.DeleteImplementationAsync(
                queue.ImpleId,
                queue.ChartOrderItemId,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            deleteResult = new EmrOrderTdkDeleteResult(false, $"EMR order imple delete failed: {ex.Message}");
        }

        var technicalNow = DateTime.Now;
        if (deleteResult.Success)
        {
            using (var trans = TransHelper.NewScope())
            {
                _queueRepo.DeleteEntity(queue);
                trans.Complete();
            }

            _logger.LogInformation(
                "EmrOrderImpleQueueProcessor deleted EMR implementation for queue {QueueId} (RegId: {RegId}, ChartOrderItemId: {ChartOrderItemId}, ImpleId: {ImpleId})",
                queue.QueueId,
                queue.RegId,
                queue.ChartOrderItemId,
                queue.ImpleId);

            return new EmrOrderImpleProcessItemResult(queue.QueueId, true, null);
        }

        var errorMessage = deleteResult.ErrorMessage ?? "EMR order imple delete failed";
        return MarkFailedAndSave(queue, errorMessage, technicalNow);
    }

    public async Task<EmrOrderImpleProcessBatchResult> ProcessBatch(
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

            try
            {
                var itemResult = await ProcessOne(item.QueueId, cancellationToken);
                if (itemResult.Success)
                    succeeded++;
                else
                    failed++;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                failed++;
                _logger.LogWarning(
                    ex,
                    "EmrOrderImpleQueueProcessor failed processing queue {QueueId}",
                    item.QueueId);
            }
        }

        return new EmrOrderImpleProcessBatchResult(items.Count, succeeded, failed);
    }

    private EmrOrderImpleProcessItemResult MarkFailedAndSave(
        EmrOrderImpleOutboundQueueModel queue,
        string errorMessage,
        DateTime technicalNow)
    {
        queue.MarkFailed(errorMessage, technicalNow);
        using (var trans = TransHelper.NewScope())
        {
            _queueRepo.SaveChanges(queue);
            trans.Complete();
        }

        _logger.LogWarning(
            "EmrOrderImpleQueueProcessor failed queue {QueueId} (RetryCount: {RetryCount}/{MaxRetryCount}, ImpleId: {ImpleId}): {Error}",
            queue.QueueId,
            queue.RetryCount,
            queue.MaxRetryCount,
            queue.ImpleId,
            queue.LastError);

        return new EmrOrderImpleProcessItemResult(queue.QueueId, false, queue.LastError);
    }
}

public record EmrOrderImpleProcessItemResult(
    string QueueId,
    bool Success,
    string? ErrorMessage);

public record EmrOrderImpleProcessBatchResult(
    int ProcessedCount,
    int SucceededCount,
    int FailedCount);
