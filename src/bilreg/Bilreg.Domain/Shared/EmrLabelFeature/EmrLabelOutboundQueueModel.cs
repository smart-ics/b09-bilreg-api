using Ardalis.GuardClauses;
using Nuna.Lib.AutoNumberHelper;

namespace Bilreg.Domain.Shared.EmrLabelFeature;

public enum EmrLabelQueueStatusEnum
{
    Pending = 0,
    Processing = 1,
    Failed = 3
}

public class EmrLabelOutboundQueueModel : IEmrLabelOutboundQueueKey
{
    private const string IdPrefix = "ELQ";
    private const int MaxErrorLength = 500;
    private static readonly DateTime EmptyDate = new(3000, 1, 1);

    public const string DefaultTargetEndpoint = "api/Label/genLabelFromBilreg";
    public const string DeleteEndpointPrefix = "DELETE ";

    private EmrLabelOutboundQueueModel(
        string queueId,
        string regId,
        string reffId,
        string labelTypeId,
        string sourceContext,
        string targetEndpoint,
        string payloadJson,
        EmrLabelQueueStatusEnum status,
        int retryCount,
        string lastError,
        DateTime createdAt,
        DateTime lastRetryAt,
        DateTime processedAt)
    {
        QueueId = queueId;
        RegId = regId;
        ReffId = reffId;
        LabelTypeId = labelTypeId;
        SourceContext = sourceContext;
        TargetEndpoint = targetEndpoint;
        PayloadJson = payloadJson;
        Status = status;
        RetryCount = retryCount;
        LastError = lastError;
        CreatedAt = createdAt;
        LastRetryAt = lastRetryAt;
        ProcessedAt = processedAt;
    }

    public static IEmrLabelOutboundQueueKey Key(string queueId) => new QueueKey(queueId);

    public static EmrLabelOutboundQueueModel Create(
        string regId,
        string reffId,
        string labelTypeId,
        string sourceContext,
        string payloadJson,
        string? targetEndpoint = null,
        DateTime createdAt = default)
    {
        Guard.Against.NullOrWhiteSpace(regId, nameof(regId));
        Guard.Against.NullOrWhiteSpace(reffId, nameof(reffId));
        Guard.Against.NullOrWhiteSpace(labelTypeId, nameof(labelTypeId));
        Guard.Against.NullOrWhiteSpace(sourceContext, nameof(sourceContext));
        Guard.Against.NullOrWhiteSpace(payloadJson, nameof(payloadJson));

        var queueId = NunaId.New(IdPrefix);
        var effectiveTargetEndpoint = string.IsNullOrWhiteSpace(targetEndpoint)
            ? DefaultTargetEndpoint
            : targetEndpoint;
        var effectiveCreatedAt = createdAt == default ? DateTime.Now : createdAt;

        return new EmrLabelOutboundQueueModel(
            queueId,
            regId,
            reffId,
            labelTypeId,
            sourceContext,
            effectiveTargetEndpoint,
            payloadJson,
            EmrLabelQueueStatusEnum.Pending,
            retryCount: 0,
            lastError: string.Empty,
            createdAt: effectiveCreatedAt,
            lastRetryAt: EmptyDate,
            processedAt: EmptyDate);
    }

    public static EmrLabelOutboundQueueModel Rehydrate(
        string queueId,
        string regId,
        string reffId,
        string labelTypeId,
        string sourceContext,
        string targetEndpoint,
        string payloadJson,
        EmrLabelQueueStatusEnum status,
        int retryCount,
        string lastError,
        DateTime createdAt,
        DateTime lastRetryAt,
        DateTime processedAt)
        => new(
            queueId,
            regId,
            reffId,
            labelTypeId,
            sourceContext,
            targetEndpoint,
            payloadJson,
            status,
            retryCount,
            lastError,
            createdAt,
            lastRetryAt,
            processedAt);

    public void RefreshPayload(string payloadJson, string? targetEndpoint = null)
    {
        Guard.Against.NullOrWhiteSpace(payloadJson, nameof(payloadJson));

        if (Status != EmrLabelQueueStatusEnum.Pending
            && Status != EmrLabelQueueStatusEnum.Failed)
            throw new InvalidOperationException(
                $"Queue {QueueId} berstatus {Status}; refresh payload hanya dari Pending atau Failed.");

        PayloadJson = payloadJson;
        if (!string.IsNullOrWhiteSpace(targetEndpoint))
            TargetEndpoint = targetEndpoint;

        Status = EmrLabelQueueStatusEnum.Pending;
        RetryCount = 0;
        LastError = string.Empty;
    }

    public void MarkProcessing()
    {
        if (Status != EmrLabelQueueStatusEnum.Pending
            && Status != EmrLabelQueueStatusEnum.Failed)
            throw new InvalidOperationException(
                $"Queue {QueueId} berstatus {Status}; processing hanya dari Pending atau Failed.");

        Status = EmrLabelQueueStatusEnum.Processing;
    }

    public void MarkFailed(string error, DateTime failedAt = default)
    {
        if (Status != EmrLabelQueueStatusEnum.Processing)
            throw new InvalidOperationException(
                $"Queue {QueueId} berstatus {Status}; failed hanya dari Processing.");

        var effectiveFailedAt = failedAt == default ? DateTime.Now : failedAt;
        var msg = string.IsNullOrWhiteSpace(error) ? "EMR label send failed" : error;
        LastError = msg.Length > MaxErrorLength ? msg[..MaxErrorLength] : msg;
        Status = EmrLabelQueueStatusEnum.Failed;
        RetryCount++;
        LastRetryAt = effectiveFailedAt;
        ProcessedAt = effectiveFailedAt;
    }

    public string QueueId { get; init; }
    public string RegId { get; init; }
    public string ReffId { get; init; }
    public string LabelTypeId { get; init; }
    public string SourceContext { get; init; }
    public string TargetEndpoint { get; private set; }
    public bool IsDeleteOperation =>
        TargetEndpoint.StartsWith(DeleteEndpointPrefix, StringComparison.OrdinalIgnoreCase);

    public string ResolveEffectiveEndpoint() =>
        IsDeleteOperation
            ? TargetEndpoint[DeleteEndpointPrefix.Length..].TrimStart()
            : TargetEndpoint;
    public string PayloadJson { get; private set; }
    public EmrLabelQueueStatusEnum Status { get; private set; }
    public int RetryCount { get; private set; }
    public string LastError { get; private set; }
    public DateTime CreatedAt { get; init; }
    public DateTime LastRetryAt { get; private set; }
    public DateTime ProcessedAt { get; private set; }

    private sealed record QueueKey(string QueueId) : IEmrLabelOutboundQueueKey;
}
