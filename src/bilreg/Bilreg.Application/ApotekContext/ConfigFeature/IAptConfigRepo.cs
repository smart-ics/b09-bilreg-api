using Bilreg.Domain.ApotekContext.ConfigFeature;

namespace Bilreg.Application.ApotekContext.ConfigFeature;

public interface IAptConfigRepo
{
    IReadOnlyList<AptConfigModel> ListByKey(string configKey);
    IReadOnlyList<LayananApotekOption> ListLayananApotek();
    void ReplaceByKey(string configKey, IReadOnlyList<string> values, string userId, DateTime timestamp);
}
