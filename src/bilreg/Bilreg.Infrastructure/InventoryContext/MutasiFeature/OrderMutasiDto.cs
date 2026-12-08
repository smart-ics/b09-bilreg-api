using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using Bilreg.Domain.InventoryContext.StokFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;

namespace Bilreg.Infrastructure.InventoryContext.MutasiFeature;

public record OrderMutasiDto(
    string OrderMutasiId, DateTime OrderMutasiDate, OrderMutasiStateEnum State,
    OrderMutasiPriorityEnum Priority,

    string LayananOrderId, string LayananOrderName,
    string LayananTujuanId, string LayananTujuanName,

    string ApprovalUserId, DateTime ApprovalDate,
    string RejectionUserId, DateTime RejectionDate,
    string OrderNote,

    string CrtUser, DateTime CrtDate, string UpdUser,
    DateTime UpdDate, string VodUser, DateTime VodDate,
    string DecisionReason = "")
{
    public static OrderMutasiDto FromModel(OrderMutasiModel model)
    {
        var result = new OrderMutasiDto(
            model.OrderMutasiId,
            model.OrderMutasiDate,
            model.State,
            model.Priority,
            model.LayananOrder.LayananId,
            model.LayananOrder.LayananName,
            model.LayananTujuan.LayananId,
            model.LayananTujuan.LayananName,
            model.Approval.UserId, 
            model.Approval.Timestamp,
            model.Rejection.UserId,
            model.Rejection.Timestamp,
            model.OrderNote,
            model.AuditTrail.Created.UserId,
            model.AuditTrail.Created.Timestamp,
            model.AuditTrail.Modified.UserId,
            model.AuditTrail.Modified.Timestamp,
            model.AuditTrail.Voided.UserId,
            model.AuditTrail.Voided.Timestamp,
            model.DecisionReason
        );
        return result;
    }

    public OrderMutasiModel ToModel(IEnumerable<OrderMutasiItemModel> listBrg)
    {
        var crt = new AuditInfoType(CrtUser, CrtDate);
        var upd = new AuditInfoType(UpdUser, UpdDate);
        var vod = new AuditInfoType(VodUser, VodDate);
        var auditTrail = new AuditTrailType(crt, upd, vod);
        var approval = new ApprovalType(ApprovalUserId, ApprovalDate);
        var rejection = new ApprovalType(RejectionUserId, RejectionDate);

        var result = new OrderMutasiModel(
            OrderMutasiId,
            OrderMutasiDate,
            State,
            new LayananReff(LayananOrderId, LayananOrderName),
            new LayananReff(LayananTujuanId, LayananTujuanName),
            approval, rejection,
            OrderNote,
            auditTrail,
            listBrg?.ToList() ?? [],
            Priority,
            DecisionReason);
        return result;
    }
}
