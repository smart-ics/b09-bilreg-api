using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;

namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature;

public interface IKmoEarlyExitMaterialRouter
{
    void RouteOpenedSterileMaterialToRsCost(
        OpCaseModel opCase,
        IReadOnlyList<KmoMaterialLine> openedSterileMaterials,
        string actorId);
}
