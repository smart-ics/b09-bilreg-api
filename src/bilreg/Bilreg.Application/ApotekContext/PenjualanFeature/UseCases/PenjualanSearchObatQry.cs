using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.ChargeContext.PricingBarangFeature;
using Bilreg.Application.InventoryContext.PakaiBrgFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.ApotekContext.PenjualanFeature.UseCases;

#region Query & Response DTOs

/// <summary>
/// Query pencarian master obat/BMHP aktif untuk Mode 2 (Penjualan Direct / Resep Kertas)
/// beserta stok depo aktif dan estimasi harga jual sesuai tipe jaminan.
/// </summary>
public record PenjualanSearchObatQry(
    string Keyword,
    string LayananId,
    string? TipeJaminanId = null,
    int Limit = 20
) : IRequest<IReadOnlyList<PenjualanSearchObatResponse>>;

/// <summary>
/// Item hasil pencarian obat/BMHP untuk Mode 2 (Penjualan Direct / Resep Kertas).
/// </summary>
public record PenjualanSearchObatResponse(
    string BrgId,
    string BrgName,
    string SatuanId,
    string SatuanName,
    decimal Stok,
    decimal Harga
);

#endregion

#region Query Handler

/// <summary>
/// Handler pencarian obat/BMHP aktif yang menggabungkan master barang,
/// stok depo lokasi, dan kalkulasi harga jual per tipe jaminan.
/// </summary>
public class PenjualanSearchObatHandler : IRequestHandler<PenjualanSearchObatQry, IReadOnlyList<PenjualanSearchObatResponse>>
{
    private const int MinKeywordLength = 2;
    private const int MinLimit = 1;
    private const int MaxLimit = 50;
    private const string DefaultTipeJaminanId = "00000";

    private readonly IBrgRepo _brgRepo;
    private readonly IPakaiBrgRepo _pakaiBrgRepo;
    private readonly ITrkTarifPricingPort _pricingPort;
    private readonly ITglJamProvider? _tglJamProvider;

    public PenjualanSearchObatHandler(
        IBrgRepo brgRepo,
        IPakaiBrgRepo pakaiBrgRepo,
        ITrkTarifPricingPort pricingPort,
        ITglJamProvider? tglJamProvider = null)
    {
        _brgRepo = brgRepo;
        _pakaiBrgRepo = pakaiBrgRepo;
        _pricingPort = pricingPort;
        _tglJamProvider = tglJamProvider;
    }

    public Task<IReadOnlyList<PenjualanSearchObatResponse>> Handle(
        PenjualanSearchObatQry request,
        CancellationToken cancellationToken)
    {
        var keyword = request.Keyword?.Trim() ?? string.Empty;
        if (keyword.Length < MinKeywordLength)
            return Task.FromResult<IReadOnlyList<PenjualanSearchObatResponse>>([]);

        var limit = Math.Clamp(request.Limit, MinLimit, MaxLimit);

        var activeItems = (_brgRepo.ListData(keyword) ?? [])
            .Where(x => x.IsAktif)
            .Take(limit)
            .ToList();

        if (activeItems.Count == 0)
            return Task.FromResult<IReadOnlyList<PenjualanSearchObatResponse>>([]);

        var layananId = request.LayananId?.Trim() ?? string.Empty;
        var stokMap = (_pakaiBrgRepo.ListStokLokasi(new LayananReff(layananId, string.Empty)) ?? [])
            .GroupBy(x => x.BrgId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.TotalStok), StringComparer.OrdinalIgnoreCase);

        var effectiveTipeJaminanId = !string.IsNullOrWhiteSpace(request.TipeJaminanId)
            ? request.TipeJaminanId.Trim()
            : DefaultTipeJaminanId;

        var transactionDate = _tglJamProvider?.Now ?? DateTime.Now;
        var results = new List<PenjualanSearchObatResponse>(activeItems.Count);

        foreach (var item in activeItems)
        {
            var brgOpt = _brgRepo.LoadEntity(new BrgKey(item.BrgId));
            var satuanId = brgOpt.HasValue ? brgOpt.Value.SatuanKecil?.SatuanId ?? string.Empty : string.Empty;
            var satuanName = brgOpt.HasValue ? brgOpt.Value.SatuanKecil?.SatuanName ?? string.Empty : string.Empty;

            var stok = stokMap.TryGetValue(item.BrgId, out var totalStok) ? totalStok : 0m;
            var harga = ResolveHarga(item.BrgId, effectiveTipeJaminanId, transactionDate, satuanId);

            results.Add(new PenjualanSearchObatResponse(
                BrgId: item.BrgId,
                BrgName: item.BrgName,
                SatuanId: satuanId,
                SatuanName: satuanName,
                Stok: stok,
                Harga: harga));
        }

        return Task.FromResult<IReadOnlyList<PenjualanSearchObatResponse>>(results);
    }

    private decimal ResolveHarga(
        string brgId,
        string tipeJaminanId,
        DateTime transactionDate,
        string satuanId)
    {
        try
        {
            var pricing = _pricingPort.CalculateItemPrice(new TrkTarifItemPricingRequest(
                BrgId: brgId,
                TipeJaminanId: tipeJaminanId,
                TransactionDate: transactionDate,
                Qty: 1,
                SatuanId: satuanId));

            return pricing.HargaSatuan;
        }
        catch (HnaNotFoundException)
        {
            return 0m;
        }
        catch (KeyNotFoundException)
        {
            return 0m;
        }
    }
}

#endregion
