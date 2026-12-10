using System.Globalization;
using Ardalis.GuardClauses;
using Bilreg.Application.InventoryContext.RequestStokFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature.UseCases;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using Bilreg.Domain.InventoryContext.StockLedgerFeature;
using MediatR;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.InventoryContext.MutasiFeature.UseCases;

public record MutasiBrgDispatchCommand(string MutasiBrgId, string UserId) : IRequest, IMutasiBrgKey;

public class MutasiBrgDispatchHandler : IRequestHandler<MutasiBrgDispatchCommand>
{
    private readonly IMutasiBrgRepo _mutasiBrgRepo;
    private readonly IMediator _mediator;
    private readonly IOrderMutasiRepo? _orderMutasiRepo;
    private readonly ITglJamProvider? _tglJamProvider;
    private readonly IRequestStokRefreshNotifier _refreshNotifier;

    public MutasiBrgDispatchHandler(
        IMutasiBrgRepo mutasiBrgRepo,
        IMediator mediator,
        IOrderMutasiRepo? orderMutasiRepo = null,
        ITglJamProvider? tglJamProvider = null,
        IRequestStokRefreshNotifier? refreshNotifier = null)
    {
        _mutasiBrgRepo = mutasiBrgRepo;
        _mediator = mediator;
        _orderMutasiRepo = orderMutasiRepo;
        _tglJamProvider = tglJamProvider;
        _refreshNotifier = refreshNotifier ?? new NullRequestStokRefreshNotifier();
    }

    public async Task Handle(MutasiBrgDispatchCommand request, CancellationToken cancellationToken)
    {
        // 1. Guard input
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.MutasiBrgId, nameof(request.MutasiBrgId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        // 2. Load MutasiBrgModel
        var maybe = _mutasiBrgRepo.LoadEntity(request);
        if (!maybe.HasValue)
            throw new KeyNotFoundException($"MutasiBrg with Id '{request.MutasiBrgId}' not found.");

        var mutasi = maybe.Value;

        // 3. Validate state & items
        if (mutasi.State != MutasiBrgStateEnum.Draft)
            throw new InvalidOperationException($"Hanya dokumen berstatus Draft yang dapat di-dispatch. Status saat ini: {mutasi.State}.");

        if (mutasi.ListItem.Count == 0)
            throw new InvalidOperationException("Mutasi barang harus memiliki minimal 1 item untuk di-dispatch.");

        // Validate linked OrderMutasi status & units BEFORE posting stock transfer to TRANS
        MutasiStockTransferHelper.ValidateOrderMutasiIfLinked(_orderMutasiRepo, mutasi);

        // 4. Atomic transaction via ambient TransactionScope
        var now = _tglJamProvider?.Now ?? DateTime.Now;
        using var trans = TransHelper.NewScope();

        mutasi.Dispatch(request.UserId, now);

        await MutasiStockTransferHelper.DispatchItemsToTransitAsync(
            _mediator,
            mutasi,
            request.UserId,
            now,
            cancellationToken);

        MutasiStockTransferHelper.RecordOrderMutasiFulfillmentIfLinked(
            _orderMutasiRepo,
            mutasi,
            request.UserId,
            now);

        _mutasiBrgRepo.SaveChanges(mutasi);
        trans.Complete();

        try
        {
            await _refreshNotifier.NotifyRefreshAsync(mutasi.LayananTujuan.LayananId, "MutasiBrgDispatch", cancellationToken);
        }
        catch
        {
            // Best-effort notification after commit
        }
    }
}

internal static class MutasiStockTransferHelper
{
    public static DateTime ResolveExpiredDate(string? expiredDate, string brgId)
    {
        if (string.IsNullOrWhiteSpace(expiredDate))
            return StockLedgerSentinel.EmptyDate;

        if (DateTime.TryParse(expiredDate.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return parsed.Date;

        throw new InvalidOperationException($"Format ExpiredDate '{expiredDate}' tidak valid untuk barang '{brgId}'.");
    }

    public static async Task DispatchItemsToTransitAsync(
        IMediator mediator,
        MutasiBrgModel mutasi,
        string userId,
        DateTime now,
        CancellationToken cancellationToken)
    {
        foreach (var item in mutasi.ListItem)
        {
            var resolvedEd = ResolveExpiredDate(item.ExpiredDate, item.Brg.BrgId);
            var transferResult = await mediator.Send(new PostStockTransferConsequenceCommand(
                BrgId: item.Brg.BrgId,
                Qty: item.QtyKirim,
                SourceLayananId: mutasi.LayananAsal.LayananId,
                DestLayananId: InventoryLocationIds.LogisticsTransitLayananId,
                TrsReffId: mutasi.MutasiBrgId,
                TglMutasi: now,
                UserId: userId,
                TglEd: resolvedEd,
                NoBatch: item.BatchNo,
                StrictBatchFilter: true), cancellationToken);

            if (transferResult.Outcome is not (PostStockTransferOutcomeEnum.Success or PostStockTransferOutcomeEnum.Idempotent))
            {
                throw new InvalidOperationException(
                    $"Stok tidak mencukupi atau gagal memindahkan barang '{item.Brg.BrgId}' (Batch: '{item.BatchNo}') di unit '{mutasi.LayananAsal.LayananId}'. Outcome: {transferResult.Outcome}, Shortfall: {transferResult.ShortfallQty}, Reason: {transferResult.InconsistencyReason}");
            }
        }
    }

    public static void ValidateOrderMutasiIfLinked(
        IOrderMutasiRepo? orderMutasiRepo,
        MutasiBrgModel mutasi)
    {
        if (string.IsNullOrWhiteSpace(mutasi.OrderMutasiId) || mutasi.OrderMutasiId == "-" || orderMutasiRepo is null)
            return;

        var orderKey = OrderMutasiModel.Key(mutasi.OrderMutasiId);
        var orderMaybe = orderMutasiRepo.LoadEntity(orderKey);
        if (!orderMaybe.HasValue)
            throw new KeyNotFoundException($"OrderMutasi '{mutasi.OrderMutasiId}' not found.");

        ValidateOrderMutasiForDispatch(orderMaybe.Value, mutasi);
    }

    private static void ValidateOrderMutasiForDispatch(OrderMutasiModel orderMutasi, MutasiBrgModel mutasi)
    {
        if (orderMutasi.State is not (OrderMutasiStateEnum.Approved or OrderMutasiStateEnum.PartiallyFulfilled))
            throw new InvalidOperationException(
                $"OrderMutasi '{mutasi.OrderMutasiId}' harus berstatus Approved atau PartiallyFulfilled (Status saat ini: {orderMutasi.State}).");

        if (!string.IsNullOrWhiteSpace(orderMutasi.LayananTujuan.LayananId) && orderMutasi.LayananTujuan.LayananId != "-"
            && !orderMutasi.LayananTujuan.LayananId.Equals(mutasi.LayananAsal.LayananId, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"LayananAsal '{mutasi.LayananAsal.LayananId}' tidak sesuai dengan LayananTujuan OrderMutasi '{orderMutasi.LayananTujuan.LayananId}'.");
        }

        if (!string.IsNullOrWhiteSpace(orderMutasi.LayananOrder.LayananId) && orderMutasi.LayananOrder.LayananId != "-"
            && !orderMutasi.LayananOrder.LayananId.Equals(mutasi.LayananTujuan.LayananId, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"LayananTujuan '{mutasi.LayananTujuan.LayananId}' tidak sesuai dengan LayananOrder OrderMutasi '{orderMutasi.LayananOrder.LayananId}'.");
        }
    }

    public static void RecordOrderMutasiFulfillmentIfLinked(
        IOrderMutasiRepo? orderMutasiRepo,
        MutasiBrgModel mutasi,
        string userId,
        DateTime now)
    {
        if (string.IsNullOrWhiteSpace(mutasi.OrderMutasiId) || mutasi.OrderMutasiId == "-" || orderMutasiRepo is null)
            return;

        var orderKey = OrderMutasiModel.Key(mutasi.OrderMutasiId);
        var orderMaybe = orderMutasiRepo.LoadEntity(orderKey);
        if (!orderMaybe.HasValue)
            throw new KeyNotFoundException($"OrderMutasi '{mutasi.OrderMutasiId}' not found.");

        var orderMutasi = orderMaybe.Value;
        ValidateOrderMutasiForDispatch(orderMutasi, mutasi);

        var groupedByBrg = mutasi.ListItem
            .GroupBy(x => x.Brg.BrgId, StringComparer.OrdinalIgnoreCase);
        foreach (var group in groupedByBrg)
        {
            var totalQtyKirim = group.Sum(x => x.QtyKirim);
            orderMutasi.RecordFulfillment(new BrgKey(group.Key), totalQtyKirim, userId, now);
        }

        orderMutasiRepo.SaveChanges(orderMutasi);
    }
}
