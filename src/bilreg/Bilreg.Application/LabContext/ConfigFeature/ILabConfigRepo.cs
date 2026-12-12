using Bilreg.Domain.LabContext.ConfigFeature;

namespace Bilreg.Application.LabContext.ConfigFeature;

public interface ILabConfigRepo
{
    IReadOnlyList<LabConfigModel> ListByKey(string configKey);
    void ReplaceByKey(string configKey, IReadOnlyList<string> values, string userId, DateTime timestamp);
}
