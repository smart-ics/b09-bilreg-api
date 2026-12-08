using Ardalis.GuardClauses;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.ChargeContext.TarifFeature;
using Bilreg.Application.InventoryContext.PakaiBrgFeature;
using Bilreg.Application.InventoryContext.PakaiBrgFeature.UseCases;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.IgdContext.TindakanIgdFeature;
using Bilreg.Domain.Shared;
using MediatR;

namespace Bilreg.Application.IgdContext;

public class IgdStockService : IIgdStockService
{
    private readonly IMediator _mediator;
    private readonly ITarifRepo _tarifRepo;
    private readonly ITarifBarangRepo _tarifBarangRepo;
    private readonly IBrgRepo _brgRepo;
    private readonly ILegacyStockReadPort _legacyStockReadPort;

    public IgdStockService(
        IMediator mediator,
        ITarifRepo tarifRepo,
        ITarifBarangRepo tarifBarangRepo,
        IBrgRepo brgRepo,
        ILegacyStockReadPort legacyStockReadPort)
    {
        _mediator = mediator;
        _tarifRepo = tarifRepo;
        _tarifBarangRepo = tarifBarangRepo;
        _brgRepo = brgRepo;
        _legacyStockReadPort = legacyStockReadPort;
    }

    public async Task<string> DeductBhpAsync(
        string layananId,
        string brgId,
        decimal qty,
        string userId,
        string keterangan,
        CancellationToken cancellationToken = default)
    {
        Guard.Against.NullOrWhiteSpace(layananId, nameof(layananId));
        Guard.Against.NullOrWhiteSpace(brgId, nameof(brgId));
        Guard.Against.NegativeOrZero(qty, nameof(qty));
        Guard.Against.NullOrWhiteSpace(userId, nameof(userId));

        var cmd = new PakaiBrgCreateCommand(
            LayananId: layananId.Trim(),
            UserId: userId.Trim(),
            Keterangan: keterangan ?? string.Empty,
            ListItem: [new PakaiBrgCreateItemRequest(brgId.Trim(), qty)]);

        var result = await _mediator.Send(cmd, cancellationToken);
        return result.PakaiBrgId;
    }

    public async Task<IgdBomProcessResult> ProcessTindakanBomAsync(
        string tindakanIgdId,
        string tarifId,
        int tindakanQty,
        string layananId,
        string regId,
        string userId,
        CancellationToken cancellationToken = default)
    {
        Guard.Against.NullOrWhiteSpace(tindakanIgdId, nameof(tindakanIgdId));
        Guard.Against.NullOrWhiteSpace(layananId, nameof(layananId));
        Guard.Against.NullOrWhiteSpace(userId, nameof(userId));

        var trimmedTarifId = (tarifId ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmedTarifId))
        {
            return new IgdBomProcessResult(string.Empty, false, []);
        }

        var trimmedLayananId = layananId.Trim();
        var trimmedRegId = (regId ?? string.Empty).Trim();
        var effectiveQty = tindakanQty <= 0 ? 1 : tindakanQty;

        // 1. Load Tarif (IsChargeBarang) and BOM items
        var isChargeBarang = _tarifRepo.LoadEntity(TarifType.Key(trimmedTarifId))
            .Match(t => t.IsChargeBarang, () => false);

        var bomList = _tarifBarangRepo.ListData(TarifType.Key(trimmedTarifId))?
            .OrderBy(x => x.NoUrut)
            .ToList() ?? [];

        if (bomList.Count == 0)
        {
            return new IgdBomProcessResult(string.Empty, isChargeBarang, []);
        }

        // 2. Resolve goods & convert BOM UoM to SatuanKecil
        var resolvedItems = new List<ResolvedBomItem>();
        foreach (var bom in bomList)
        {
            var brg = _brgRepo.LoadEntity(new BrgKey(bom.BrgId))
                .Match(
                    onSome: x => x,
                    onNone: () => throw new KeyNotFoundException($"Barang dengan Id '{bom.BrgId}' tidak ditemukan."));

            var satuanBomId = (bom.SatuanId ?? string.Empty).Trim();
            var satuanKecilId = (brg.SatuanKecil?.SatuanId ?? string.Empty).Trim();
            var satuanKecilName = !string.IsNullOrWhiteSpace(brg.SatuanKecil?.SatuanName)
                ? brg.SatuanKecil!.SatuanName.Trim()
                : satuanKecilId;
            var brgName = !string.IsNullOrWhiteSpace(brg.BrgName) ? brg.BrgName.Trim() : bom.BrgName.Trim();
            var konversi = ResolveKonversi(bom, brg, satuanBomId, satuanKecilId);

            var qtyBomTotal = bom.QtyBarang * effectiveQty;
            var qtyKecilRequested = qtyBomTotal * konversi;

            resolvedItems.Add(new ResolvedBomItem(
                bom,
                brgName,
                satuanKecilId,
                satuanKecilName,
                qtyBomTotal,
                qtyKecilRequested));
        }

        // 3. Aggregate QtyKecilRequested per BrgId (case-insensitive) & hard-block validate against IGD stock
        var aggregatedByBrg = resolvedItems
            .GroupBy(x => x.Bom.BrgId.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var first = g.First();
                return new
                {
                    BrgId = first.Bom.BrgId.Trim(),
                    first.BrgName,
                    first.SatuanKecilName,
                    TotalRequested = g.Sum(x => x.QtyKecilRequested)
                };
            })
            .ToList();

        var shortages = new List<(string BrgId, string BrgName, decimal Available, decimal TotalRequested, string SatuanKecilName)>();
        foreach (var group in aggregatedByBrg)
        {
            var available = _legacyStockReadPort.ListBalancesAtLocation(group.BrgId, trimmedLayananId)
                .Where(c => c.QtySisa > 0m)
                .Sum(c => c.QtySisa);

            if (available < group.TotalRequested)
            {
                shortages.Add((group.BrgId, group.BrgName, available, group.TotalRequested, group.SatuanKecilName));
            }
        }

        if (shortages.Count > 0)
        {
            var detailText = string.Join("; ", shortages.Select(s =>
                $"{s.BrgName} ({s.BrgId}): sisa stok {s.Available:0.##} {s.SatuanKecilName}, kebutuhan {s.TotalRequested:0.##} {s.SatuanKecilName}"));
            throw new BusinessValidationException(
                $"Stok barang BOM tidak mencukupi di lokasi '{trimmedLayananId}': {detailText}.");
        }

        // 4. Deduct full QtyKecilRequested via PakaiBrgCreateCommand (no pending fallback)
        var immediateCutItems = aggregatedByBrg
            .Where(x => x.TotalRequested > 0m)
            .Select(x => new PakaiBrgCreateItemRequest(x.BrgId, x.TotalRequested))
            .ToList();

        var pakaiBrgId = string.Empty;
        if (immediateCutItems.Count > 0)
        {
            var pakaiCmd = new PakaiBrgCreateCommand(
                LayananId: trimmedLayananId,
                UserId: userId.Trim(),
                Keterangan: $"TDK-IGD:{tindakanIgdId} {trimmedTarifId}",
                ListItem: immediateCutItems);

            var pakaiResult = await _mediator.Send(pakaiCmd, cancellationToken);
            pakaiBrgId = pakaiResult.PakaiBrgId;
        }

        // 5. Build TindakanIgdBarangType snapshot (full deduction, QtyKecilPending = 0)
        var listBarang = new List<TindakanIgdBarangType>();
        foreach (var item in resolvedItems)
        {
            var itemPakaiBrgId = item.QtyKecilRequested > 0m ? pakaiBrgId : string.Empty;
            var trsBillingId = isChargeBarang ? $"{tindakanIgdId}-B{item.Bom.NoUrut:D2}" : string.Empty;

            listBarang.Add(new TindakanIgdBarangType(
                NoUrut: item.Bom.NoUrut,
                BrgId: item.Bom.BrgId,
                SatuanBomId: item.Bom.SatuanId,
                QtyBom: item.QtyBomTotal,
                SatuanKecilId: item.SatuanKecilId,
                QtyKecilRequested: item.QtyKecilRequested,
                QtyKecilDeducted: item.QtyKecilRequested,
                QtyKecilPending: 0m,
                IsChargeBarang: isChargeBarang,
                PakaiBrgId: itemPakaiBrgId,
                TrsBillingId: trsBillingId,
                IsVoid: false));
        }

        return new IgdBomProcessResult(pakaiBrgId, isChargeBarang, listBarang);
    }

    public async Task VoidTindakanStockAsync(
        string tindakanIgdId,
        string headerPakaiBrgId,
        IEnumerable<string>? itemPakaiBrgIds,
        string userId,
        string voidReason,
        DateTime voidDate,
        CancellationToken cancellationToken = default)
    {
        Guard.Against.NullOrWhiteSpace(tindakanIgdId, nameof(tindakanIgdId));
        Guard.Against.NullOrWhiteSpace(userId, nameof(userId));
        Guard.Against.NullOrWhiteSpace(voidReason, nameof(voidReason));

        var pakaiBrgIdsToVoid = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(headerPakaiBrgId))
            pakaiBrgIdsToVoid.Add(headerPakaiBrgId.Trim());

        if (itemPakaiBrgIds is not null)
        {
            foreach (var id in itemPakaiBrgIds)
            {
                if (!string.IsNullOrWhiteSpace(id))
                    pakaiBrgIdsToVoid.Add(id.Trim());
            }
        }

        foreach (var pakaiBrgId in pakaiBrgIdsToVoid)
        {
            await _mediator.Send(
                new PakaiBrgVoidCommand(pakaiBrgId, userId.Trim(), voidReason.Trim()),
                cancellationToken);
        }
    }

    private static decimal ResolveKonversi(
        TarifBarangType bom,
        IBrg brg,
        string satuanBomId,
        string satuanKecilId)
    {
        if (string.Equals(satuanBomId, satuanKecilId, StringComparison.OrdinalIgnoreCase))
            return 1m;

        var matchingSatuan = brg.ListSatuan?
            .FirstOrDefault(s => string.Equals(
                (s.Satuan?.SatuanId ?? string.Empty).Trim(),
                satuanBomId,
                StringComparison.OrdinalIgnoreCase));

        if (matchingSatuan is not null && matchingSatuan.Konversi > 0)
            return matchingSatuan.Konversi;

        throw new InvalidOperationException(
            $"Konfigurasi satuan tidak sah: Satuan BOM '{bom.SatuanId}' pada barang '{brg.BrgName}' ({bom.BrgId}) tidak terdaftar pada satuan kecil ('{satuanKecilId}') maupun daftar konversi barang.");
    }

    private record ResolvedBomItem(
        TarifBarangType Bom,
        string BrgName,
        string SatuanKecilId,
        string SatuanKecilName,
        decimal QtyBomTotal,
        decimal QtyKecilRequested);
}
