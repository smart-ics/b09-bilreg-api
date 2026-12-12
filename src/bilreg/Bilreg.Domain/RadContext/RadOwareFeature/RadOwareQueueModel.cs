using Ardalis.GuardClauses;
using Nuna.Lib.AutoNumberHelper;

namespace Bilreg.Domain.RadContext.RadOwareFeature;

public class RadOwareQueueModel : IRadOwareQueueKey
{
    private const string IdPrefix = "ROQ";
    private static readonly DateTime EmptyDate = new(3000, 1, 1);

    private RadOwareQueueModel(
        string queueId,
        string orderId,
        string orderNo,
        string accessionNo,
        string patientName,
        string modality,
        string payloadJson,
        RadOwareQueueStatusEnum queueStatus,
        int retryCount,
        DateTime lastRetryDate,
        DateTime processedDate,
        string lastError,
        DateTime crtDate)
    {
        QueueId = queueId;
        OrderId = orderId;
        OrderNo = orderNo;
        AccessionNo = accessionNo;
        PatientName = patientName;
        Modality = modality;
        PayloadJson = payloadJson;
        QueueStatus = queueStatus;
        RetryCount = retryCount;
        LastRetryDate = lastRetryDate;
        ProcessedDate = processedDate;
        LastError = lastError;
        CrtDate = crtDate;
    }

    public static IRadOwareQueueKey Key(string queueId) => new QueueKey(queueId);

    public static RadOwareQueueModel CreatePending(
        string orderId,
        string orderNo,
        string patientName,
        string modality,
        string payloadJson,
        DateTime createdAt = default)
    {
        Guard.Against.NullOrWhiteSpace(orderId, nameof(orderId));
        Guard.Against.NullOrWhiteSpace(orderNo, nameof(orderNo));
        Guard.Against.NullOrWhiteSpace(payloadJson, nameof(payloadJson));

        var queueId = NunaId.New(IdPrefix);
        var crtDate = createdAt == default ? DateTime.Now : createdAt;

        return new RadOwareQueueModel(
            queueId,
            orderId,
            orderNo,
            accessionNo: string.Empty,
            patientName: patientName ?? string.Empty,
            modality: modality ?? string.Empty,
            payloadJson,
            RadOwareQueueStatusEnum.Pending,
            retryCount: 0,
            lastRetryDate: EmptyDate,
            processedDate: EmptyDate,
            lastError: string.Empty,
            crtDate);
    }

    public static RadOwareQueueModel Rehydrate(
        string queueId,
        string orderId,
        string orderNo,
        string accessionNo,
        string patientName,
        string modality,
        string payloadJson,
        RadOwareQueueStatusEnum queueStatus,
        int retryCount,
        DateTime lastRetryDate,
        DateTime processedDate,
        string lastError,
        DateTime crtDate)
        => new(
            queueId,
            orderId,
            orderNo,
            accessionNo,
            patientName,
            modality,
            payloadJson,
            queueStatus,
            retryCount,
            lastRetryDate,
            processedDate,
            lastError,
            crtDate);

    public void MarkSent(string accessionNo, DateTime processedAt = default)
    {
        if (QueueStatus != RadOwareQueueStatusEnum.Pending
            && QueueStatus != RadOwareQueueStatusEnum.Failed)
            throw new InvalidOperationException(
                $"Queue {QueueId} berstatus {QueueStatus}; sent hanya diperbolehkan dari Pending atau Failed.");

        QueueStatus = RadOwareQueueStatusEnum.Sent;
        AccessionNo = accessionNo?.Trim() ?? string.Empty;
        ProcessedDate = processedAt == default ? DateTime.Now : processedAt;
        LastError = string.Empty;
    }

    public void MarkFailed(string error, DateTime failedAt = default)
    {
        if (QueueStatus != RadOwareQueueStatusEnum.Pending
            && QueueStatus != RadOwareQueueStatusEnum.Failed)
            throw new InvalidOperationException(
                $"Queue {QueueId} berstatus {QueueStatus}; failed hanya diperbolehkan dari Pending atau Failed.");

        var msg = string.IsNullOrWhiteSpace(error) ? "OWARE PACS send failed" : error;
        var timestamp = failedAt == default ? DateTime.Now : failedAt;

        LastError = msg.Length > 200 ? msg[..200] : msg;
        QueueStatus = RadOwareQueueStatusEnum.Failed;
        RetryCount++;
        LastRetryDate = timestamp;
        ProcessedDate = timestamp;
    }

    public void ResetForRetry(DateTime retryRequestedAt = default)
    {
        if (QueueStatus != RadOwareQueueStatusEnum.Failed)
            throw new InvalidOperationException(
                $"Queue {QueueId} berstatus {QueueStatus}; retry manual hanya diperbolehkan dari Failed.");

        QueueStatus = RadOwareQueueStatusEnum.Pending;
        LastRetryDate = retryRequestedAt == default ? DateTime.Now : retryRequestedAt;
        LastError = string.Empty;
    }

    public string QueueId { get; init; }
    public string OrderId { get; init; }
    public string OrderNo { get; init; }
    public string AccessionNo { get; private set; }
    public string PatientName { get; init; }
    public string Modality { get; init; }
    public string PayloadJson { get; init; }
    public RadOwareQueueStatusEnum QueueStatus { get; private set; }
    public int RetryCount { get; private set; }
    public DateTime LastRetryDate { get; private set; }
    public DateTime ProcessedDate { get; private set; }
    public string LastError { get; private set; }
    public DateTime CrtDate { get; init; }

    private sealed record QueueKey(string QueueId) : IRadOwareQueueKey;
}
