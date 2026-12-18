using Bilreg.Domain.LabContext.LabMasterFeature;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Application.LabContext.LabMasterFeature;

public interface ILabSpecimenMasterRepo :
    ISaveChange<LabSpecimenMasterModel>,
    ILoadEntity<LabSpecimenMasterModel, ILabSpecimenKey>,
    IListData<LabSpecimenMasterModel>
{
    IEnumerable<LabSpecimenMasterModel> ListData(string? search, bool? isActive = null);
    void Delete(ILabSpecimenKey key);
    bool IsUsed(ILabSpecimenKey key);
}
