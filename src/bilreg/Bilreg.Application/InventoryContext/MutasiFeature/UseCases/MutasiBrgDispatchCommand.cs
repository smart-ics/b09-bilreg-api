using Ardalis.GuardClauses;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.InventoryContext.MutasiFeature.UseCases;

public record MutasiBrgDispatchCommand(string MutasiBrgId, string UserId) : IRequest, IMutasiBrgKey;

public class MutasiBrgDispatchHandler : IRequestHandler<MutasiBrgDispatchCommand>
{
    private readonly IMutasiBrgRepo _mutasiBrgRepo;
    private readonly IMutasiBrgMovementService _movementService;
    private readonly ISqlDatabase _sqlDatabase;
    private readonly IOrderMutasiRepo? _orderMutasiRepo;
    private readonly ITglJamProvider? _tglJamProvider;

    public MutasiBrgDispatchHandler(
        IMutasiBrgRepo mutasiBrgRepo,
        IMutasiBrgMovementService movementService,
        ISqlDatabase sqlDatabase,
        IOrderMutasiRepo? orderMutasiRepo = null,
        ITglJamProvider? tglJamProvider = null)
    {
        _mutasiBrgRepo = mutasiBrgRepo;
        _movementService = movementService;
        _sqlDatabase = sqlDatabase;
        _orderMutasiRepo = orderMutasiRepo;
        _tglJamProvider = tglJamProvider;
    }

    public MutasiBrgDispatchHandler(
        IMutasiBrgRepo mutasiBrgRepo,
        IMutasiBrgMovementService movementService,
        ISqlDatabase sqlDatabase,
        ITglJamProvider tglJamProvider,
        IOrderMutasiRepo? orderMutasiRepo = null)
        : this(mutasiBrgRepo, movementService, sqlDatabase, orderMutasiRepo, tglJamProvider)
    {
    }

    public Task Handle(MutasiBrgDispatchCommand request, CancellationToken cancellationToken)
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

        // 4. Atomic transaction
        var now = _tglJamProvider?.Now ?? DateTime.Now;
        _sqlDatabase.ExecuteTransaction((conn, trans) =>
        {
            mutasi.Dispatch(request.UserId, now);
            _movementService.DeductStock(mutasi, conn, trans);

            if (!string.IsNullOrWhiteSpace(mutasi.OrderMutasiId) && mutasi.OrderMutasiId != "-" && _orderMutasiRepo is not null)
            {
                var orderKey = OrderMutasiModel.Key(mutasi.OrderMutasiId);
                var orderMaybe = _orderMutasiRepo.LoadEntity(orderKey);
                if (!orderMaybe.HasValue)
                    throw new KeyNotFoundException($"OrderMutasi '{mutasi.OrderMutasiId}' not found.");

                var orderMutasi = orderMaybe.Value;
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

                var groupedByBrg = mutasi.ListItem
                    .GroupBy(x => x.Brg.BrgId, StringComparer.OrdinalIgnoreCase);
                foreach (var group in groupedByBrg)
                {
                    var totalQtyKirim = group.Sum(x => x.QtyKirim);
                    orderMutasi.RecordFulfillment(new BrgKey(group.Key), totalQtyKirim, request.UserId, now);
                }

                _orderMutasiRepo.SaveChanges(orderMutasi, conn, trans);
            }

            _mutasiBrgRepo.SaveChanges(mutasi);
        });

        return Task.CompletedTask;
    }
}
