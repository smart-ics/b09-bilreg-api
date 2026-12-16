using Ardalis.GuardClauses;
using Nuna.Lib.AutoNumberHelper;

namespace Bilreg.Domain.Shared.EmrOrderImpleFeature;

public enum EmrOrderImpleQueueStatusEnum
{
    Pending = 0,
    Processing = 1,
    Failed = 3
}

public class EmrOrderImpleOutboundQueueModel : IEmrOrderImpleOutboundQueueKey
{
    private const string IdPrefix = "EOQ";
    private const int MaxErrorLength = 500;
    public const int DefaultMaxRetryCount = 10;
    private static readonly DateTime EmptyDate = new(3000, 1, 1);

    private EmrOrderImpleOutboundQueueModel(
        string queueId,
        string regId,
        string chartOrderItemId,
        string impleId,
        EmrOrderImpleQueueStatusEnum status,
        int retryCount,
        int maxRetryCount,
        string lastError,
        DateTime createdAt,
        DateTime processedAt)
    {
        QueueId = queueId;
        RegId = regId;
        ChartOrderItemId = chartOrderItemId;
        ImpleId = impleId;
        Status = status;
        RetryCount = retryCount;
        MaxRetryCount = maxRetryCount;
        LastError = lastError;
        CreatedAt = createdAt;
        ProcessedAt = processedAt;
    }

    public static IEmrOrderImpleOutboundQueueKey Key(string queueId) => new QueueKey(queueId);

    public static EmrOrderImpleOutboundQueueModel Create(
        string regId,
        string chartOrderItemId,
        string impleId,
        int maxRetryCount = DefaultMaxRetryCount,
        DateTime createdAt = default)
    {
        Guard.Against.NullOrWhiteSpace(regId, nameof(regId));
        Guard.Against.NullOrWhiteSpace(chartOrderItemId, nameof(chartOrderItemId));
        Guard.Against.NullOrWhiteSpace(impleId, nameof(impleId));

        var queueId = NunaId.New(IdPrefix);
        var effectiveMaxRetry = maxRetryCount > 0 ? maxRetryCount : DefaultMaxRetryCount;
        var effectiveCreatedAt = createdAt == default ? DateTime.Now : createdAt;

        return new EmrOrderImpleOutboundQueueModel(
            queueId,
            regId.Trim(),
            chartOrderItemId.Trim(),
            impleId.Trim(),
            EmrOrderImpleQueueStatusEnum.Pending,
            retryCount: 0,
            maxRetryCount: effectiveMaxRetry,
            lastError: string.Empty,
            createdAt: effectiveCreatedAt,
            processedAt: EmptyDate);
    }

    public static EmrOrderImpleOutboundQueueModel Rehydrate(
        string queueId,
        string regId,
        string chartOrderItemId,
        string impleId,
        EmrOrderImpleQueueStatusEnum status,
        int retryCount,
        int maxRetryCount,
        string lastError,
        DateTime createdAt,
        DateTime processedAt)
        => new(
            queueId,
            regId,
            chartOrderItemId,
            impleId,
            status,
            retryCount,
            maxRetryCount,
            lastError,
            createdAt,
            processedAt);

    public void MarkProcessing()
    {
        Status = EmrOrderImpleQueueStatusEnum.Processing;
    }

    public void MarkFailed(string errorMessage, DateTime processedAt = default)
    {
        RetryCount++;
        Status = EmrOrderImpleQueueStatusEnum.Failed;
        LastError = TruncateError(errorMessage);
        ProcessedAt = processedAt == default ? DateTime.Now : processedAt;
    }

    public string QueueId { get; }
    public string RegId { get; }
    public string ChartOrderItemId { get; }
    public string ImpleId { get; }
    public EmrOrderImpleQueueStatusEnum Status { get; private set; }
    public int RetryCount { get; private set; }
    public int MaxRetryCount { get; }
    public string LastError { get; private set; }
    public DateTime CreatedAt { get; }
    public DateTime ProcessedAt { get; private set; }

    private static string TruncateError(string? errorMessage)
    {
        if (string.IsNullOrWhiteSpace(errorMessage))
            return string.Empty;

        var trimmed = errorMessage.Trim();
        return trimmed.Length <= MaxErrorLength
            ? trimmed
            : trimmed[..MaxErrorLength];
    }

    private sealed record QueueKey(string QueueId) : IEmrOrderImpleOutboundQueueKey;
}
