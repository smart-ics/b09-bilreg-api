using Bilreg.Domain.InventoryContext.RequestStokFeature;

namespace Bilreg.Application.InventoryContext.RequestStokFeature.UseCases;

public record RequestStokItemDto(
    string RequestStokId,
    string BrgId,
    string BrgName,
    string LayananId,
    string LayananName,
    decimal RequestQty,
    decimal ReceivedQty,
    decimal OutstandingQty,
    bool IsClosed,
    string SatuanId,
    string SatuanName,
    string GroupRekDkId,
    string GroupRekDkName,
    DateTime LastRequestDate,
    string Priority)
{
    public static RequestStokItemDto FromModel(RequestStokModel model) => new(
        model.RequestStokId,
        model.Brg.BrgId,
        model.Brg.BrgName,
        model.Layanan.LayananId,
        model.Layanan.LayananName,
        model.RequestQty,
        model.ReceivedQty,
        model.OutstandingQty,
        model.IsClosed,
        model.Satuan.SatuanId,
        model.Satuan.SatuanName,
        model.GroupRekDk.GroupRekDkId,
        model.GroupRekDk.GroupRekDkName,
        model.LastRequestDate,
        model.Priority.ToString());
}
