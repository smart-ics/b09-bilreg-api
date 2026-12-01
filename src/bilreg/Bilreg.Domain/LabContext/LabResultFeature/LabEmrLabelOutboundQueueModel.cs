using Ardalis.GuardClauses;
using Nuna.Lib.AutoNumberHelper;

namespace Bilreg.Domain.LabContext.LabResultFeature;

public enum LabEmrLabelQueueStatusEnum
{
    Pending = 0,
    Processing = 1,
    Succeeded = 2,
    Failed = 3
}

public class LabEmrLabelOutboundQueueModel : ILabEmrLabelOutboundQueueKey
{
    private const string IdPrefix = "LEQ";
    private const int MaxErrorLength = 500;
    private static readonly DateTime EmptyDate = new(3000, 1, 1);

    private LabEmrLabelOutboundQueueModel(
        string queueId,
        string orderId,
        string resultDocumentId,
        int versionNo,
        string billingTindakanId,
        string discipline,
        string payloadJson,
        LabEmrLabelQueueStatusEnum status,
        int retryCount,
        string lastError,
        DateTime createdAt,
        DateTime lastRetryAt,
        DateTime processedAt)
    {
        QueueId = queueId;
        OrderId = orderId;
        ResultDocumentId = resultDocumentId;
        VersionNo = versionNo;
        BillingTindakanId = billingTindakanId;
        Discipline = discipline;
        PayloadJson = payloadJson;
        Status = status;
        RetryCount = retryCount;
        LastError = lastError;
        CreatedAt = createdAt;
        LastRetryAt = lastRetryAt;
        ProcessedAt = processedAt;
    }

    public static ILabEmrLabelOutboundQueueKey Key(string queueId) => new QueueKey(queueId);

    public static LabEmrLabelOutboundQueueModel Create(
        string orderId,
        string resultDocumentId,
        int versionNo,
        string billingTindakanId,
        string discipline,
        string payloadJson,
        DateTime createdAt = default)
    {
        Guard.Against.NullOrWhiteSpace(orderId, nameof(orderId));
        Guard.Against.NullOrWhiteSpace(resultDocumentId, nameof(resultDocumentId));
        Guard.Against.NegativeOrZero(versionNo, nameof(versionNo));
        Guard.Against.NullOrWhiteSpace(billingTindakanId, nameof(billingTindakanId));
        Guard.Against.NullOrWhiteSpace(discipline, nameof(discipline));
        Guard.Against.NullOrWhiteSpace(payloadJson, nameof(payloadJson));

        var queueId = NunaId.New(IdPrefix);
        var effectiveCreatedAt = createdAt == default ? DateTime.Now : createdAt;

        return new LabEmrLabelOutboundQueueModel(
            queueId,
            orderId,
            resultDocumentId,
            versionNo,
            billingTindakanId,
            discipline,
            payloadJson,
            LabEmrLabelQueueStatusEnum.Pending,
            retryCount: 0,
            lastError: string.Empty,
            createdAt: effectiveCreatedAt,
            lastRetryAt: EmptyDate,
            processedAt: EmptyDate);
    }

    public static LabEmrLabelOutboundQueueModel Rehydrate(
        string queueId,
        string orderId,
        string resultDocumentId,
        int versionNo,
        string billingTindakanId,
        string discipline,
        string payloadJson,
        LabEmrLabelQueueStatusEnum status,
        int retryCount,
        string lastError,
        DateTime createdAt,
        DateTime lastRetryAt,
        DateTime processedAt)
        => new(
            queueId,
            orderId,
            resultDocumentId,
            versionNo,
            billingTindakanId,
            discipline,
            payloadJson,
            status,
            retryCount,
            lastError,
            createdAt,
            lastRetryAt,
            processedAt);

    public void MarkProcessing()
    {
        if (Status != LabEmrLabelQueueStatusEnum.Pending
            && Status != LabEmrLabelQueueStatusEnum.Failed)
            throw new InvalidOperationException(
                $"Queue {QueueId} berstatus {Status}; processing hanya dari Pending atau Failed.");

        Status = LabEmrLabelQueueStatusEnum.Processing;
    }

    public void MarkSucceeded(DateTime processedAt = default)
    {
        if (Status != LabEmrLabelQueueStatusEnum.Processing)
            throw new InvalidOperationException(
                $"Queue {QueueId} berstatus {Status}; succeeded hanya dari Processing.");

        Status = LabEmrLabelQueueStatusEnum.Succeeded;
        ProcessedAt = processedAt == default ? DateTime.Now : processedAt;
        LastError = string.Empty;
    }

    public void MarkFailed(string error, DateTime failedAt = default)
    {
        if (Status != LabEmrLabelQueueStatusEnum.Processing)
            throw new InvalidOperationException(
                $"Queue {QueueId} berstatus {Status}; failed hanya dari Processing.");

        var effectiveFailedAt = failedAt == default ? DateTime.Now : failedAt;
        var msg = string.IsNullOrWhiteSpace(error) ? "EMR label send failed" : error;
        LastError = msg.Length > MaxErrorLength ? msg[..MaxErrorLength] : msg;
        Status = LabEmrLabelQueueStatusEnum.Failed;
        RetryCount++;
        LastRetryAt = effectiveFailedAt;
        ProcessedAt = effectiveFailedAt;
    }

    public string QueueId { get; init; }
    public string OrderId { get; init; }
    public string ResultDocumentId { get; init; }
    public int VersionNo { get; init; }
    public string BillingTindakanId { get; init; }
    public string Discipline { get; init; }
    public string PayloadJson { get; init; }
    public LabEmrLabelQueueStatusEnum Status { get; private set; }
    public int RetryCount { get; private set; }
    public string LastError { get; private set; }
    public DateTime CreatedAt { get; init; }
    public DateTime LastRetryAt { get; private set; }
    public DateTime ProcessedAt { get; private set; }

    private sealed record QueueKey(string QueueId) : ILabEmrLabelOutboundQueueKey;
}
