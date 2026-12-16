using Bilreg.Domain.Shared.EmrLabelFeature;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.TransactionHelper;

namespace Bilreg.Application.Shared.EmrLabelFeature;

public class EmrLabelQueueProcessor
{
    public const int DefaultBatchSize = 20;
    public const int DefaultMaxRetryCount = 5;

    private readonly IEmrLabelOutboundQueueRepo _queueRepo;
    private readonly IEmrLabelOutboundGateway _gateway;
    private readonly IReadOnlyList<IEmrLabelDeliveredHandler> _deliveredHandlers;
    private readonly ILogger<EmrLabelQueueProcessor> _logger;

    public EmrLabelQueueProcessor(
        IEmrLabelOutboundQueueRepo queueRepo,
        IEmrLabelOutboundGateway gateway,
        IEnumerable<IEmrLabelDeliveredHandler>? deliveredHandlers = null,
        ILogger<EmrLabelQueueProcessor>? logger = null)
    {
        _queueRepo = queueRepo ?? throw new ArgumentNullException(nameof(queueRepo));
        _gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
        _deliveredHandlers = deliveredHandlers?.ToList() ?? [];
        _logger = logger ?? NullLogger<EmrLabelQueueProcessor>.Instance;
    }

    public async Task<EmrLabelProcessItemResult> ProcessOne(
        string queueId,
        CancellationToken cancellationToken = default)
    {
        var queue = _queueRepo.LoadEntity(EmrLabelOutboundQueueModel.Key(queueId))
            .GetValueOrThrow($"Queue '{queueId}' not found");

        queue.MarkProcessing();
        using (var trans = TransHelper.NewScope())
        {
            _queueRepo.SaveChanges(queue);
            trans.Complete();
        }

        EmrLabelGatewayResult sendResult;
        try
        {
            sendResult = queue.IsDeleteOperation
                ? await _gateway.Delete(queue.ResolveEffectiveEndpoint(), cancellationToken)
                : await _gateway.Send(queue.TargetEndpoint, queue.PayloadJson, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            sendResult = new EmrLabelGatewayResult(false, $"EMR label send failed: {ex.Message}");
        }

        var technicalNow = DateTime.Now;
        if (sendResult.Success)
        {
            if (queue.IsDeleteOperation)
            {
                using (var trans = TransHelper.NewScope())
                {
                    _queueRepo.DeleteEntity(queue);
                    trans.Complete();
                }

                _logger.LogInformation(
                    "EmrLabelQueueProcessor deleted EMR label for queue {QueueId} (SourceContext: {SourceContext}, RegId: {RegId}, ReffId: {ReffId}, LabelTypeId: {LabelTypeId}, TargetEndpoint: {TargetEndpoint})",
                    queue.QueueId,
                    queue.SourceContext,
                    queue.RegId,
                    queue.ReffId,
                    queue.LabelTypeId,
                    queue.TargetEndpoint);

                return new EmrLabelProcessItemResult(queue.QueueId, true, null, null);
            }

            try
            {
                var deliveredEvent = new EmrLabelDeliveredEvent(
                    queue.QueueId,
                    queue.SourceContext,
                    queue.RegId,
                    queue.ReffId,
                    queue.LabelTypeId,
                    sendResult.EmrLabelId,
                    technicalNow);

                var matchingHandlers = _deliveredHandlers
                    .Where(h => string.Equals(h.SourceContext, queue.SourceContext, StringComparison.OrdinalIgnoreCase));

                using (var trans = TransHelper.NewScope())
                {
                    foreach (var handler in matchingHandlers)
                        await handler.HandleAsync(deliveredEvent, cancellationToken);

                    _queueRepo.DeleteEntity(queue);
                    trans.Complete();
                }

                _logger.LogInformation(
                    "EmrLabelQueueProcessor delivered queue {QueueId} (SourceContext: {SourceContext}, RegId: {RegId}, ReffId: {ReffId}, LabelTypeId: {LabelTypeId}, EmrLabelId: {EmrLabelId})",
                    queue.QueueId,
                    queue.SourceContext,
                    queue.RegId,
                    queue.ReffId,
                    queue.LabelTypeId,
                    sendResult.EmrLabelId);

                return new EmrLabelProcessItemResult(queue.QueueId, true, null, sendResult.EmrLabelId);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                var callbackError = $"EMR label delivered callback failed: {ex.Message}";
                return MarkFailedAndSave(queue, callbackError, technicalNow);
            }
        }

        var errorMessage = sendResult.ErrorMessage ?? "EMR label send failed";
        return MarkFailedAndSave(queue, errorMessage, technicalNow);
    }

    public async Task<EmrLabelProcessBatchResult> ProcessBatch(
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
                var result = await ProcessOne(item.QueueId, cancellationToken);
                if (result.Success)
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
                _logger.LogError(
                    ex,
                    "EmrLabelQueueProcessor unexpected error processing queue {QueueId} (SourceContext: {SourceContext}, ReffId: {ReffId})",
                    item.QueueId,
                    item.SourceContext,
                    item.ReffId);
            }
        }

        return new EmrLabelProcessBatchResult(items.Count, succeeded, failed);
    }

    private EmrLabelProcessItemResult MarkFailedAndSave(
        EmrLabelOutboundQueueModel queue,
        string errorMessage,
        DateTime failedAt)
    {
        queue.MarkFailed(errorMessage, failedAt);
        _logger.LogWarning(
            "EmrLabelQueueProcessor failed queue {QueueId} (SourceContext: {SourceContext}, RegId: {RegId}, ReffId: {ReffId}, LabelTypeId: {LabelTypeId}, RetryCount: {RetryCount}): {ErrorMessage}",
            queue.QueueId,
            queue.SourceContext,
            queue.RegId,
            queue.ReffId,
            queue.LabelTypeId,
            queue.RetryCount,
            errorMessage);

        using (var trans = TransHelper.NewScope())
        {
            _queueRepo.SaveChanges(queue);
            trans.Complete();
        }

        return new EmrLabelProcessItemResult(queue.QueueId, false, errorMessage);
    }
}

public record EmrLabelProcessItemResult(
    string QueueId,
    bool Success,
    string? ErrorMessage,
    string? EmrLabelId = null);

public record EmrLabelProcessBatchResult(
    int ProcessedCount,
    int SucceededCount,
    int FailedCount);
