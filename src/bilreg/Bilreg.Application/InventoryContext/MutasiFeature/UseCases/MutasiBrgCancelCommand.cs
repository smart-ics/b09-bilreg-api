using System.Text.Json.Serialization;
using Ardalis.GuardClauses;
using Bilreg.Application.Shared.AuditLogFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using Bilreg.Domain.Shared.AuditLogFeature;
using MediatR;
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
    private readonly IMutasiBrgMovementService _movementService;
    private readonly ISqlDatabase _sqlDatabase;
    private readonly IAuditRepo _auditRepo;
    private readonly IOrderMutasiRepo? _orderMutasiRepo;
    private readonly ITglJamProvider? _tglJamProvider;

    public MutasiBrgCancelHandler(
        IMutasiBrgRepo mutasiBrgRepo,
        IMutasiBrgMovementService movementService,
        ISqlDatabase sqlDatabase,
        IAuditRepo auditRepo,
        IOrderMutasiRepo? orderMutasiRepo = null,
        ITglJamProvider? tglJamProvider = null)
    {
        _mutasiBrgRepo = mutasiBrgRepo;
        _movementService = movementService;
        _sqlDatabase = sqlDatabase;
        _auditRepo = auditRepo;
        _orderMutasiRepo = orderMutasiRepo;
        _tglJamProvider = tglJamProvider;
    }

    public MutasiBrgCancelHandler(
        IMutasiBrgRepo mutasiBrgRepo,
        IMutasiBrgMovementService movementService,
        ISqlDatabase sqlDatabase,
        IAuditRepo auditRepo,
        ITglJamProvider tglJamProvider,
        IOrderMutasiRepo? orderMutasiRepo = null)
        : this(mutasiBrgRepo, movementService, sqlDatabase, auditRepo, orderMutasiRepo, tglJamProvider)
    {
    }

    [Obsolete("Use constructor with IAuditRepo and ITglJamProvider")]
    public MutasiBrgCancelHandler(
        IMutasiBrgRepo mutasiBrgRepo,
        IMutasiBrgMovementService movementService,
        ISqlDatabase sqlDatabase,
        IOrderMutasiRepo? orderMutasiRepo = null)
        : this(mutasiBrgRepo, movementService, sqlDatabase, null!, orderMutasiRepo, null)
    {
    }

    public Task Handle(MutasiBrgCancelCommand request, CancellationToken cancellationToken)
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

        // 4. Load OrderMutasi before opening transaction (if applicable)
        OrderMutasiModel? orderMutasi = null;
        if (!string.IsNullOrWhiteSpace(mutasi.OrderMutasiId) && mutasi.OrderMutasiId != "-" && _orderMutasiRepo is not null)
        {
            var orderKey = OrderMutasiModel.Key(mutasi.OrderMutasiId);
            var orderMaybe = _orderMutasiRepo.LoadEntity(orderKey);
            if (orderMaybe.HasValue)
                orderMutasi = orderMaybe.Value;
        }

        // 5. Snapshot before state changes
        var snapshotJson = AuditLogSnapshotJson.Serialize(mutasi);

        // 6. Atomic transaction
        var now = _tglJamProvider?.Now ?? DateTime.Now;
        _sqlDatabase.ExecuteTransaction((conn, trans) =>
        {
            mutasi.Cancel(request.Reason, request.UserId, now);
            _movementService.RestoreStock(mutasi, conn, trans);

            if (orderMutasi is not null)
            {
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

                    _orderMutasiRepo!.SaveChanges(orderMutasi, conn, trans);
                }
            }

            _mutasiBrgRepo.SaveChanges(mutasi, conn, trans);
        });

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

        return Task.CompletedTask;
    }
}
