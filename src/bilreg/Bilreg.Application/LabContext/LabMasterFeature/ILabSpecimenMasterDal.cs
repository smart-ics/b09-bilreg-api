using Bilreg.Domain.LabContext.LabMasterFeature;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Application.LabContext.LabMasterFeature;

public interface ILabSpecimenMasterDal :
    IInsert<LabSpecimenMasterDto>,
    IUpdate<LabSpecimenMasterDto>,
    IDelete<ILabSpecimenKey>,
    IGetData<LabSpecimenMasterDto?, ILabSpecimenKey>,
    IListData<LabSpecimenMasterDto>
{
    IEnumerable<LabSpecimenMasterDto> ListData(string? search, bool? isActive = null);
    bool IsUsed(ILabSpecimenKey key);
}
