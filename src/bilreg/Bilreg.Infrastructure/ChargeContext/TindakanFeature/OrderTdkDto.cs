using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;

namespace Bilreg.Infrastructure.ChargeContext.TindakanFeature;

public record OrderTdkDto(
    string OrderTdkId,
    DateTime OrderTdkDate,
    string PasienId,
    string PasienName,
    string RegId,
    
    string PpaId,
    string PpaName,
    
    string LayananId,
    string LayananName,
    string TarifId,
    string TarifName,
    int Qty,
    string FreeTextOrder,
    string ChartId,
    string ChartOrderId,
    string ReffId,
    int NoUrut,
    int StatusOrder,
    string CrtUser, DateTime CrtDate, string UpdUser,
    DateTime UpdDate, string VodUser, DateTime VodDate,
    
    string TglLahir,
    string Gender)
{
    public static OrderTdkDto FromModel(OrderTdkModel model)
    {
        var result = new OrderTdkDto(
            model.OrderTdkId, model.OrderTdkDate,
            model.Pasien.PasienId, model.Pasien.PasienName,
            model.Reg.RegId,
            
            model.DokterOrder.PpaId, model.DokterOrder.PpaName, 
            model.Layanan.LayananId, model.Layanan.LayananName,
            model.Tarif.TarifId, model.Tarif.TarifName,
            model.Qty,
            model.FreeTextOrder,
            model.ChartId,
            model.ChartOrderId,
            model.ReffId,
            model.NoUrut,
            (int)model.StatusOrder,
            //      audit-trail
            model.AuditTrail.Created.UserId, model.AuditTrail.Created.Timestamp,
            model.AuditTrail.Modified.UserId, model.AuditTrail.Modified.Timestamp,
            model.AuditTrail.Voided.UserId, model.AuditTrail.Voided.Timestamp,
            //
            model.Pasien.TglLahir.ToString("yyyy-MM-dd"), model.Pasien.Gender
        );
        return result;
    }

    public OrderTdkModel ToModel()
    {
        var crt = new AuditInfoType(CrtUser, CrtDate);
        var upd = new AuditInfoType(UpdUser, UpdDate);
        var vod = new AuditInfoType(VodUser, VodDate);
        var auditTrail = new AuditTrailType(crt, upd, vod);

        var tglLahir = DateOnly.TryParse(TglLahir, out var parsedDate) ? parsedDate : DateOnly.MinValue;
        var pasien = new PasienReff(PasienId ?? string.Empty, PasienName ?? string.Empty, tglLahir, Gender ?? string.Empty);
        var reg = new RegReff(RegId ?? string.Empty, PasienId ?? string.Empty, PasienName ?? string.Empty);
        var ppa = new PpaReff(PpaId ?? string.Empty, PpaName ?? string.Empty);
        var layanan = new LayananReff(LayananId ?? string.Empty, LayananName ?? string.Empty);
        var tarif = new TarifReff(TarifId ?? string.Empty, TarifName ?? string.Empty);
        
        var result = new OrderTdkModel(
            OrderTdkId, OrderTdkDate, 
            pasien, reg, ppa, layanan, 
            tarif, Qty, FreeTextOrder,
            ChartId, ChartOrderId, ReffId, NoUrut,
            (StatusOrderEnum)StatusOrder, auditTrail);
        return result;
    }
}
