using Bilreg.Domain.RadContext.RadOwareFeature;

namespace Bilreg.Application.RadContext.RadOwareFeature;

public record RadOwareQueueDto(
    string QueueId,
    string OrderId,
    string OrderNo,
    string AccessionNo,
    string PatientName,
    string Modality,
    string PayloadJson,
    int QueueStatus,
    int RetryCount,
    DateTime LastRetryDate,
    DateTime ProcessedDate,
    string LastError,
    DateTime CrtDate) : IRadOwareQueueKey
{
    public RadOwareQueueDto() : this(
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        0,
        0,
        new DateTime(3000, 1, 1),
        new DateTime(3000, 1, 1),
        string.Empty,
        new DateTime(3000, 1, 1))
    {
    }

    public static RadOwareQueueDto FromModel(RadOwareQueueModel model)
        => new(
            model.QueueId,
            model.OrderId,
            model.OrderNo,
            model.AccessionNo,
            model.PatientName,
            model.Modality,
            model.PayloadJson,
            (int)model.QueueStatus,
            model.RetryCount,
            model.LastRetryDate,
            model.ProcessedDate,
            model.LastError,
            model.CrtDate);

    public RadOwareQueueModel ToModel()
        => RadOwareQueueModel.Rehydrate(
            QueueId,
            OrderId,
            OrderNo,
            AccessionNo,
            PatientName,
            Modality,
            PayloadJson,
            (RadOwareQueueStatusEnum)QueueStatus,
            RetryCount,
            LastRetryDate,
            ProcessedDate,
            LastError,
            CrtDate);
}
