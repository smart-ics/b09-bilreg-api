using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature;

public interface IOperationMaterialStagingRepo
{
    MayBe<OperationMaterialStagingModel> LoadByOrderOpId(string orderOpId);
    void SaveChanges(OperationMaterialStagingModel model);
}
