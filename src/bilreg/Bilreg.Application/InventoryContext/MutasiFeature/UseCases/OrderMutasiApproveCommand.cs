using Ardalis.GuardClauses;
using Bilreg.Application.InventoryContext.RequestStokFeature;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.InventoryContext.MutasiFeature.UseCases;

public record OrderMutasiApproveCommand(string OrderMutasiId, string UserId) : IRequest, IOrderMutasiKey;

public class OrderMutasiApproveHandler : IRequestHandler<OrderMutasiApproveCommand>
{
    private readonly IOrderMutasiRepo _orderMutasiRepo;
    private readonly ITglJamProvider? _tglJamProvider;
    private readonly IRequestStokRefreshNotifier _refreshNotifier;

    public OrderMutasiApproveHandler(
        IOrderMutasiRepo orderMutasiRepo,
        ITglJamProvider? tglJamProvider = null,
        IRequestStokRefreshNotifier? refreshNotifier = null)
    {
        _orderMutasiRepo = orderMutasiRepo;
        _tglJamProvider = tglJamProvider;
        _refreshNotifier = refreshNotifier ?? new NullRequestStokRefreshNotifier();
    }

    public async Task Handle(OrderMutasiApproveCommand request, CancellationToken cancellationToken)
    {
        // GUARD
        Guard.Against.NullOrWhiteSpace(request.OrderMutasiId);
        Guard.Against.NullOrWhiteSpace(request.UserId);

        // BUILD
        var order = GetOrderMutasi(request);
        var now = _tglJamProvider?.Now ?? DateTime.Now;
        order.Approve(request.UserId, now);

        // PERSIST
        _orderMutasiRepo.SaveChanges(order);

        try
        {
            await _refreshNotifier.NotifyRefreshAsync(order.LayananOrder.LayananId, "OrderMutasiApprove", cancellationToken);
        }
        catch
        {
            // Best-effort notification after commit
        }
    }

    private OrderMutasiModel GetOrderMutasi(OrderMutasiApproveCommand key)
    {
        var maybe = _orderMutasiRepo.LoadEntity(key);
        if (!maybe.HasValue)
            throw new KeyNotFoundException($"OrderMutasi {key.OrderMutasiId} not found");
        
        return maybe.Value;
    }
}

