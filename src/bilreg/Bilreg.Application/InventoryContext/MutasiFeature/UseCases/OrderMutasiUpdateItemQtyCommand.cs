using Ardalis.GuardClauses;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.InventoryContext.MutasiFeature.UseCases;

public record OrderMutasiUpdateItemQtyCommand(
    string OrderMutasiId,
    string BrgId,
    decimal Qty,
    string UserId) : IRequest, IOrderMutasiKey, IBrgKey;

public class OrderMutasiUpdateItemQtyHandler : IRequestHandler<OrderMutasiUpdateItemQtyCommand>
{
    private readonly IOrderMutasiRepo _orderMutasiRepo;
    private readonly ITglJamProvider? _tglJamProvider;

    public OrderMutasiUpdateItemQtyHandler(
        IOrderMutasiRepo orderMutasiRepo,
        ITglJamProvider? tglJamProvider = null)
    {
        _orderMutasiRepo = orderMutasiRepo;
        _tglJamProvider = tglJamProvider;
    }

    public Task Handle(OrderMutasiUpdateItemQtyCommand request, CancellationToken cancellationToken)
    {
        // GUARD
        Guard.Against.NullOrWhiteSpace(request.OrderMutasiId);
        Guard.Against.NullOrWhiteSpace(request.BrgId);
        Guard.Against.Negative(request.Qty);

        // BUILD
        var order = GetOrderMutasi(request);
        var now = _tglJamProvider?.Now ?? DateTime.Now;
        order.SetItemQty(new BrgKey(request.BrgId), request.Qty, request.UserId, trxDate: now);

        // PERSIST
        _orderMutasiRepo.SaveChanges(order);
        return Task.CompletedTask;
    }

    private OrderMutasiModel GetOrderMutasi(OrderMutasiUpdateItemQtyCommand key)
    {
        var maybe = _orderMutasiRepo.LoadEntity(key);
        if (!maybe.HasValue)
            throw new KeyNotFoundException($"OrderMutasi {key.OrderMutasiId} not found");

        return maybe.Value;
    }
}
