using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Application.ChargeContext.TindakanFeature;

public interface ITindakanRepo :
    ISaveChange<TindakanModel>,
    ILoadEntity<TindakanModel, ITindakanKey>,
    IDelete<ITindakanKey>,
    IListData<TindakanView, IRegKey>
{
    IEnumerable<TindakanJualView> ListDataTdkJual(IRegKey regKey);
    IEnumerable<string> ListPriorOrderItemIds(string regId);
    IEnumerable<string> ListActiveOrderItemIds(string regId);
    void UpdatePetugas(string tindakanId, string ppaId, string userId);
    string GetPetugasName(string ppaId);
}
