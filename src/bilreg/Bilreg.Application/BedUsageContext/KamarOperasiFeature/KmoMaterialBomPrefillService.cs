using Bilreg.Application.ChargeContext.TarifFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature;

public interface IKmoMaterialBomPrefillService
{
    IReadOnlyList<KmoMaterialLine> BuildPrefillLines(
        string orderOpId,
        IReadOnlyList<string>? tariffIds = null);
}

public sealed class KmoMaterialBomPrefillService : IKmoMaterialBomPrefillService
{
    private readonly IOrderOpRepo _orderOpRepo;
    private readonly ITarifRepo _tarifRepo;
    private readonly ITarifBarangRepo _tarifBarangRepo;
    private readonly IKmoConfigResolver _configResolver;

    public KmoMaterialBomPrefillService(
        IOrderOpRepo orderOpRepo,
        ITarifRepo tarifRepo,
        ITarifBarangRepo tarifBarangRepo,
        IKmoConfigResolver configResolver)
    {
        _orderOpRepo = orderOpRepo;
        _tarifRepo = tarifRepo;
        _tarifBarangRepo = tarifBarangRepo;
        _configResolver = configResolver;
    }

    public IReadOnlyList<KmoMaterialLine> BuildPrefillLines(
        string orderOpId,
        IReadOnlyList<string>? tariffIds = null)
    {
        var effectiveTariffs = (tariffIds ?? [])
            .Where(x => !string.IsNullOrWhiteSpace(x) && x != "-")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (effectiveTariffs.Count == 0 && !string.IsNullOrWhiteSpace(orderOpId))
        {
            var orderOp = _orderOpRepo.LoadEntity(OrderOpModel.Key(orderOpId)).GetValueOrDefault();
            if (orderOp is not null && !string.IsNullOrWhiteSpace(orderOp.TarifOperasi?.TarifId) && orderOp.TarifOperasi.TarifId != "-")
                effectiveTariffs.Add(orderOp.TarifOperasi.TarifId);
        }

        if (effectiveTariffs.Count == 0)
            return [];

        var floorStockLayananId = _configResolver.ResolveFloorStockLayananId();
        var depoFarmasiLayananId = _configResolver.ResolveDepoFarmasiLayananId();
        var result = new List<KmoMaterialLine>();

        foreach (var tarifId in effectiveTariffs)
        {
            var isChargeBarang = _tarifRepo.LoadEntity(TarifType.Key(tarifId))
                .Match(t => t.IsChargeBarang, () => false);

            var classification = isChargeBarang
                ? KmoMaterialCostClassifications.TagihPasien
                : KmoMaterialCostClassifications.BiayaRs;

            var sourceServiceId = isChargeBarang && !string.IsNullOrWhiteSpace(depoFarmasiLayananId)
                ? depoFarmasiLayananId
                : floorStockLayananId;

            var bomItems = (_tarifBarangRepo.ListData(TarifType.Key(tarifId)) ?? [])
                .OrderBy(x => x.NoUrut);

            foreach (var bom in bomItems)
            {
                if (string.IsNullOrWhiteSpace(bom.BrgId) || bom.QtyBarang <= 0)
                    continue;

                result.Add(new KmoMaterialLine(
                    LineId: Ulid.NewUlid().ToString(),
                    MaterialType: KmoMaterialTypes.Bmhp,
                    BrgId: bom.BrgId.Trim(),
                    PhysicalPackageQuantity: bom.QtyBarang,
                    Classification: classification,
                    SourceServiceId: sourceServiceId,
                    PhysicalNoBatch: null,
                    PhysicalTglEd: null,
                    IsBlood: false,
                    BloodComponent: null,
                    BloodBagNumber: null));
            }
        }

        return result;
    }
}
