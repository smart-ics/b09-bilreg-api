using Ardalis.GuardClauses;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.BrgContext.PricingPolicyFeature;
using Bilreg.Application.ChargeContext.TarifFeature;
using Bilreg.Application.InventoryContext.PakaiBrgFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Bilreg.Domain.Shared;
using Nuna.Lib.AutoNumberHelper;

namespace Bilreg.Application.ChargeContext.TindakanFeature;

public class TindakanBomProcessor : ITindakanBomProcessor
{
    private readonly ITarifRepo _tarifRepo;
    private readonly ITarifBarangRepo _tarifBarangRepo;
    private readonly IBrgRepo _brgRepo;
    private readonly IPakaiBrgInternalService _pakaiBrgInternalService;
    private readonly ITindakanBarangRepo _tindakanBarangRepo;
    private readonly IBrgPricingService _brgPricingService;
    private readonly ILegacyStockReadPort _legacyStockReadPort;

    public TindakanBomProcessor(
        ITarifRepo tarifRepo,
        ITarifBarangRepo tarifBarangRepo,
        IBrgRepo brgRepo,
        IPakaiBrgInternalService pakaiBrgInternalService,
        ITindakanBarangRepo tindakanBarangRepo,
        IBrgPricingService brgPricingService,
        ILegacyStockReadPort legacyStockReadPort)
    {
        _tarifRepo = tarifRepo;
        _tarifBarangRepo = tarifBarangRepo;
        _brgRepo = brgRepo;
        _pakaiBrgInternalService = pakaiBrgInternalService;
        _tindakanBarangRepo = tindakanBarangRepo;
        _brgPricingService = brgPricingService;
        _legacyStockReadPort = legacyStockReadPort;
    }

    public async Task<TindakanBomResult> Process(
        TindakanModel tindakan,
        RegModel reg,
        string userId,
        CancellationToken cancellationToken = default)
    {
        Guard.Against.Null(tindakan, nameof(tindakan));
        Guard.Against.Null(reg, nameof(reg));
        Guard.Against.NullOrWhiteSpace(userId, nameof(userId));

        var tarifId = (tindakan.Tarif?.TarifId ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(tarifId))
        {
            return new TindakanBomResult(tindakan.TindakanId, string.Empty, false, []);
        }

        // 1. Load Tarif and BOM items
        var isChargeBarang = _tarifRepo.LoadEntity(TarifType.Key(tarifId))
            .Match(t => t.IsChargeBarang, () => false);

        var bomList = _tarifBarangRepo.ListData(TarifType.Key(tarifId))?
            .OrderBy(x => x.NoUrut)
            .ToList() ?? [];

        if (bomList.Count == 0)
        {
            return new TindakanBomResult(tindakan.TindakanId, string.Empty, isChargeBarang, []);
        }

        var tindakanQty = tindakan.Qty <= 0 ? 1 : tindakan.Qty;
        var layananId = (tindakan.Layanan?.LayananId ?? string.Empty).Trim();
        var tipeJaminanId = (reg.TipeJaminan?.TipeJaminanId ?? string.Empty).Trim();

        // 2. Validate goods & convert UoM to SatuanKecil
        var resolvedItems = new List<ResolvedBomItem>();
        foreach (var bom in bomList)
        {
            var brgKey = new BrgKey(bom.BrgId);
            var brgMaybe = _brgRepo.LoadEntity(brgKey);
            if (!brgMaybe.HasValue)
            {
                throw new KeyNotFoundException($"Barang dengan Id '{bom.BrgId}' tidak ditemukan.");
            }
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

            var qtyBomTotal = bom.QtyBarang * tindakanQty;
            var qtyKecilRequested = qtyBomTotal * konversi;

            decimal hargaJualTotal = 0m;
            if (isChargeBarang && !string.IsNullOrWhiteSpace(bom.BrgId))
            {
                var priceResult = _brgPricingService.CalculateItemPrice(
                    bom.BrgId,
                    qtyKecilRequested,
                    tipeJaminanId,
                    layananId);
                hargaJualTotal = priceResult.Nilai.Total;
            }

            resolvedItems.Add(new ResolvedBomItem(
                bom,
                brg,
                satuanKecilId,
                konversi,
                qtyBomTotal,
                qtyKecilRequested,
                hargaJualTotal));
        }

        // 3. Aggregate QtyKecilRequested per BrgId (case-insensitive) & hard-block validate against legacy tb_stok
        var aggregatedByBrg = resolvedItems
            .GroupBy(x => x.Bom.BrgId.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var first = g.First();
                var brgName = !string.IsNullOrWhiteSpace(first.Brg.BrgName) ? first.Brg.BrgName.Trim() : first.Bom.BrgName.Trim();
                var satuanKecilName = !string.IsNullOrWhiteSpace(first.Brg.SatuanKecil?.SatuanName)
                    ? first.Brg.SatuanKecil!.SatuanName.Trim()
                    : first.SatuanKecilId;
                return new
                {
                    BrgId = first.Bom.BrgId.Trim(),
                    BrgName = brgName,
                    SatuanKecilName = satuanKecilName,
                    TotalRequested = g.Sum(x => x.QtyKecilRequested)
                };
            })
            .ToList();

        var shortages = new List<(string BrgId, string BrgName, decimal Available, decimal TotalRequested, string SatuanKecilName)>();
        foreach (var group in aggregatedByBrg)
        {
            var available = _legacyStockReadPort.ListBalancesAtLocation(group.BrgId, layananId)
                .Where(c => c.QtySisa > 0m)
                .Sum(c => c.QtySisa);

            if (available < group.TotalRequested)
            {
                shortages.Add((group.BrgId, group.BrgName, available, group.TotalRequested, group.SatuanKecilName));
            }
        }

        if (shortages.Count > 0)
        {
            var layananLabel = string.IsNullOrWhiteSpace(tindakan.Layanan?.LayananName)
                ? layananId
                : $"{tindakan.Layanan.LayananName} ({layananId})";
            var detailText = string.Join("; ", shortages.Select(s =>
                $"{s.BrgName} ({s.BrgId}): sisa stok {s.Available:0.##} {s.SatuanKecilName}, kebutuhan {s.TotalRequested:0.##} {s.SatuanKecilName}"));
            throw new BusinessValidationException(
                $"Stok barang BOM tidak mencukupi di lokasi '{layananLabel}': {detailText}.");
        }

        // 4. Publish tb_trs_pakai via IPakaiBrgInternalService for full QtyKecilRequested (no pending fallback)
        var immediateCutItems = aggregatedByBrg
            .Where(x => x.TotalRequested > 0m)
            .Select(x => new PakaiBrgCreateFromTindakanItem(
                BrgId: x.BrgId,
                Qty: x.TotalRequested))
            .ToList();

        string pakaiBrgId = string.Empty;
        if (immediateCutItems.Count > 0)
        {
            var pakaiCmd = new PakaiBrgCreateFromTindakanCommand(
                RegId: reg.RegId,
                LayananId: layananId,
                UserId: userId,
                KeteranganHeader: $"TDK:{tindakan.TindakanId} {tarifId}",
                ListItem: immediateCutItems);

            var pakaiResult = await _pakaiBrgInternalService.CreateFromTindakan(pakaiCmd, cancellationToken);
            pakaiBrgId = pakaiResult.PakaiBrgId;
        }

        // 5. Insert BILRG_TindakanBarang (full deduction, QtyPending = 0)
        var listTindakanBarang = new List<TindakanBarangType>();
        var resultItems = new List<TindakanBomItemResult>();

        foreach (var item in resolvedItems)
        {
            var tindakanBarangId = NunaId.New("TBG");
            var itemPakaiBrgId = item.QtyKecilRequested > 0m ? pakaiBrgId : string.Empty;
            var trsBillingId = isChargeBarang ? $"{tindakan.TindakanId}-B{item.Bom.NoUrut:D2}" : string.Empty;

            var tindakanBarang = new TindakanBarangType(
                TindakanBarangId: tindakanBarangId,
                TindakanId: tindakan.TindakanId,
                NoUrut: item.Bom.NoUrut,
                BrgId: item.Bom.BrgId,
                SatuanBomId: item.Bom.SatuanId,
                QtyBom: item.QtyBomTotal,
                SatuanKecilId: item.SatuanKecilId,
                QtyKecilRequested: item.QtyKecilRequested,
                QtyKecilDeducted: item.QtyKecilRequested,
                QtyKecilPending: 0m,
                IsChargeBarang: isChargeBarang,
                HargaJualTotal: item.HargaJualTotal,
                PakaiBrgId: itemPakaiBrgId,
                TrsBillingId: trsBillingId,
                IsVoid: false);

            listTindakanBarang.Add(tindakanBarang);

            resultItems.Add(new TindakanBomItemResult(
                BrgId: item.Bom.BrgId,
                BrgName: item.Bom.BrgName,
                NoUrut: item.Bom.NoUrut,
                SatuanBomId: item.Bom.SatuanId,
                QtyBom: item.QtyBomTotal,
                Konversi: item.Konversi,
                SatuanKecilId: item.SatuanKecilId,
                QtyKecilRequested: item.QtyKecilRequested,
                QtyImmediateCut: item.QtyKecilRequested,
                QtyPending: 0m,
                PakaiBrgId: itemPakaiBrgId,
                IsChargeBarang: isChargeBarang,
                HargaJualTotal: item.HargaJualTotal,
                TindakanBarangId: tindakanBarangId,
                QtyPerTindakan: item.Bom.QtyBarang));
        }

        _tindakanBarangRepo.Insert(listTindakanBarang, userId);

        return new TindakanBomResult(
            TindakanId: tindakan.TindakanId,
            PakaiBrgId: pakaiBrgId,
            IsChargeBarang: isChargeBarang,
            Items: resultItems);
    }

    private record ResolvedBomItem(
        TarifBarangType Bom,
        IBrg Brg,
        string SatuanKecilId,
        decimal Konversi,
        decimal QtyBomTotal,
        decimal QtyKecilRequested,
        decimal HargaJualTotal);
}
