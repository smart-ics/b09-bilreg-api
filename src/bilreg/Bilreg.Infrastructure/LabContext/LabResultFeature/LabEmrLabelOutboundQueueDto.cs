using Bilreg.Domain.LabContext.LabResultFeature;

namespace Bilreg.Infrastructure.LabContext.LabResultFeature;

public record LabEmrLabelOutboundQueueDto(
    string QueueId,
    string OrderId,
    string ResultDocumentId,
    int VersionNo,
    string BillingTindakanId,
    string Discipline,
    string PayloadJson,
    int Status,
    int RetryCount,
    string LastError,
    DateTime CreatedAt,
    DateTime LastRetryAt,
    DateTime ProcessedAt)
{
    public static LabEmrLabelOutboundQueueDto FromModel(LabEmrLabelOutboundQueueModel model)
        => new(
            model.QueueId,
            model.OrderId,
            model.ResultDocumentId,
            model.VersionNo,
            model.BillingTindakanId,
            model.Discipline,
            model.PayloadJson,
            (int)model.Status,
            model.RetryCount,
            model.LastError,
            model.CreatedAt,
            model.LastRetryAt,
            model.ProcessedAt);

    public LabEmrLabelOutboundQueueModel ToModel()
        => LabEmrLabelOutboundQueueModel.Rehydrate(
            QueueId,
            OrderId,
            ResultDocumentId,
            VersionNo,
            BillingTindakanId,
            Discipline,
            PayloadJson,
            (LabEmrLabelQueueStatusEnum)Status,
            RetryCount,
            LastError,
            CreatedAt,
            LastRetryAt,
            ProcessedAt);
}
