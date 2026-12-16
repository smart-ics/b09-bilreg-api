using Bilreg.Domain.Shared.EmrOrderImpleFeature;

namespace Bilreg.Infrastructure.Shared.EmrOrderImpleFeature;

public record EmrOrderImpleOutboundQueueDto(
    string QueueId,
    string RegId,
    string ChartOrderItemId,
    string ImpleId,
    int Status,
    int RetryCount,
    int MaxRetryCount,
    string LastError,
    DateTime CreatedAt,
    DateTime ProcessedAt)
{
    public static EmrOrderImpleOutboundQueueDto FromModel(EmrOrderImpleOutboundQueueModel model)
        => new(
            model.QueueId,
            model.RegId,
            model.ChartOrderItemId,
            model.ImpleId,
            (int)model.Status,
            model.RetryCount,
            model.MaxRetryCount,
            model.LastError,
            model.CreatedAt,
            model.ProcessedAt);

    public EmrOrderImpleOutboundQueueModel ToModel()
        => EmrOrderImpleOutboundQueueModel.Rehydrate(
            QueueId,
            RegId,
            ChartOrderItemId,
            ImpleId,
            (EmrOrderImpleQueueStatusEnum)Status,
            RetryCount,
            MaxRetryCount,
            LastError,
            CreatedAt,
            ProcessedAt);
}
