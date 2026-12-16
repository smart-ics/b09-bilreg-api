namespace Bilreg.Application.LabContext.LabOrderFeature;

public interface ILabOrderItemEmrLabelUpdater
{
    void UpdateEmrLabelId(string orderId, int itemNo, string emrLabelId);
}
