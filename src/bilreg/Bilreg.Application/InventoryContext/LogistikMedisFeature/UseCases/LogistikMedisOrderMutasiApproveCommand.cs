using Ardalis.GuardClauses;
using Bilreg.Application.InventoryContext.MutasiFeature;
using Bilreg.Application.InventoryContext.RequestStokFeature;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.InventoryContext.LogistikMedisFeature.UseCases;

public record LogistikMedisOrderMutasiApproveCommand(
    string OrderMutasiId,
    string UserId,
    IReadOnlyList<LogistikMedisOrderMutasiApproveItemRequest>? Items = null
) : IRequest<LogistikMedisOrderMutasiApproveResponse>;

public record LogistikMedisOrderMutasiApproveItemRequest(
    string BrgId,
    decimal Qty
);

public record LogistikMedisOrderMutasiApproveResponse(
    string OrderMutasiId,
    string State,
    int TotalItem,
    decimal TotalQty
);

public class LogistikMedisOrderMutasiApproveHandler
    : IRequestHandler<LogistikMedisOrderMutasiApproveCommand, LogistikMedisOrderMutasiApproveResponse>
{
    private readonly IOrderMutasiRepo _orderMutasiRepo;
    private readonly ISqlDatabase? _sqlDatabase;
    private readonly ITglJamProvider? _tglJamProvider;
    private readonly IRequestStokRefreshNotifier _refreshNotifier;

    public LogistikMedisOrderMutasiApproveHandler(
        IOrderMutasiRepo orderMutasiRepo,
        ISqlDatabase? sqlDatabase = null,
        ITglJamProvider? tglJamProvider = null,
        IRequestStokRefreshNotifier? refreshNotifier = null)
    {
        _orderMutasiRepo = orderMutasiRepo;
        _sqlDatabase = sqlDatabase;
        _tglJamProvider = tglJamProvider;
        _refreshNotifier = refreshNotifier ?? new NullRequestStokRefreshNotifier();
    }

    public async Task<LogistikMedisOrderMutasiApproveResponse> Handle(
        LogistikMedisOrderMutasiApproveCommand request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.OrderMutasiId, nameof(request.OrderMutasiId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        var orderMutasiId = request.OrderMutasiId.Trim();
        var userId = request.UserId.Trim();

        var maybeOrder = _orderMutasiRepo.LoadEntity(OrderMutasiModel.Key(orderMutasiId));
        if (!maybeOrder.HasValue)
            throw new KeyNotFoundException($"OrderMutasi '{orderMutasiId}' tidak ditemukan.");

        var order = maybeOrder.Value;
        var now = _tglJamProvider?.Now ?? DateTime.Now;

        if (request.Items is not null)
        {
            var requestedItems = request.Items
                .Where(x => x is not null)
                .Select(x => new LogistikMedisOrderMutasiApproveItemRequest(x.BrgId?.Trim() ?? string.Empty, x.Qty))
                .ToList();

            if (requestedItems.Count == 0)
                throw new InvalidOperationException("Order Mutasi yang disetujui harus memiliki minimal 1 item.");

            var seenBrgIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in requestedItems)
            {
                Guard.Against.NullOrWhiteSpace(item.BrgId, nameof(item.BrgId));
                if (item.Qty <= 0m)
                    throw new ArgumentException($"Qty untuk barang '{item.BrgId}' harus lebih dari 0.", nameof(request.Items));
                if (!seenBrgIds.Add(item.BrgId))
                    throw new ArgumentException($"Barang '{item.BrgId}' terduplikasi dalam daftar persetujuan.", nameof(request.Items));

                var existsInOrder = order.ListItem.Any(x =>
                    string.Equals(x.Brg.BrgId, item.BrgId, StringComparison.OrdinalIgnoreCase));
                if (!existsInOrder)
                    throw new ArgumentException($"Barang '{item.BrgId}' tidak ditemukan pada Order Mutasi.", nameof(request.Items));
            }

            var itemsToRemove = order.ListItem
                .Where(x => !seenBrgIds.Contains(x.Brg.BrgId))
                .Select(x => x.Brg)
                .ToList();

            foreach (var brg in itemsToRemove)
            {
                order.RemoveItem(brg, userId, now);
            }

            foreach (var reqItem in requestedItems)
            {
                var existing = order.ListItem.First(x =>
                    string.Equals(x.Brg.BrgId, reqItem.BrgId, StringComparison.OrdinalIgnoreCase));
                if (existing.Qty != reqItem.Qty)
                {
                    order.SetItemQty(existing.Brg, reqItem.Qty, userId, trxDate: now);
                }
            }
        }

        order.Approve(userId, now);

        if (_sqlDatabase is not null)
        {
            _sqlDatabase.ExecuteTransaction((conn, trans) =>
            {
                _orderMutasiRepo.SaveChanges(order, conn, trans);
            });
        }
        else
        {
            _orderMutasiRepo.SaveChanges(order);
        }

        try
        {
            await _refreshNotifier.NotifyRefreshAsync(order.LayananOrder.LayananId, "OrderMutasiApprove", cancellationToken);
        }
        catch
        {
            // Best-effort notification after commit
        }

        return new LogistikMedisOrderMutasiApproveResponse(
            OrderMutasiId: order.OrderMutasiId,
            State: order.State.ToString(),
            TotalItem: order.ListItem.Count,
            TotalQty: order.ListItem.Sum(x => x.Qty));
    }
}
