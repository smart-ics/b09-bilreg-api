using Bilreg.Domain.ApotekContext.ConfigFeature;

namespace Bilreg.Application.ApotekContext.ConfigFeature;

public interface IAptConfigLocalRepo
{
    IReadOnlyList<AptConfigLocalModel> ListByKeyWorkstation(string configKey, string workstationId);
    void ReplaceByKeyWorkstation(string configKey, string workstationId, IReadOnlyList<string> values, string userId, DateTime timestamp);
}
