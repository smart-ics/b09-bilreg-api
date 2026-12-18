using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Nuna.Lib.DataAccessHelper;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Application.LabContext.LabComponentMasterFeature;

public interface ILabComponentMasterRepo :
    ISaveChange<LabComponentMasterModel>,
    ILoadEntity<LabComponentMasterModel, ILabComponentMasterKey>,
    IListData<LabComponentMasterModel>,
    IListData<LabComponentMasterModel, LabComponentMasterListFilter>
{
    MayBe<LabComponentMasterModel> LoadByComponentCode(string componentCode);
    string AllocateNextComponentId();
    void Delete(ILabComponentMasterKey key);
    bool IsUsed(ILabComponentMasterKey key);
}
