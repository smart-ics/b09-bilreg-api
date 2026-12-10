using Ardalis.GuardClauses;
using Bilreg.Application.InventoryContext.MutasiFeature;
using Bilreg.Application.Shared.AuditLogFeature;
using Bilreg.Domain.InventoryContext.RequestStokFeature;
using Bilreg.Domain.Shared.AuditLogFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.InventoryContext.RequestStokFeature.UseCases;

public record RequestStokCloseCommand(
    string RequestStokId,
    string UserId,
    string Reason = ""
) : IRequest<RequestStokCloseResponse>, IRequestStokKey;

public record RequestStokCloseResponse(
    string RequestStokId,
    string LayananId,
    bool IsClosed
);

public class RequestStokCloseHandler
    : IRequestHandler<RequestStokCloseCommand, RequestStokCloseResponse>
{
    private readonly IRequestStokRepo _requestStokRepo;
    private readonly ISqlDatabase _sqlDatabase;
    private readonly ITglJamProvider _tglJamProvider;
    private readonly IRequestStokRefreshNotifier _refreshNotifier;
    private readonly IAuditRepo? _auditRepo;

    public RequestStokCloseHandler(
        IRequestStokRepo requestStokRepo,
        ISqlDatabase sqlDatabase,
        ITglJamProvider tglJamProvider,
        IRequestStokRefreshNotifier? refreshNotifier = null,
        IAuditRepo? auditRepo = null)
    {
        _requestStokRepo = requestStokRepo;
        _sqlDatabase = sqlDatabase;
        _tglJamProvider = tglJamProvider;
        _refreshNotifier = refreshNotifier ?? new NullRequestStokRefreshNotifier();
        _auditRepo = auditRepo;
    }

    public async Task<RequestStokCloseResponse> Handle(
        RequestStokCloseCommand request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.RequestStokId, nameof(request.RequestStokId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));
        Guard.Against.NullOrWhiteSpace(request.Reason, nameof(request.Reason));

        var trimmedReason = request.Reason.Trim();
        if (trimmedReason.Length < 5)
            throw new ArgumentException("Alasan penutupan minimal 5 karakter.", nameof(request.Reason));

        var requestStokId = request.RequestStokId.Trim();
        var userId = request.UserId.Trim();
        var now = _tglJamProvider.Now;

        RequestStokCloseResponse? response = null;
        AuditLog? auditLog = null;

        _sqlDatabase.ExecuteTransaction((conn, trans) =>
        {
            var maybe = _requestStokRepo.LoadEntityForUpdate(RequestStokModel.Key(requestStokId), conn, trans);
            if (!maybe.HasValue)
                throw new KeyNotFoundException($"RequestStokId '{requestStokId}' not found.");

            var model = maybe.Value;
            if (model.IsClosed)
                throw new InvalidOperationException($"RequestStokId '{requestStokId}' sudah ditutup.");

            var blockers = _requestStokRepo.ListInFlightBlockers(
                model.Layanan.LayananId, model.Brg.BrgId, conn, trans);
            if (blockers is not null && blockers.HasAny)
            {
                var parts = new List<string>();
                if (blockers.InTransitMutasiBrgIds.Count > 0)
                    parts.Add($"MutasiBrg in-transit ({string.Join(", ", blockers.InTransitMutasiBrgIds)})");
                if (blockers.ActiveOrderMutasiIds.Count > 0)
                    parts.Add($"OrderMutasi aktif ({string.Join(", ", blockers.ActiveOrderMutasiIds)})");

                throw new InvalidOperationException(
                    $"Tidak dapat menutup RequestStok '{requestStokId}' karena masih ada transaksi berjalan: {string.Join("; ", parts)}. Selesaikan atau batalkan transaksi tersebut terlebih dahulu.");
            }

            var snapshotJson = AuditLogSnapshotJson.Serialize(model);
            model.Close(userId, now);
            _requestStokRepo.SaveChanges(model, conn, trans);

            auditLog = AuditLog.Create(
                userId,
                now,
                actionType: "CLOSE_REQUEST_STOK",
                entityName: nameof(RequestStokModel),
                entityId: model.RequestStokId,
                reason: trimmedReason,
                originalDataJson: snapshotJson,
                correlationId: $"{model.Layanan.LayananId}:{model.Brg.BrgId}");

            response = new RequestStokCloseResponse(model.RequestStokId, model.Layanan.LayananId, model.IsClosed);
        });

        if (auditLog is not null)
            _auditRepo?.SaveChanges(auditLog);

        try
        {
            await _refreshNotifier.NotifyRefreshAsync(response!.LayananId, "Close", cancellationToken);
        }
        catch
        {
            // Best-effort notification after commit
        }

        return response!;
    }
}
