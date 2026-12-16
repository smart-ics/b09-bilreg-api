using Ardalis.GuardClauses;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.ChargeContext.TarifFeature;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.InventoryContext.PakaiBrgFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Nuna.Lib.AutoNumberHelper;

namespace Bilreg.Application.LabContext.LabOrderFeature;

public class LabOrderBomProcessor : ILabOrderBomProcessor
{
    private readonly ITarifBarangRepo _tarifBarangRepo;
    private readonly IBrgRepo _brgRepo;
    private readonly ILegacyStockReadPort _legacyStockReadPort;
    private readonly IPakaiBrgInternalService _pakaiBrgInternalService;
    private readonly ITindakanBarangRepo _tindakanBarangRepo;

    public LabOrderBomProcessor(
        ITarifBarangRepo tarifBarangRepo,
        IBrgRepo brgRepo,
        ILegacyStockReadPort legacyStockReadPort,
        IPakaiBrgInternalService pakaiBrgInternalService,
        ITindakanBarangRepo tindakanBarangRepo)
    {
        _tarifBarangRepo = tarifBarangRepo;
        _brgRepo = brgRepo;
        _legacyStockReadPort = legacyStockReadPort;
        _pakaiBrgInternalService = pakaiBrgInternalService;
        _tindakanBarangRepo = tindakanBarangRepo;
    }

    public IReadOnlyList<LabOrderBomPreviewItem> PreviewRequirements(
        LabOrderModel order,
        string layananLabId)
    {
        Guard.Against.Null(order, nameof(order));

        var resolvedLines = ResolveBomLines(order);
        if (resolvedLines.Count == 0)
            return [];

        var targetLayananId = (layananLabId ?? string.Empty).Trim();
        return BuildAggregatedPreview(resolvedLines, targetLayananId);
    }

    public async Task<LabOrderBomValidationResult> ValidateAndDeductOnCharge(
        LabOrderModel order,
        string layananLabId,
        string userId,
        CancellationToken ct = default)
    {
        Guard.Against.Null(order, nameof(order));
        Guard.Against.NullOrWhiteSpace(layananLabId, nameof(layananLabId));
        Guard.Against.NullOrWhiteSpace(userId, nameof(userId));

        // Idempotency guard: if active (!IsVoid) BILRG_TindakanBarang rows exist for order.OrderId, return success.
        var existingRows = _tindakanBarangRepo.ListByTindakanId(order.OrderId)?
            .Where(x => !x.IsVoid)
            .ToList() ?? [];

        if (existingRows.Count > 0)
        {
            var existingPakaiBrgId = existingRows
                .FirstOrDefault(x => !string.IsNullOrWhiteSpace(x.PakaiBrgId))?.PakaiBrgId ?? string.Empty;
            return new LabOrderBomValidationResult(true, string.Empty, existingPakaiBrgId, []);
        }

        var resolvedLines = ResolveBomLines(order);
        if (resolvedLines.Count == 0)
        {
            return new LabOrderBomValidationResult(true, string.Empty, string.Empty, []);
        }

        var targetLayananId = layananLabId.Trim();
        var aggregated = BuildAggregatedPreview(resolvedLines, targetLayananId);
        var insufficient = aggregated.Where(x => !x.IsStockSufficient).ToList();

        // All-or-Nothing Strict Guard: reject entire order if ANY BrgId has insufficient stock.
        if (insufficient.Count > 0)
        {
            var details = string.Join(
                "; ",
                insufficient.Select(x => $"{x.BrgName} (butuh {x.QtyKecilRequested:0.##} {x.SatuanKecilId}, tersedia {x.QtyAvailable:0.##})"));
            var message = $"Stok barang di unit laboratorium tidak mencukupi. Lakukan mutasi stok terlebih dahulu untuk: {details}.";

            return new LabOrderBomValidationResult(
                IsSuccess: false,
                ShortfallMessage: message,
                PakaiBrgId: string.Empty,
                InsufficientItems: insufficient);
        }

        var regId = !string.IsNullOrWhiteSpace(order.ExecutionRegId)
            ? order.ExecutionRegId
            : order.Patient.RegId;

        var keterangan = $"LAB:{order.OrderNo}";
        if (keterangan.Length > 40)
            keterangan = keterangan[..40];

        var pakaiItems = aggregated
            .Select(x => new PakaiBrgCreateFromTindakanItem(
                BrgId: x.BrgId,
                Qty: x.QtyKecilRequested))
            .ToList();

        var pakaiResult = await _pakaiBrgInternalService.CreateFromTindakan(
            new PakaiBrgCreateFromTindakanCommand(
                RegId: regId,
                LayananId: targetLayananId,
                UserId: userId,
                KeteranganHeader: keterangan,
                ListItem: pakaiItems),
            ct);

        var listTindakanBarang = resolvedLines
            .Select((line, index) => new TindakanBarangType(
                TindakanBarangId: NunaId.New("TBG"),
                TindakanId: order.OrderId,
                NoUrut: index + 1,
                BrgId: line.BrgId,
                SatuanBomId: line.SatuanBomId,
                QtyBom: line.QtyBom,
                SatuanKecilId: line.SatuanKecilId,
                QtyKecilRequested: line.QtyKecilRequested,
                QtyKecilDeducted: line.QtyKecilRequested,
                QtyKecilPending: 0m,
                IsChargeBarang: false,
                HargaJualTotal: 0m,
                PakaiBrgId: pakaiResult.PakaiBrgId,
                TrsBillingId: string.Empty,
                IsVoid: false))
            .ToList();

        _tindakanBarangRepo.Insert(listTindakanBarang, userId);

        return new LabOrderBomValidationResult(
            IsSuccess: true,
            ShortfallMessage: string.Empty,
            PakaiBrgId: pakaiResult.PakaiBrgId,
            InsufficientItems: []);
    }

    public async Task ReverseOnCancel(
        LabOrderModel order,
        string userId,
        string reason,
        DateTime occurredAt,
        CancellationToken ct = default)
    {
        Guard.Against.Null(order, nameof(order));
        Guard.Against.NullOrWhiteSpace(userId, nameof(userId));

        var activeRows = _tindakanBarangRepo.ListByTindakanId(order.OrderId)?
            .Where(x => !x.IsVoid)
            .ToList() ?? [];

        if (activeRows.Count == 0)
            return;

        var pakaiBrgIds = activeRows
            .Select(x => x.PakaiBrgId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var voidReason = string.IsNullOrWhiteSpace(reason) ? "Batal order lab" : reason;

        foreach (var pakaiBrgId in pakaiBrgIds)
        {
            await _pakaiBrgInternalService.VoidFromTindakan(
                new PakaiBrgVoidFromTindakanCommand(
                    PakaiBrgId: pakaiBrgId,
                    UserId: userId,
                    AlasanVoid: voidReason),
                ct);
        }

        _tindakanBarangRepo.MarkVoid(order.OrderId, userId);
    }

    private List<ResolvedBomLine> ResolveBomLines(LabOrderModel order)
    {
        var result = new List<ResolvedBomLine>();

        foreach (var item in order.Items)
        {
            var tarifId = (item.TarifId ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(tarifId))
                continue;

            var bomList = _tarifBarangRepo.ListData(TarifType.Key(tarifId))?
                .OrderBy(x => x.NoUrut)
                .ToList() ?? [];

            foreach (var bom in bomList)
            {
                var brgKey = new BrgKey(bom.BrgId);
                var brgMaybe = _brgRepo.LoadEntity(brgKey);
                if (!brgMaybe.HasValue)
                    throw new KeyNotFoundException($"Barang dengan Id '{bom.BrgId}' tidak ditemukan.");

                var brg = brgMaybe.Value;
                var satuanBomId = (bom.SatuanId ?? string.Empty).Trim();
                var satuanKecilId = (brg.SatuanKecil?.SatuanId ?? string.Empty).Trim();

                decimal konversi;
                if (string.Equals(satuanBomId, satuanKecilId, StringComparison.OrdinalIgnoreCase))
                {
                    konversi = 1m;
                }
                else
                {
                    var matchingSatuan = brg.ListSatuan?
                        .FirstOrDefault(s => string.Equals((s.Satuan?.SatuanId ?? string.Empty).Trim(), satuanBomId, StringComparison.OrdinalIgnoreCase));

                    if (matchingSatuan != null && matchingSatuan.Konversi > 0)
                    {
                        konversi = matchingSatuan.Konversi;
                    }
                    else
                    {
                        throw new InvalidOperationException(
                            $"Konfigurasi satuan tidak sah: Satuan BOM '{bom.SatuanId}' pada barang '{brg.BrgName}' ({bom.BrgId}) tidak terdaftar pada satuan kecil ('{satuanKecilId}') maupun daftar konversi barang.");
                    }
                }

                var qtyBom = bom.QtyBarang;
                var qtyKecilRequested = qtyBom * konversi;

                result.Add(new ResolvedBomLine(
                    BrgId: bom.BrgId,
                    BrgName: string.IsNullOrWhiteSpace(bom.BrgName) ? brg.BrgName : bom.BrgName,
                    SatuanBomId: satuanBomId,
                    QtyBom: qtyBom,
                    SatuanKecilId: satuanKecilId,
                    QtyKecilRequested: qtyKecilRequested));
            }
        }

        return result;
    }

    private List<LabOrderBomPreviewItem> BuildAggregatedPreview(
        List<ResolvedBomLine> resolvedLines,
        string layananLabId)
    {
        var grouped = resolvedLines
            .GroupBy(x => x.BrgId, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var first = g.First();
                var totalQtyBom = g.Sum(x => x.QtyBom);
                var totalQtyKecil = g.Sum(x => x.QtyKecilRequested);
                var available = string.IsNullOrWhiteSpace(layananLabId)
                    ? 0m
                    : _legacyStockReadPort.ListBalancesAtLocation(first.BrgId, layananLabId)
                        .Where(c => c.QtySisa > 0m)
                        .Sum(c => c.QtySisa);

                return new LabOrderBomPreviewItem(
                    BrgId: first.BrgId,
                    BrgName: first.BrgName,
                    SatuanBomId: first.SatuanBomId,
                    QtyBom: totalQtyBom,
                    SatuanKecilId: first.SatuanKecilId,
                    QtyKecilRequested: totalQtyKecil,
                    QtyAvailable: available,
                    IsStockSufficient: available >= totalQtyKecil);
            })
            .ToList();

        return grouped;
    }

    private record ResolvedBomLine(
        string BrgId,
        string BrgName,
        string SatuanBomId,
        decimal QtyBom,
        string SatuanKecilId,
        decimal QtyKecilRequested);
}
