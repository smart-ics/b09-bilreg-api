using Ardalis.GuardClauses;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.InventoryContext.MutasiFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext.RequestStokFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.InventoryContext.RequestStokFeature.UseCases;

public record RequestStokSubmitBatchCommand(
    string LayananId,
    string UserId,
    IReadOnlyList<RequestStokSubmitItemRequest>? ListItem = null,
    string? Priority = null
) : IRequest<RequestStokSubmitBatchResponse>;

public record RequestStokSubmitItemRequest(
    string BrgId,
    decimal Qty,
    string SatuanId
);

public record RequestStokSubmitBatchResponse(
    string LayananId,
    IReadOnlyList<string> RequestStokIds
);

public class RequestStokSubmitBatchHandler
    : IRequestHandler<RequestStokSubmitBatchCommand, RequestStokSubmitBatchResponse>
{
    private readonly IRequestStokRepo _requestStokRepo;
    private readonly ILayananRepo _layananRepo;
    private readonly IBrgRepo _brgRepo;
    private readonly ISatuanRepo _satuanRepo;
    private readonly ISqlDatabase _sqlDatabase;
    private readonly ITglJamProvider _tglJamProvider;
    private readonly IRequestStokRefreshNotifier _refreshNotifier;

    public RequestStokSubmitBatchHandler(
        IRequestStokRepo requestStokRepo,
        ILayananRepo layananRepo,
        IBrgRepo brgRepo,
        ISatuanRepo satuanRepo,
        ISqlDatabase sqlDatabase,
        ITglJamProvider tglJamProvider,
        IRequestStokRefreshNotifier? refreshNotifier = null)
    {
        _requestStokRepo = requestStokRepo;
        _layananRepo = layananRepo;
        _brgRepo = brgRepo;
        _satuanRepo = satuanRepo;
        _sqlDatabase = sqlDatabase;
        _tglJamProvider = tglJamProvider;
        _refreshNotifier = refreshNotifier ?? new NullRequestStokRefreshNotifier();
    }

    public async Task<RequestStokSubmitBatchResponse> Handle(
        RequestStokSubmitBatchCommand request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.LayananId, nameof(request.LayananId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        var layananId = request.LayananId.Trim();
        var userId = request.UserId.Trim();
        var priority = ParsePriority(request.Priority);

        var items = (request.ListItem ?? [])
            .Where(x => x is not null)
            .ToList();
        if (items.Count == 0)
            throw new ArgumentException("Permintaan stok harus memiliki minimal 1 item.", nameof(request.ListItem));

        foreach (var item in items)
        {
            Guard.Against.NullOrWhiteSpace(item.BrgId, nameof(item.BrgId));
            Guard.Against.NullOrWhiteSpace(item.SatuanId, nameof(item.SatuanId));
            if (item.Qty <= 0m)
                throw new ArgumentException($"Qty untuk barang '{item.BrgId}' harus lebih dari 0.", nameof(item.Qty));
        }

        var layanan = GetLayanan(layananId);
        var resolvedItems = new List<(IBrg Brg, SatuanType Satuan, decimal Qty)>(items.Count);
        foreach (var item in items)
        {
            var brg = GetActiveBrg(item.BrgId.Trim());
            var satuan = GetSatuan(item.SatuanId.Trim());
            resolvedItems.Add((brg, satuan, item.Qty));
        }

        var now = _tglJamProvider.Now;
        var savedIds = new List<string>();

        _sqlDatabase.ExecuteTransaction((conn, trans) =>
        {
            var modelsByBrg = new Dictionary<string, RequestStokModel>(StringComparer.OrdinalIgnoreCase);

            foreach (var (brg, satuan, qty) in resolvedItems)
            {
                if (!modelsByBrg.TryGetValue(brg.BrgId, out var model))
                {
                    var existing = _requestStokRepo.LoadByLayananBrgForUpdate(layananId, brg.BrgId, conn, trans);
                    if (existing.HasValue)
                    {
                        model = existing.Value;
                        model.AddRequest(qty, priority, userId, now);
                    }
                    else
                    {
                        model = RequestStokModel.Create(brg, layanan, qty, satuan, userId, now, priority);
                    }

                    modelsByBrg[brg.BrgId] = model;
                }
                else
                {
                    model.AddRequest(qty, priority, userId, now);
                }
            }

            foreach (var model in modelsByBrg.Values)
            {
                _requestStokRepo.SaveChanges(model, conn, trans);
                savedIds.Add(model.RequestStokId);
            }
        });

        try
        {
            await _refreshNotifier.NotifyRefreshAsync(layananId, "SubmitBatch", cancellationToken);
        }
        catch
        {
            // Best-effort notification after commit
        }

        return new RequestStokSubmitBatchResponse(layananId, savedIds);
    }

    private static RequestStokPriorityEnum ParsePriority(string? rawPriority)
    {
        if (string.IsNullOrWhiteSpace(rawPriority))
            return RequestStokPriorityEnum.Cito;

        var trimmed = rawPriority.Trim();
        if (string.Equals(trimmed, nameof(RequestStokPriorityEnum.Cito), StringComparison.OrdinalIgnoreCase))
            return RequestStokPriorityEnum.Cito;
        if (string.Equals(trimmed, nameof(RequestStokPriorityEnum.Rutin), StringComparison.OrdinalIgnoreCase))
            return RequestStokPriorityEnum.Rutin;

        throw new ArgumentException(
            $"Priority '{rawPriority}' tidak valid. Nilai yang diizinkan: Cito, Rutin.",
            nameof(RequestStokSubmitBatchCommand.Priority));
    }

    private LayananType GetLayanan(string layananId)
    {
        var maybe = _layananRepo.LoadEntity(LayananType.Key(layananId));
        if (!maybe.HasValue)
            throw new KeyNotFoundException($"LayananId '{layananId}' not found.");
        return maybe.Value;
    }

    private IBrg GetActiveBrg(string brgId)
    {
        var maybe = _brgRepo.LoadEntity(BarangModel.Key(brgId));
        if (!maybe.HasValue)
            throw new KeyNotFoundException($"BrgId '{brgId}' not found.");

        var brg = maybe.Value;
        if (!brg.IsAktif)
            throw new InvalidOperationException($"Barang '{brg.BrgName}' ({brg.BrgId}) berstatus Non-Aktif.");

        return brg;
    }

    private SatuanType GetSatuan(string satuanId)
    {
        var maybe = _satuanRepo.LoadEntity(SatuanType.Key(satuanId));
        if (!maybe.HasValue)
            throw new KeyNotFoundException($"SatuanId '{satuanId}' not found.");
        return maybe.Value;
    }
}
