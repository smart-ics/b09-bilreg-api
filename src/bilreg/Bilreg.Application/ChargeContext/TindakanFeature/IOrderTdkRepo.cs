using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Application.ChargeContext.TindakanFeature;

public interface IOrderTdkRepo :
    ISaveChange<OrderTdkModel>,
    ILoadEntity<OrderTdkModel, IOrderTdkKey>,
    IDelete<IOrderTdkKey>,
    IListData<OrderTdkModel, IPasienKey>,
    IListData<OrderTdkModel, IRegKey>
{
    IEnumerable<OrderTdkModel> ListDataByChartOrder(string chartOrderId, string reffId);
    void UpsertChartOrderImple(string chartId, string reffId, string impleId);
    void DeleteChartOrderImple(string chartId, string reffId);
}
