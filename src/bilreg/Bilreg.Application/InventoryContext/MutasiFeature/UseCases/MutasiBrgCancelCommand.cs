using System.Text.Json.Serialization;
using Ardalis.GuardClauses;
using Bilreg.Application.InventoryContext.RequestStokFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature.UseCases;
using Bilreg.Application.Shared.AuditLogFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using Bilreg.Domain.Shared.AuditLogFeature;
using MediatR;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.InventoryContext.MutasiFeature.UseCases;

[method: JsonConstructor]
public record MutasiBrgCancelCommand(string MutasiBrgId, string UserId, string Reason) : IRequest, IMutasiBrgKey
{
    [Obsolete("Use constructor with Reason")]
    public MutasiBrgCancelCommand(string mutasiBrgId, string userId)
        : this(mutasiBrgId, userId, string.Empty)
    {
    }
}

public class MutasiBrgCancelHandler : IRequestHandler<MutasiBrgCancelCommand>
{
    private readonly IMutasiBrgRepo _mutasiBrgRepo;
    private readonly IMediator _mediator;
    private readonly IAuditRepo _auditRepo;
    private readonly IOrderMutasiRepo? _orderMutasiRepo;
    private readonly ITglJamProvider? _tglJamProvider;
    private readonly IRequestStokRefreshNotifier _refreshNotifier;

    public MutasiBrgCancelHandler(
        IMutasiBrgRepo mutasiBrgRepo,
        IMediator mediator,
        IAuditRepo auditRepo,
        IOrderMutasiRepo? orderMutasiRepo = null,
        ITglJamProvider? tglJamProvider = null,
        IRequestStokRefreshNotifier? refreshNotifier = null)
    {
        _mutasiBrgRepo = mutasiBrgRepo;
        _mediator = mediator;
        _auditRepo = auditRepo;
        _orderMutasiRepo = orderMutasiRepo;
        _tglJamProvider = tglJamProvider;
        _refreshNotifier = refreshNotifier ?? new NullRequestStokRefreshNotifier();
    }

    [Obsolete("Use constructor with IAuditRepo and ITglJamProvider")]
    public MutasiBrgCancelHandler(
        IMutasiBrgRepo mutasiBrgRepo,
        IMediator mediator,
        IOrderMutasiRepo? orderMutasiRepo = null)
        : this(mutasiBrgRepo, mediator, null!, orderMutasiRepo, null)
    {
    }

    public async Task Handle(MutasiBrgCancelCommand request, CancellationToken cancellationToken)
    {
        // 1. Guard input
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.MutasiBrgId, nameof(request.MutasiBrgId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));
        Guard.Against.NullOrWhiteSpace(request.Reason, nameof(request.Reason), "Alasan pembatalan tidak boleh kosong");
        if (request.Reason.Trim().Length < 5)
            throw new ArgumentException("Alasan pembatalan minimal 5 karakter", nameof(request.Reason));

        // 2. Load MutasiBrgModel
        var maybe = _mutasiBrgRepo.LoadEntity(request);
        if (!maybe.HasValue)
            throw new KeyNotFoundException($"MutasiBrg with Id '{request.MutasiBrgId}' not found.");

        var mutasi = maybe.Value;

        // 3. Validate state
        if (mutasi.State != MutasiBrgStateEnum.Dispatched)
            throw new InvalidOperationException($"Pembatalan hanya diizinkan jika status Dispatched. Status saat ini: {mutasi.State}");

        // 4. Snapshot before state changes
        var snapshotJson = AuditLogSnapshotJson.Serialize(mutasi);

        // 5. Atomic transaction via ambient TransactionScope
        var now = _tglJamProvider?.Now ?? DateTime.Now;
        using var trans = TransHelper.NewScope();

        mutasi.Cancel(request.Reason, request.UserId, now);

        foreach (var item in mutasi.ListItem)
        {
            var resolvedEd = MutasiStockTransferHelper.ResolveExpiredDate(item.ExpiredDate, item.Brg.BrgId);
            var voidResult = await _mediator.Send(new PostStockTransferVoidConsequenceCommand(
                BrgId: item.Brg.BrgId,
                SourceLayananId: mutasi.LayananAsal.LayananId,
                DestLayananId: InventoryLocationIds.LogisticsTransitLayananId,
                TrsReffId: mutasi.MutasiBrgId,
                ExpectedQty: item.QtyKirim,
                TglMutasi: now,
                UserId: request.UserId,
                NoBatch: item.BatchNo,
                TglEd: resolvedEd,
                StrictBatchFilter: true), cancellationToken);

            if (voidResult.Outcome is not (PostStockTransferVoidOutcomeEnum.Success or PostStockTransferVoidOutcomeEnum.Idempotent))
            {
                throw new InvalidOperationException(
                    $"Gagal membatalkan transfer stok barang '{item.Brg.BrgId}' (Batch: '{item.BatchNo}') untuk mutasi '{mutasi.MutasiBrgId}'. Outcome: {voidResult.Outcome}, Shortfall: {voidResult.ShortfallQty}, Reason: {voidResult.InconsistencyReason}");
            }
        }

        if (!string.IsNullOrWhiteSpace(mutasi.OrderMutasiId) && mutasi.OrderMutasiId != "-" && _orderMutasiRepo is not null)
        {
            var orderKey = OrderMutasiModel.Key(mutasi.OrderMutasiId);
            var orderMaybe = _orderMutasiRepo.LoadEntity(orderKey);
            if (orderMaybe.HasValue)
            {
                var orderMutasi = orderMaybe.Value;
                if (orderMutasi.State is OrderMutasiStateEnum.Completed or OrderMutasiStateEnum.PartiallyFulfilled)
                {
                    if (orderMutasi.ListItem.Any(x => x.QtyTerpenuhi > 0m))
                    {
                        var groupedByBrg = mutasi.ListItem
                            .GroupBy(x => x.Brg.BrgId, StringComparer.OrdinalIgnoreCase);
                        foreach (var group in groupedByBrg)
                        {
                            var totalQtyKirim = group.Sum(x => x.QtyKirim);
                            orderMutasi.RevertFulfillment(new BrgKey(group.Key), totalQtyKirim, request.UserId, now);
                        }
                    }
                    else if (orderMutasi.State == OrderMutasiStateEnum.Completed)
                    {
                        orderMutasi.Reopen();
                    }

                    _orderMutasiRepo.SaveChanges(orderMutasi);
                }
            }
        }

        _mutasiBrgRepo.SaveChanges(mutasi);

        var auditLog = AuditLog.Create(
            request.UserId,
            now,
            actionType: "VOID",
            entityName: nameof(MutasiBrgModel),
            entityId: mutasi.MutasiBrgId,
            reason: request.Reason.Trim(),
            originalDataJson: snapshotJson,
            correlationId: mutasi.OrderMutasiId);
        _auditRepo?.SaveChanges(auditLog);

        trans.Complete();

        try
        {
            await _refreshNotifier.NotifyRefreshAsync(mutasi.LayananTujuan.LayananId, "MutasiBrgCancel", cancellationToken);
        }
        catch
        {
            // Best-effort notification after commit
        }
    }
}
