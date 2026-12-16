namespace Bilreg.Application.LabContext.LabOrderFeature;

public record LabOrderReleaseWorklistFilter(
    string? SearchTerm,
    DateTime? Date1,
    DateTime? Date2);

public record LabReleaseView(
    string OrderId,
    string OrderNo,
    string PatientName,
    DateTime VerifiedDate,
    int LastBillingReleaseStatus,
    DateTime ReleasedDate,
    int LabOrderStatus,
    string PatientId = "",
    string Gender = "",
    bool IsCito = false,
    string LayananPerujukName = "",
    string DokterPerujukName = "");

public interface ILabOrderReleaseWorklistDal
{
    IEnumerable<LabReleaseView> List(LabOrderReleaseWorklistFilter filter);
}
