using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.PurchaseContext.PurchaseOrderFeature;
using Bilreg.Domain.PurchaseContext.ReturBeliFeature;
using Nuna.Lib.DataAccessHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.PurchaseContext.ReturBeliFeature;

public interface IReturBeliRepo :
    ISaveChange<ReturBeliModel>,
    ILoadEntity<ReturBeliModel, IReturBeliKey>,
    IListDataMayBe<ReturBeliView, Periode>
{
}

public record ReturBeliView(
    string ReturBeliId,
    DateTime ReturBeliDate,
    PartnerReff Supplier,
    LayananReff Gudang,
    string DoReffId,
    string AlasanRetur,
    KompensasiReturEnum Kompensasi,
    ReturBeliStatusEnum Status,
    decimal SubTotal,
    decimal TaxTotal,
    decimal Pembulatan,
    decimal GrandTotal
);
