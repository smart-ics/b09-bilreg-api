namespace Bilreg.Application.RadContext.RadOwareFeature;

public record RadOwareQueueWorklistFilter(
    int? QueueStatus,
    DateTime? Date1,
    DateTime? Date2,
    string? SearchTerm);

public record RadOwareQueueWorklistView(
    string QueueId,
    string OrderId,
    string OrderNo,
    string AccessionNo,
    string PatientName,
    string Modality,
    int QueueStatus,
    int RetryCount,
    string LastError,
    DateTime CrtDate,
    DateTime ProcessedDate);

public interface IRadOwareQueueWorklistDal
{
    IEnumerable<RadOwareQueueWorklistView> List(RadOwareQueueWorklistFilter filter);
}
