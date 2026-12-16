using Bilreg.Domain.InventoryContext.ConfigFeature;

namespace Bilreg.Application.InventoryContext.ConfigFeature;

public interface IGudangFarConfigRepo
{
    IReadOnlyList<GudangFarConfigModel> ListByKey(string configKey);
    IReadOnlyList<LayananGudangOption> ListLayananGudang();
    void ReplaceByKey(string configKey, IReadOnlyList<string> values, string userId, DateTime timestamp);
}
