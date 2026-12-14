namespace Bilreg.Application.RadContext.RadOwareFeature;

public record RadOwareProcessItemResult(
    string QueueId,
    bool Success,
    string? AccessionNo = null,
    string? ErrorMessage = null);

public record RadOwareProcessBatchResult(
    int ProcessedCount,
    int SucceededCount,
    int FailedCount);

public interface IRadOwareQueueProcessor
{
    RadOwareProcessItemResult ProcessOne(string queueId, string actorUserId);
    RadOwareProcessBatchResult ProcessBatch(int batchSize, string actorUserId, int maxRetryCount = 3);
}
