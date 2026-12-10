using Ardalis.GuardClauses;
using Bilreg.Application.InventoryContext.RequestStokFeature;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.InventoryContext.MutasiFeature.UseCases;

public record OrderMutasiForceCloseCommand(
    string OrderMutasiId,
    string Reason,
    string UserId,
    string? ActingLayananId = null) : IRequest, IOrderMutasiKey;

public class OrderMutasiForceCloseHandler : IRequestHandler<OrderMutasiForceCloseCommand>
{
    private readonly IOrderMutasiRepo _orderMutasiRepo;
    private readonly ITglJamProvider? _tglJamProvider;
    private readonly IRequestStokRefreshNotifier _refreshNotifier;

    public OrderMutasiForceCloseHandler(
        IOrderMutasiRepo orderMutasiRepo,
        ITglJamProvider? tglJamProvider = null,
        IRequestStokRefreshNotifier? refreshNotifier = null)
    {
        _orderMutasiRepo = orderMutasiRepo;
        _tglJamProvider = tglJamProvider;
        _refreshNotifier = refreshNotifier ?? new NullRequestStokRefreshNotifier();
    }

    public async Task Handle(OrderMutasiForceCloseCommand request, CancellationToken cancellationToken)
    {
        // GUARD
        Guard.Against.NullOrWhiteSpace(request.OrderMutasiId);
        Guard.Against.NullOrWhiteSpace(request.Reason);
        Guard.Against.NullOrWhiteSpace(request.UserId);

        // BUILD
        var order = GetOrderMutasi(request);
        if (!string.IsNullOrWhiteSpace(request.ActingLayananId))
        {
            var actingId = request.ActingLayananId.Trim();
            if (!string.Equals(order.LayananTujuan.LayananId, actingId, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(order.LayananOrder.LayananId, actingId, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Unit layanan '{actingId}' tidak berwenang menutup paksa OrderMutasi '{order.OrderMutasiId}'.");
            }
        }
        var now = _tglJamProvider?.Now ?? DateTime.Now;
        order.ForceClose(request.Reason, request.UserId, now);

        // PERSIST
        _orderMutasiRepo.SaveChanges(order);

        try
        {
            await _refreshNotifier.NotifyRefreshAsync(order.LayananOrder.LayananId, "OrderMutasiForceClose", cancellationToken);
        }
        catch
        {
            // Best-effort notification after commit
        }
    }

    private OrderMutasiModel GetOrderMutasi(OrderMutasiForceCloseCommand key)
    {
        var maybe = _orderMutasiRepo.LoadEntity(key);
        if (!maybe.HasValue)
            throw new KeyNotFoundException($"OrderMutasi {key.OrderMutasiId} not found");

        return maybe.Value;
    }
}
