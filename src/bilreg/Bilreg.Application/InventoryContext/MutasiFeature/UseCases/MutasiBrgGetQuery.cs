using Ardalis.GuardClauses;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using MediatR;

namespace Bilreg.Application.InventoryContext.MutasiFeature.UseCases;

public record MutasiBrgGetQuery(string MutasiBrgId) 
    : IRequest<MutasiBrgGetResponse>, IMutasiBrgKey;

public record MutasiBrgGetResponse(
    string MutasiBrgId,
    string MutasiBrgDate,
    string State,
    LayananReff LayananAsal,
    LayananReff LayananTujuan,
    string OrderMutasiId,
    string DispatchNote,
    string IssuerUserId,
    IEnumerable<MutasiBrgGetItemResponse> ListItem,
    string CancelReason = "")
{
    public MutasiBrgGetResponse(
        string mutasiBrgId,
        string mutasiBrgDate,
        string state,
        LayananReff layananAsal,
        LayananReff layananTujuan,
        string orderMutasiId,
        string dispatchNote,
        string issuerUserId,
        string cancelReason,
        IEnumerable<MutasiBrgGetItemResponse> listItem)
        : this(mutasiBrgId, mutasiBrgDate, state, layananAsal, layananTujuan, orderMutasiId, dispatchNote, issuerUserId, listItem, cancelReason)
    {
    }
}

public record MutasiBrgGetItemResponse(
    int NoUrut,
    string BrgId,
    string BrgName,
    string BatchNo,
    string ExpiredDate,
    decimal QtyKirim,
    string SatuanId,
    string SatuanName,
    decimal? QtyOrder = null,
    decimal? QtyTerpenuhi = null,
    decimal? SisaBackorder = null);

public class MutasiBrgGetHandler : IRequestHandler<MutasiBrgGetQuery, MutasiBrgGetResponse>
{
    private readonly IMutasiBrgRepo _mutasiBrgRepo;
    private readonly IOrderMutasiRepo? _orderMutasiRepo;

    public MutasiBrgGetHandler(
        IMutasiBrgRepo mutasiBrgRepo,
        IOrderMutasiRepo? orderMutasiRepo = null)
    {
        _mutasiBrgRepo = mutasiBrgRepo;
        _orderMutasiRepo = orderMutasiRepo;
    }

    public Task<MutasiBrgGetResponse> Handle(MutasiBrgGetQuery request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.MutasiBrgId, nameof(request.MutasiBrgId));

        var model = _mutasiBrgRepo.LoadEntity(request)
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"MutasiBrg '{request.MutasiBrgId}' not found")
            );

        var orderItemsByBrgId = LoadOrderItemsByBrgId(model.OrderMutasiId);
        return Task.FromResult(GenResponse(model, orderItemsByBrgId));
    }

    private Dictionary<string, OrderMutasiItemModel>? LoadOrderItemsByBrgId(string? orderMutasiId)
    {
        if (string.IsNullOrWhiteSpace(orderMutasiId) || orderMutasiId.Trim() == "-" || _orderMutasiRepo is null)
            return null;

        var order = _orderMutasiRepo.LoadEntity(OrderMutasiModel.Key(orderMutasiId))
            .Match<OrderMutasiModel?>(
                onSome: x => x,
                onNone: () => null
            );

        if (order is null)
            return null;

        var map = new Dictionary<string, OrderMutasiItemModel>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in order.ListItem)
        {
            var brgId = item.Brg.BrgId;
            if (!string.IsNullOrWhiteSpace(brgId) && !map.ContainsKey(brgId))
                map[brgId] = item;
        }

        return map;
    }

    private static MutasiBrgGetResponse GenResponse(
        MutasiBrgModel model,
        IReadOnlyDictionary<string, OrderMutasiItemModel>? orderItemsByBrgId)
    {
        var items = model.ListItem
            .Select(x =>
            {
                OrderMutasiItemModel? orderItem = null;
                if (orderItemsByBrgId is not null && !string.IsNullOrWhiteSpace(x.Brg.BrgId))
                    orderItemsByBrgId.TryGetValue(x.Brg.BrgId, out orderItem);

                return new MutasiBrgGetItemResponse(
                    x.NoUrut,
                    x.Brg.BrgId,
                    x.Brg.BrgName,
                    x.BatchNo,
                    NormalizeExpiredDate(x.ExpiredDate),
                    x.QtyKirim,
                    x.Satuan.SatuanId,
                    x.Satuan.SatuanName,
                    orderItem?.Qty,
                    orderItem?.QtyTerpenuhi,
                    orderItem?.SisaBackorder
                );
            })
            .ToList();

        var dateStr = model.MutasiBrgDate == default 
            ? string.Empty 
            : model.MutasiBrgDate.ToString("yyyy-MM-dd HH:mm:ss");

        return new MutasiBrgGetResponse(
            model.MutasiBrgId,
            dateStr,
            model.State.ToString(),
            model.LayananAsal,
            model.LayananTujuan,
            model.OrderMutasiId,
            model.DispatchNote,
            model.IssuerUserId,
            model.CancelReason,
            items
        );
    }

    private static string NormalizeExpiredDate(string? expiredDate)
    {
        var trimmed = expiredDate?.Trim() ?? string.Empty;
        return string.Equals(trimmed, "3000-01-01", StringComparison.Ordinal)
            ? string.Empty
            : trimmed;
    }
}
