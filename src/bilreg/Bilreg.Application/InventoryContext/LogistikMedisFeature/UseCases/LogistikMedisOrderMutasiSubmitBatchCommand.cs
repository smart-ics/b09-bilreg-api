using Ardalis.GuardClauses;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.InventoryContext;
using Bilreg.Application.InventoryContext.MutasiFeature;
using Bilreg.Application.InventoryContext.RequestStokFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.InventoryContext.LogistikMedisFeature.UseCases;

public record LogistikMedisOrderMutasiSubmitBatchCommand(
    string LayananOrderId,
    string LayananTujuanId,
    string UserId,
    string Priority = "Rutin",
    string OrderNote = "-",
    IReadOnlyList<LogistikMedisOrderMutasiSubmitItemRequest>? ListItem = null,
    bool AutoApprove = false
) : IRequest<LogistikMedisOrderMutasiSubmitBatchResponse>;

public record LogistikMedisOrderMutasiSubmitItemRequest(
    string BrgId,
    decimal Qty,
    string SatuanId
);

public record LogistikMedisOrderMutasiSubmitBatchResponse(string OrderMutasiId) : IOrderMutasiKey;

public class LogistikMedisOrderMutasiSubmitBatchHandler
    : IRequestHandler<LogistikMedisOrderMutasiSubmitBatchCommand, LogistikMedisOrderMutasiSubmitBatchResponse>
{
    private readonly IOrderMutasiRepo _orderMutasiRepo;
    private readonly ILayananRepo _layananRepo;
    private readonly IBrgRepo _brgRepo;
    private readonly ISatuanRepo _satuanRepo;
    private readonly ILogistikMedisBffDal _bffDal;
    private readonly ITglJamProvider? _tglJamProvider;
    private readonly ILegacyStockReadPort? _legacyStockReadPort;
    private readonly IRequestStokRefreshNotifier _refreshNotifier;

    public LogistikMedisOrderMutasiSubmitBatchHandler(
        IOrderMutasiRepo orderMutasiRepo,
        ILayananRepo layananRepo,
        IBrgRepo brgRepo,
        ISatuanRepo satuanRepo,
        ILogistikMedisBffDal bffDal,
        ITglJamProvider? tglJamProvider = null,
        ILegacyStockReadPort? legacyStockReadPort = null,
        IRequestStokRefreshNotifier? refreshNotifier = null)
    {
        _orderMutasiRepo = orderMutasiRepo;
        _layananRepo = layananRepo;
        _brgRepo = brgRepo;
        _satuanRepo = satuanRepo;
        _bffDal = bffDal;
        _tglJamProvider = tglJamProvider;
        _legacyStockReadPort = legacyStockReadPort;
        _refreshNotifier = refreshNotifier ?? new NullRequestStokRefreshNotifier();
    }

    public async Task<LogistikMedisOrderMutasiSubmitBatchResponse> Handle(
        LogistikMedisOrderMutasiSubmitBatchCommand request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.LayananOrderId, nameof(request.LayananOrderId));
        Guard.Against.NullOrWhiteSpace(request.LayananTujuanId, nameof(request.LayananTujuanId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        var layananOrderId = request.LayananOrderId.Trim();
        var layananTujuanId = request.LayananTujuanId.Trim();

        if (string.Equals(layananOrderId, layananTujuanId, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Unit layanan peminta dan unit layanan tujuan tidak boleh sama.");

        if (!Enum.TryParse<OrderMutasiPriorityEnum>(request.Priority?.Trim(), ignoreCase: true, out var priority))
            throw new ArgumentException($"Priority '{request.Priority}' tidak valid. Gunakan 'Rutin' atau 'Cito'.", nameof(request.Priority));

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

        var layananOrder = GetLayanan(layananOrderId, nameof(request.LayananOrderId));
        var layananTujuan = GetLayanan(layananTujuanId, nameof(request.LayananTujuanId));

        var resolvedItems = items
            .Select(item => (
                Brg: GetActiveBrg(item.BrgId.Trim()),
                Satuan: GetSatuan(item.SatuanId.Trim()),
                item.Qty))
            .ToList();

        LabBhpGuard.EnsureBhpOnlyForLab(layananOrder, resolvedItems.Select(x => x.Brg));

        var stokByBrg = _legacyStockReadPort is not null
            ? (_legacyStockReadPort.ListLocationStockItems(layananOrderId) ?? [])
                .GroupBy(x => x.BrgId, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.QtySisa), StringComparer.OrdinalIgnoreCase)
            : (_bffDal.ListStokBatch(layananOrderId) ?? [])
                .GroupBy(x => x.BrgId, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.QtySisa), StringComparer.OrdinalIgnoreCase);

        var now = _tglJamProvider?.Now ?? DateTime.Now;
        var orderNote = string.IsNullOrWhiteSpace(request.OrderNote) ? "-" : request.OrderNote.Trim();
        var order = OrderMutasiModel.Create(
            layananOrder: layananOrder,
            layananTujuan: layananTujuan,
            orderNote: orderNote,
            userId: request.UserId.Trim(),
            listItem: [],
            priority: priority,
            trxDate: now);

        foreach (var resolved in resolvedItems)
        {
            var stokCurrent = stokByBrg.GetValueOrDefault(resolved.Brg.BrgId, 0m);

            order.AddItem(new OrderMutasiItemModel(
                noUrut: 1,
                brg: resolved.Brg.ToReff(),
                qty: resolved.Qty,
                satuan: resolved.Satuan,
                stokCurrent: stokCurrent));
        }

        order.Submit(
            layananTujuan: layananTujuan.ToReff(),
            userId: request.UserId.Trim(),
            priority: priority,
            orderNote: orderNote,
            autoApprove: request.AutoApprove,
            trxDate: now);

        _orderMutasiRepo.SaveChanges(order);

        try
        {
            await _refreshNotifier.NotifyRefreshAsync(order.LayananOrder.LayananId, "OrderMutasiSubmitBatch", cancellationToken);
        }
        catch
        {
            // Best-effort notification after commit
        }

        return new LogistikMedisOrderMutasiSubmitBatchResponse(order.OrderMutasiId);
    }

    private LayananType GetLayanan(string layananId, string paramName)
    {
        var maybe = _layananRepo.LoadEntity(LayananType.Key(layananId));
        if (!maybe.HasValue)
            throw new KeyNotFoundException($"{paramName} '{layananId}' not found.");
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
