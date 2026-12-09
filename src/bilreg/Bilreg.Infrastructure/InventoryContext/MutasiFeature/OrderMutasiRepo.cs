using System.Data;
using Bilreg.Application.InventoryContext.MutasiFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using Bilreg.Domain.InventoryContext.StokFeature;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Infrastructure.InventoryContext.MutasiFeature;

public class OrderMutasiRepo : IOrderMutasiRepo
{
    private readonly IOrderMutasiDal _orderMutasiDal;
    private readonly IOrderMutasiItemDal _orderMutasiItemDal;

    public OrderMutasiRepo(IOrderMutasiDal orderMutasiDal,
        IOrderMutasiItemDal orderMutasiItemDal)
    {
        _orderMutasiDal = orderMutasiDal;
        _orderMutasiItemDal = orderMutasiItemDal;
    }

    public void DeleteEntity(IOrderMutasiKey key)
    {
        _orderMutasiItemDal.Delete(key);
        _orderMutasiDal.Delete(key);
    }

    public IEnumerable<OrderMutasiHeaderView> ListData(Periode filter)
    {
        var listDto = _orderMutasiDal.ListData(filter) ?? [];
        return listDto.Select(MapToHeaderView);
    }

    public IEnumerable<OrderMutasiHeaderView> ListData(ILayananKey layananOrder, Periode filter)
    {
        var listDto = _orderMutasiDal.ListData(layananOrder, filter) ?? [];
        return listDto.Select(MapToHeaderView);
    }

    public IEnumerable<OrderMutasiHeaderView> ListByLayananOrder(ILayananKey layananOrder, Periode filter)
        => ListData(layananOrder, filter);

    public IEnumerable<OrderMutasiHeaderView> ListDraftState()
    {
        var listDto = _orderMutasiDal.ListDraftState() ?? [];
        return listDto.Select(MapToHeaderView);
    }

    public IEnumerable<OrderMutasiHeaderView> ListApprovedState(Periode filter)
        => ListApprovedState(filter, null);

    public IEnumerable<OrderMutasiHeaderView> ListApprovedState(Periode filter, string? layananTujuanId)
    {
        var listDto = _orderMutasiDal.ListApprovedState(filter, layananTujuanId) ?? [];
        return listDto.Select(MapToHeaderView);
    }

    public MayBe<OrderMutasiModel> LoadEntity(IOrderMutasiKey key)
    {
        var orderMutasi = _orderMutasiDal.GetData(key);
        var listItemDto = _orderMutasiItemDal.ListData(key)?.ToList() ?? [];
        var listItem = listItemDto.Select(x => x.ToModel());
        var model = orderMutasi?.ToModel(listItem);
        return MayBe.From(model!);
    }

    public MayBe<OrderMutasiModel> LoadEntityForUpdate(IOrderMutasiKey key, IDbConnection conn, IDbTransaction trans)
    {
        var orderMutasi = _orderMutasiDal.GetDataForUpdate(key, conn, trans);
        if (orderMutasi is null)
            return MayBe<OrderMutasiModel>.None;

        var listItemDto = _orderMutasiItemDal.ListData(key, conn, trans)?.ToList() ?? [];
        var listItem = listItemDto.Select(x => x.ToModel());
        var model = orderMutasi.ToModel(listItem);
        return MayBe.From(model);
    }

    public void SaveChanges(OrderMutasiModel model)
    {
        var dto = OrderMutasiDto.FromModel(model);
        LoadEntity(model)
            .Match(
                onSome: _ => _orderMutasiDal.Update(dto),
                onNone: () => _orderMutasiDal.Insert(dto)
            );

        var listBrgDto = model.ListItem
            .Select(x => OrderMutasiItemDto.FromModel(model.OrderMutasiId, x));
        _orderMutasiItemDal.Delete(model);
        _orderMutasiItemDal.Insert(listBrgDto);
    }

    public void SaveChanges(OrderMutasiModel model, IDbConnection conn, IDbTransaction trans)
    {
        var dto = OrderMutasiDto.FromModel(model);
        var existing = _orderMutasiDal.GetData(model, conn, trans);
        if (existing is not null)
            _orderMutasiDal.Update(dto, conn, trans);
        else
            _orderMutasiDal.Insert(dto, conn, trans);

        var listBrgDto = model.ListItem
            .Select(x => OrderMutasiItemDto.FromModel(model.OrderMutasiId, x));
        _orderMutasiItemDal.Delete(model, conn, trans);
        _orderMutasiItemDal.Insert(listBrgDto, conn, trans);
    }

    private static OrderMutasiHeaderView MapToHeaderView(OrderMutasiDto dto)
    {
        return new OrderMutasiHeaderView(
            dto.OrderMutasiId,
            dto.OrderMutasiDate,
            dto.State,
            new LayananReff(dto.LayananOrderId, dto.LayananOrderName),
            new LayananReff(dto.LayananTujuanId, dto.LayananTujuanName),
            dto.Priority,
            dto.OrderNote,
            dto.DecisionReason);
    }
}
