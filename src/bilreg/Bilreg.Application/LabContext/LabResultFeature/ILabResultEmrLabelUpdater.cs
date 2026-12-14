namespace Bilreg.Application.LabContext.LabResultFeature;

public interface ILabResultEmrLabelUpdater
{
    void UpdateEmrLabelIdByBillingTindakanId(string billingTindakanId, string emrLabelId);
}
