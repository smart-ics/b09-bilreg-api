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
    string Priority = "Cito",
    decimal InTransitQty = 0m,
    decimal ActiveOrderQty = 0m,
    decimal UncommittedQty = 0m)
{
    public static RequestStokItemDto FromModel(RequestStokModel model)
        => FromModel(model, 0m, 0m);

    public static RequestStokItemDto FromModel(
        RequestStokModel model,
        decimal inTransitQty,
        decimal activeOrderQty)
    {
        var uncommittedQty = Math.Max(0m, model.OutstandingQty - inTransitQty - activeOrderQty);
        return new(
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
            model.Priority.ToString(),
            inTransitQty,
            activeOrderQty,
            uncommittedQty);
    }
}
