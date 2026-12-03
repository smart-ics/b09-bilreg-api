using Bilreg.Domain.Shared.EmrLabelFeature;

namespace Bilreg.Infrastructure.Shared.EmrLabelFeature;

public record EmrLabelOutboundQueueDto(
    string QueueId,
    string RegId,
    string ReffId,
    string LabelTypeId,
    string SourceContext,
    string TargetEndpoint,
    string PayloadJson,
    int Status,
    int RetryCount,
    string LastError,
    DateTime CreatedAt,
    DateTime LastRetryAt,
    DateTime ProcessedAt)
{
    public static EmrLabelOutboundQueueDto FromModel(EmrLabelOutboundQueueModel model)
        => new(
            model.QueueId,
            model.RegId,
            model.ReffId,
            model.LabelTypeId,
            model.SourceContext,
            model.TargetEndpoint,
            model.PayloadJson,
            (int)model.Status,
            model.RetryCount,
            model.LastError,
            model.CreatedAt,
            model.LastRetryAt,
            model.ProcessedAt);

    public EmrLabelOutboundQueueModel ToModel()
        => EmrLabelOutboundQueueModel.Rehydrate(
            QueueId,
            RegId,
            ReffId,
            LabelTypeId,
            SourceContext,
            TargetEndpoint,
            PayloadJson,
            (EmrLabelQueueStatusEnum)Status,
            RetryCount,
            LastError,
            CreatedAt,
            LastRetryAt,
            ProcessedAt);
}
