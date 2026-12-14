using Ardalis.GuardClauses;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using Bilreg.Domain.InventoryContext.StokFeature;
using MediatR;

namespace Bilreg.Application.InventoryContext.MutasiFeature.UseCases;

public record OrderMutasiGetQuery(string OrderMutasiId) 
    : IRequest<OrderMutasiGetResponse>, IOrderMutasiKey;

public record OrderMutasiGetResponse(string OrderMutasiId, string OrderMutasiDate, 
    string State, string Priority, LayananReff LayananOrder, LayananReff LayananTujuan,
    OrderMutasiApprovalGetResponse Approval, OrderMutasiApprovalGetResponse Rejection, string OrderNote, 
    IEnumerable<OrderMutasiItemGetResponse> ListItem,
    string DecisionReason = "",
    string? ActiveDraftMutasiBrgId = null);

public record OrderMutasiApprovalGetResponse(string UserId, string Date);

public record OrderMutasiItemGetResponse(int NoUrut, BrgReff Brg, decimal StokCurrent, decimal Qty, decimal QtyTerpenuhi, decimal SisaBackorder, SatuanType Satuan);

public class OrderMutasiGetHandler : IRequestHandler<OrderMutasiGetQuery, OrderMutasiGetResponse>
{
    private readonly IOrderMutasiRepo _orderMutasiRepo;
    private readonly IMutasiBrgRepo? _mutasiBrgRepo;

    public OrderMutasiGetHandler(
        IOrderMutasiRepo orderMutasiRepo,
        IMutasiBrgRepo? mutasiBrgRepo = null)
    {
        _orderMutasiRepo = orderMutasiRepo;
        _mutasiBrgRepo = mutasiBrgRepo;
    }

    public Task<OrderMutasiGetResponse> Handle(OrderMutasiGetQuery request, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.OrderMutasiId);

        var order = _orderMutasiRepo.LoadEntity(request)
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"OrderMutasi {request.OrderMutasiId} not found")
            );

        var activeDraftId = _mutasiBrgRepo?.FindActiveDraftIdByOrderMutasi(order.OrderMutasiId);
        return Task.FromResult(GenResponse(order, activeDraftId));
    }

    private static OrderMutasiGetResponse GenResponse(OrderMutasiModel order, string? activeDraftMutasiBrgId)
    {
        var items = order.ListItem
            .Select(x => new OrderMutasiItemGetResponse(x.NoUrut, x.Brg, x.StokCurrent, x.Qty, x.QtyTerpenuhi, x.SisaBackorder, x.Satuan))
            .ToList();

        var approval = new OrderMutasiApprovalGetResponse(order.Approval.UserId, order.Approval.Timestamp.ToString("yyyy-MM-dd HH:mm:ss"));
        var rejection = new OrderMutasiApprovalGetResponse(order.Rejection.UserId, order.Rejection.Timestamp.ToString("yyyy-MM-dd HH:mm:ss"));

        var result = new OrderMutasiGetResponse(order.OrderMutasiId, 
            order.OrderMutasiDate.ToString("yyyy-MM-dd HH:mm:ss"), order.State.ToString(), 
            order.Priority.ToString(),
            order.LayananOrder, order.LayananTujuan, approval, rejection, order.OrderNote, items, order.DecisionReason, activeDraftMutasiBrgId);
        return result;
    }
}
