using Ardalis.GuardClauses;
using Bilreg.Application.InventoryContext.RequestStokFeature;
using Bilreg.Application.Shared.AuditLogFeature;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using Bilreg.Domain.InventoryContext.RequestStokFeature;
using Bilreg.Domain.Shared.AuditLogFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.InventoryContext.MutasiFeature.UseCases;

public record TerimaMutasiConfirmCommand(
    string MutasiBrgId,
    string LayananPenerimaId,
    string UserId,
    string Note = "") : IRequest<TerimaMutasiConfirmResponse>, IMutasiBrgKey;

public record TerimaMutasiConfirmResponse(
    string TerimaMutasiId,
    string State) : ITerimaMutasiKey;

public class TerimaMutasiConfirmHandler : IRequestHandler<TerimaMutasiConfirmCommand, TerimaMutasiConfirmResponse>
{
    private readonly IMutasiBrgRepo _mutasiBrgRepo;
    private readonly ITerimaMutasiRepo _terimaMutasiRepo;
    private readonly ITerimaMutasiMovementService _movementService;
    private readonly ISqlDatabase _sqlDatabase;
    private readonly IAuditRepo _auditRepo;
    private readonly ITglJamProvider? _tglJamProvider;
    private readonly IRequestStokRepo? _requestStokRepo;
    private readonly IRequestStokRefreshNotifier _refreshNotifier;

    public TerimaMutasiConfirmHandler(
        IMutasiBrgRepo mutasiBrgRepo,
        ITerimaMutasiRepo terimaMutasiRepo,
        ITerimaMutasiMovementService movementService,
        ISqlDatabase sqlDatabase,
        IAuditRepo auditRepo,
        ITglJamProvider? tglJamProvider = null,
        IRequestStokRepo? requestStokRepo = null,
        IRequestStokRefreshNotifier? refreshNotifier = null)
    {
        _mutasiBrgRepo = mutasiBrgRepo;
        _terimaMutasiRepo = terimaMutasiRepo;
        _movementService = movementService;
        _sqlDatabase = sqlDatabase;
        _auditRepo = auditRepo;
        _tglJamProvider = tglJamProvider;
        _requestStokRepo = requestStokRepo;
        _refreshNotifier = refreshNotifier ?? new NullRequestStokRefreshNotifier();
    }

    public async Task<TerimaMutasiConfirmResponse> Handle(TerimaMutasiConfirmCommand request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.MutasiBrgId, nameof(request.MutasiBrgId));
        Guard.Against.NullOrWhiteSpace(request.LayananPenerimaId, nameof(request.LayananPenerimaId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        TerimaMutasiConfirmResponse? response = null;
        AuditLog? auditLog = null;
        var layananTujuanId = request.LayananPenerimaId.Trim();

        _sqlDatabase.ExecuteTransaction((conn, trans) =>
        {
            var mutasiMaybe = _mutasiBrgRepo.LoadEntityForUpdate(request, conn, trans);
            if (!mutasiMaybe.HasValue)
                throw new KeyNotFoundException($"MutasiBrg with Id '{request.MutasiBrgId}' not found.");

            var mutasi = mutasiMaybe.Value;

            if (mutasi.State != MutasiBrgStateEnum.Dispatched)
                throw new InvalidOperationException($"Hanya dokumen berstatus Dispatched yang dapat diterima. Status saat ini: {mutasi.State}.");

            if (!string.Equals(mutasi.LayananTujuan.LayananId?.Trim(), request.LayananPenerimaId.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Unit penerima '{request.LayananPenerimaId}' tidak sesuai dengan unit tujuan mutasi '{mutasi.LayananTujuan.LayananId}'.");

            layananTujuanId = mutasi.LayananTujuan.LayananId?.Trim() ?? request.LayananPenerimaId.Trim();
            var snapshotJson = AuditLogSnapshotJson.Serialize(mutasi);
            var receiveDate = _tglJamProvider?.Now ?? DateTime.Now;

            var terimaItems = mutasi.ListItem
                .Select(item => TerimaMutasiItemModel.CreateConfirmed(
                    item.NoUrut,
                    item.Brg,
                    item.BatchNo,
                    item.ExpiredDate,
                    item.QtyKirim,
                    item.Satuan))
                .ToList();

            var terimaMutasi = TerimaMutasiModel.CreateConfirmed(
                mutasi.MutasiBrgId,
                mutasi.OrderMutasiId,
                mutasi.LayananAsal,
                mutasi.LayananTujuan,
                request.UserId,
                terimaItems,
                request.Note,
                receiveDate);

            _movementService.SettleReceivedStock(terimaMutasi, conn, trans);
            mutasi.MarkReceived(request.UserId, receiveDate);

            _terimaMutasiRepo.SaveChanges(terimaMutasi, conn, trans);
            _mutasiBrgRepo.SaveChanges(mutasi, conn, trans);

            UpdateOpenRequestStok(terimaMutasi, layananTujuanId, request.UserId, receiveDate, conn, trans);

            auditLog = AuditLog.Create(
                request.UserId.Trim(),
                receiveDate,
                actionType: "CONFIRM_TERIMA_MUTASI",
                entityName: nameof(TerimaMutasiModel),
                entityId: terimaMutasi.TerimaMutasiId,
                reason: string.IsNullOrWhiteSpace(request.Note) ? "Penerimaan mutasi penuh" : request.Note.Trim(),
                originalDataJson: snapshotJson,
                correlationId: mutasi.MutasiBrgId);

            response = new TerimaMutasiConfirmResponse(terimaMutasi.TerimaMutasiId, terimaMutasi.State.ToString());
        });

        if (auditLog is not null)
        {
            _auditRepo.SaveChanges(auditLog);
        }

        try
        {
            await _refreshNotifier.NotifyRefreshAsync(layananTujuanId, "TerimaMutasiConfirm", cancellationToken);
        }
        catch
        {
            // Best-effort notification after commit
        }

        return response!;
    }

    private void UpdateOpenRequestStok(
        TerimaMutasiModel terimaMutasi,
        string layananTujuanId,
        string userId,
        DateTime receiveDate,
        System.Data.IDbConnection conn,
        System.Data.IDbTransaction trans)
    {
        if (_requestStokRepo is null || string.IsNullOrWhiteSpace(layananTujuanId))
            return;

        var modelsToSave = new Dictionary<string, RequestStokModel>(StringComparer.OrdinalIgnoreCase);
        var noOpenRequestBrgIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in terimaMutasi.ListItem)
        {
            var brgId = item.Brg.BrgId?.Trim();
            if (string.IsNullOrWhiteSpace(brgId) || item.QtyTerima <= 0m || noOpenRequestBrgIds.Contains(brgId))
                continue;

            if (!modelsToSave.TryGetValue(brgId, out var reqStok))
            {
                var existing = _requestStokRepo.LoadByLayananBrgForUpdate(layananTujuanId, brgId, conn, trans);
                if (!existing.HasValue || existing.Value.IsClosed)
                {
                    noOpenRequestBrgIds.Add(brgId);
                    continue;
                }

                reqStok = existing.Value;
                modelsToSave[brgId] = reqStok;
            }

            reqStok.Receive(item.QtyTerima, userId, receiveDate);
        }

        foreach (var model in modelsToSave.Values)
        {
            _requestStokRepo.SaveChanges(model, conn, trans);
        }
    }
}
