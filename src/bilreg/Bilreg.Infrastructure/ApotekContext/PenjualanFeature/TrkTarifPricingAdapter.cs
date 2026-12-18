using System.Globalization;
using Bilreg.Application.ApotekContext.ConfigFeature;
using Bilreg.Application.ApotekContext.PenjualanFeature;
using Bilreg.Application.BrgContext.PricingPolicyFeature;
using Bilreg.Application.ChargeContext.PricingBarangFeature;
using Bilreg.Domain.ApotekContext.ConfigFeature;
using Bilreg.Domain.ChargeContext.PricingBarangFeature;

namespace Bilreg.Infrastructure.ApotekContext.PenjualanFeature;

/// <summary>
/// Adapter yang mengimplementasikan ITrkTarifPricingPort berkolaborasi dengan domain Tata Rekening
/// (ChargeContext.PricingBarangFeature) untuk evaluasi harga jual obat/BMHP, margin, plafon HET,
/// biaya jasa tuslah /r dan embalase /R, serta pembulatan nominal total tagihan.
/// Kode tipe harga diselesaikan melalui pemetaan legacy jaminan (BrgContext.PricingPolicyFeature).
/// </summary>
public class TrkTarifPricingAdapter : ITrkTarifPricingPort
{
    private readonly IItemPricingCalculator _pricingCalculator;
    private readonly IBrgHargaJualDal _brgHargaJualDal;
    private readonly ITipeHargaRepo _tipeHargaRepo;
    private readonly IAptConfigRepo? _aptConfigRepo;

    // Scoped adapter: cache resolved price-type codes per (tipeJaminanId, isRanap) so a
    // search loop does not repeat the legacy guarantee lookup for every item.
    private readonly Dictionary<(string TipeJaminanId, bool IsRanap), string> _tipeHargaCache = new();

    public TrkTarifPricingAdapter(
        IItemPricingCalculator pricingCalculator,
        IBrgHargaJualDal brgHargaJualDal,
        ITipeHargaRepo tipeHargaRepo,
        IAptConfigRepo? aptConfigRepo = null)
    {
        _pricingCalculator = pricingCalculator ?? throw new ArgumentNullException(nameof(pricingCalculator));
        _brgHargaJualDal = brgHargaJualDal ?? throw new ArgumentNullException(nameof(brgHargaJualDal));
        _tipeHargaRepo = tipeHargaRepo ?? throw new ArgumentNullException(nameof(tipeHargaRepo));
        _aptConfigRepo = aptConfigRepo;
    }

    public async Task<TrkTarifItemPricingResult> CalculateItemPriceAsync(
        TrkTarifItemPricingRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var tipeHargaId = ResolveTipeHargaId(request.TipeJaminanId, request.IsRanap);
        var qtyInt = (int)Math.Max(1, Math.Round(request.Qty, MidpointRounding.AwayFromZero));

        var calcResult = await _pricingCalculator.CalculateAsync(
            request.BrgId,
            tipeHargaId,
            request.TransactionDate,
            qtyInt,
            request.SatuanId,
            cancellationToken);

        var hargaSatuan = calcResult.HargaJualFinal;
        if (request.IsRanap)
        {
            var taxPersen = ResolveTaxPenjualanPersen();
            if (taxPersen > 0m)
                hargaSatuan = Math.Round(calcResult.HargaJualFinal * (1m + taxPersen / 100m), 2);
        }

        return new TrkTarifItemPricingResult(
            calcResult.BarangId,
            calcResult.TipeHargaId,
            hargaSatuan,
            calcResult.DiskonDefaultPersen,
            calcResult.BiayaPerObat_r,
            calcResult.BiayaPerResep_R,
            calcResult.HnaApplied,
            calcResult.MarginPersenApplied,
            calcResult.IsFixedPriceApplied,
            calcResult.IsHetCapped,
            calcResult.HetNominal);
    }

    public TrkTarifItemPricingResult CalculateItemPrice(TrkTarifItemPricingRequest request)
    {
        return CalculateItemPriceAsync(request).GetAwaiter().GetResult();
    }

    public TrkTarifRoundingResult CalculateRounding(
        decimal totalBeforeRounding,
        int roundingIncrement = 100,
        int roundingMode = 1)
    {
        var mode = roundingMode == 2 ? RoundingModeEnum.KeAtas : RoundingModeEnum.Normal;
        var result = _pricingCalculator.CalculateRounding(totalBeforeRounding, roundingIncrement, mode);

        return new TrkTarifRoundingResult(
            result.TotalBeforeRounding,
            result.TotalAfterRounding,
            result.RoundingDifference);
    }

    public decimal GetBiayaPerResepR(string tipeJaminanId, bool isRanap = false)
    {
        var tipeHargaId = ResolveTipeHargaId(tipeJaminanId, isRanap);
        return _tipeHargaRepo
            .LoadEntity(TipeHargaModel.Key(tipeHargaId))
            .Match(
                onSome: model => model.BiayaPerResep_R,
                onNone: () => 0m);
    }

    public decimal GetTaxPersen(string tipeJaminanId, bool isRanap = false)
    {
        if (isRanap)
            return 0m;

        return ResolveTaxPenjualanPersen();
    }

    private decimal ResolveTaxPenjualanPersen()
    {
        var configs = _aptConfigRepo?.ListByKey(AptConfigKeys.TaxPenjualan);
        if (configs is { Count: > 0 })
        {
            var raw = configs[0].ConfigValue?.Trim();
            if (decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var pct)
                && pct >= 0m
                && pct <= 100m)
            {
                return pct;
            }
        }

        return AptConfigKeys.DefaultTaxPenjualanPersen;
    }

    private string ResolveTipeHargaId(string tipeJaminanId, bool isRanap)
    {
        var key = (TipeJaminanId: (tipeJaminanId ?? string.Empty).Trim(), IsRanap: isRanap);
        if (_tipeHargaCache.TryGetValue(key, out var cached))
            return cached;

        var resolved = _brgHargaJualDal
            .ResolveTipeBrg(key.TipeJaminanId, isRanap)
            .TipeBrg
            .TipeBrgId;

        _tipeHargaCache[key] = resolved;
        return resolved;
    }
}
