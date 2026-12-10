namespace Bilreg.Application.ChargeContext.TindakanFeature;

public interface ITindakanEmrLabelUpdater
{
    void UpdateEmrLabelId(string tindakanId, string emrLabelId);
    string? GetEmrLabelId(string tindakanId);
    bool TryUpdateEmrLabelIdIfActive(string tindakanId, string emrLabelId);
}
