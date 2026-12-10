using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext.RequestStokFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;

namespace Bilreg.Infrastructure.InventoryContext.RequestStokFeature;

public record RequestStokDto(
    string RequestStokId,
    string BrgId,
    string BrgName,
    string LayananId,
    string LayananName,
    decimal RequestQty,
    decimal ReceivedQty,
    bool IsClosed,
    string SatuanId,
    string SatuanName,
    string GroupRekDkId,
    string GroupRekDkName,
    DateTime LastRequestDate,
    string CrtUser,
    DateTime CrtDate,
    string UpdUser,
    DateTime UpdDate,
    string VodUser,
    DateTime VodDate,
    int Priority = (int)RequestStokPriorityEnum.Cito)
{
    public static RequestStokDto FromModel(RequestStokModel model)
    {
        return new RequestStokDto(
            model.RequestStokId,
            model.Brg.BrgId,
            model.Brg.BrgName,
            model.Layanan.LayananId,
            model.Layanan.LayananName,
            model.RequestQty,
            model.ReceivedQty,
            model.IsClosed,
            model.Satuan.SatuanId,
            model.Satuan.SatuanName,
            model.GroupRekDk.GroupRekDkId,
            model.GroupRekDk.GroupRekDkName,
            model.LastRequestDate,
            model.AuditTrail.Created.UserId,
            model.AuditTrail.Created.Timestamp,
            model.AuditTrail.Modified.UserId,
            model.AuditTrail.Modified.Timestamp,
            model.AuditTrail.Voided.UserId,
            model.AuditTrail.Voided.Timestamp,
            (int)model.Priority);
    }

    public RequestStokModel ToModel()
    {
        var groupRekDk = string.IsNullOrWhiteSpace(GroupRekDkId) || string.IsNullOrWhiteSpace(GroupRekDkName)
            ? GroupRekDkType.Default
            : new GroupRekDkType(GroupRekDkId, GroupRekDkName);

        var auditTrail = new AuditTrailType(
            new AuditInfoType(CrtUser, CrtDate),
            new AuditInfoType(UpdUser, UpdDate),
            new AuditInfoType(VodUser, VodDate));

        var priority = Enum.IsDefined(typeof(RequestStokPriorityEnum), Priority)
            ? (RequestStokPriorityEnum)Priority
            : RequestStokPriorityEnum.Cito;

        return new RequestStokModel(
            RequestStokId,
            new BrgReff(BrgId, BrgName),
            new LayananReff(LayananId, LayananName),
            RequestQty,
            ReceivedQty,
            IsClosed,
            new SatuanReff(SatuanId, SatuanName),
            groupRekDk,
            LastRequestDate,
            auditTrail,
            priority);
    }
}
