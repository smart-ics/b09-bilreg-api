namespace Bilreg.Application.IgdContext.TindakanIgdFeature;

public interface ITindakanIgdEmrLabelUpdater
{
    string? GetEmrLabelId(string tindakanIgdId);
    bool TryUpdateEmrLabelIdIfExists(string tindakanIgdId, string emrLabelId);
}
