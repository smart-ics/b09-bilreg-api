using System.Globalization;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.BedUsageContext.WardFeature;

namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature;

/// <summary>Resolves screen-owned KMO configuration with safe Floor Stock fallback.</summary>
public interface IKmoConfigResolver
{
    KmoConfigResponse ResolveAll();
    string ResolveFloorStockLayananId();
    string ResolveDepoFarmasiLayananId();
    int ResolvePendingMaterialSlaHours();
}

/// <summary>
/// Resolves KMO stock-location and SLA configuration from BILRG_KMO_Config,
/// falling back to ta_bangsal.fs_kd_layanan only for Floor Stock when RoomCat = 'OK'.
/// </summary>
public sealed class KmoConfigResolver : IKmoConfigResolver
{
    public const int DefaultPendingMaterialSlaHours = 24;
    public const string OkRoomCategory = "OK";
    public const string SourceConfig = "CONFIG";
    public const string SourceFallbackBangsalOk = "FALLBACK_BANGSAL_OK";
    public const string SourceDefault = "DEFAULT";
    public const string SourceUnconfigured = "UNCONFIGURED";
    public const string FallbackBangsalTableColumn = "ta_bangsal.fs_kd_layanan";

    private readonly IKmoConfigRepo _configRepo;
    private readonly IBangsalRepo _bangsalRepo;
    private readonly ILayananRepo _layananRepo;

    public KmoConfigResolver(
        IKmoConfigRepo configRepo,
        IBangsalRepo bangsalRepo,
        ILayananRepo layananRepo)
    {
        _configRepo = configRepo;
        _bangsalRepo = bangsalRepo;
        _layananRepo = layananRepo;
    }

    public KmoConfigResponse ResolveAll()
    {
        var configuredMap = _configRepo.ListAll()
            .GroupBy(x => KmoConfigKeys.Normalize(x.ConfigKey), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().ConfigValue?.Trim() ?? string.Empty, StringComparer.Ordinal);

        var (floorEntry, fallbackMetadata) = ResolveFloorStockEntry(
            configuredMap.GetValueOrDefault(KmoConfigKeys.FloorStockLayananId, string.Empty));
        var depoEntry = ResolveDepoFarmasiEntry(
            configuredMap.GetValueOrDefault(KmoConfigKeys.DepoFarmasiLayananId, string.Empty));
        var slaEntry = ResolveSlaEntry(
            configuredMap.GetValueOrDefault(KmoConfigKeys.PendingMaterialSlaHours, string.Empty));

        var activeServices = (_layananRepo.ListData() ?? [])
            .Where(x => x.IsAktif)
            .OrderBy(x => x.LayananName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.LayananId, StringComparer.OrdinalIgnoreCase)
            .Select(x => new KmoConfigServiceChoice(x.LayananId, x.LayananName, x.IsAktif))
            .ToList();

        return new KmoConfigResponse(
            Entries: [floorEntry, depoEntry, slaEntry],
            ActiveServices: activeServices,
            Fallback: fallbackMetadata);
    }

    public string ResolveFloorStockLayananId()
    {
        var configured = _configRepo.GetByKey(KmoConfigKeys.FloorStockLayananId)?.ConfigValue?.Trim() ?? string.Empty;
        var (entry, _) = ResolveFloorStockEntry(configured);
        return entry.EffectiveValue;
    }

    public string ResolveDepoFarmasiLayananId()
    {
        var configured = _configRepo.GetByKey(KmoConfigKeys.DepoFarmasiLayananId)?.ConfigValue?.Trim() ?? string.Empty;
        return ResolveDepoFarmasiEntry(configured).EffectiveValue;
    }

    public int ResolvePendingMaterialSlaHours()
    {
        var configured = _configRepo.GetByKey(KmoConfigKeys.PendingMaterialSlaHours)?.ConfigValue?.Trim() ?? string.Empty;
        var entry = ResolveSlaEntry(configured);
        return int.TryParse(entry.EffectiveValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var hours) && hours > 0
            ? hours
            : DefaultPendingMaterialSlaHours;
    }

    private (KmoConfigEntry Entry, KmoConfigFallbackMetadata Metadata) ResolveFloorStockEntry(string configuredValue)
    {
        if (!string.IsNullOrWhiteSpace(configuredValue))
        {
            var entry = new KmoConfigEntry(
                KmoConfigKeys.FloorStockLayananId,
                configuredValue,
                configuredValue,
                SourceConfig);
            var metadata = new KmoConfigFallbackMetadata(
                IsFallbackUsed: false,
                FallbackSource: null,
                RoomCategory: OkRoomCategory,
                BangsalId: null,
                LayananId: configuredValue);
            return (entry, metadata);
        }

        var okBangsal = (_bangsalRepo.ListData() ?? [])
            .Where(b => string.Equals(b.RoomCat?.RoomCatId?.Trim(), OkRoomCategory, StringComparison.OrdinalIgnoreCase))
            .Where(b => !string.IsNullOrWhiteSpace(b.Layanan?.LayananId) && b.Layanan.LayananId.Trim() != "-")
            .OrderBy(b => b.BangsalId, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();

        if (okBangsal is not null)
        {
            var fallbackLayananId = okBangsal.Layanan.LayananId.Trim();
            var entry = new KmoConfigEntry(
                KmoConfigKeys.FloorStockLayananId,
                string.Empty,
                fallbackLayananId,
                SourceFallbackBangsalOk,
                IsFallback: true,
                FallbackSource: FallbackBangsalTableColumn);
            var metadata = new KmoConfigFallbackMetadata(
                IsFallbackUsed: true,
                FallbackSource: FallbackBangsalTableColumn,
                RoomCategory: OkRoomCategory,
                BangsalId: okBangsal.BangsalId,
                LayananId: fallbackLayananId);
            return (entry, metadata);
        }

        return (
            new KmoConfigEntry(
                KmoConfigKeys.FloorStockLayananId,
                string.Empty,
                string.Empty,
                SourceUnconfigured),
            new KmoConfigFallbackMetadata(
                IsFallbackUsed: false,
                FallbackSource: null,
                RoomCategory: OkRoomCategory,
                BangsalId: null,
                LayananId: null));
    }

    private static KmoConfigEntry ResolveDepoFarmasiEntry(string configuredValue)
    {
        // Depo Farmasi must never silently fall back to ta_bangsal.
        if (!string.IsNullOrWhiteSpace(configuredValue))
        {
            return new KmoConfigEntry(
                KmoConfigKeys.DepoFarmasiLayananId,
                configuredValue,
                configuredValue,
                SourceConfig);
        }

        return new KmoConfigEntry(
            KmoConfigKeys.DepoFarmasiLayananId,
            string.Empty,
            string.Empty,
            SourceUnconfigured);
    }

    private static KmoConfigEntry ResolveSlaEntry(string configuredValue)
    {
        if (int.TryParse(configuredValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var hours) && hours > 0)
        {
            var normalized = hours.ToString(CultureInfo.InvariantCulture);
            return new KmoConfigEntry(
                KmoConfigKeys.PendingMaterialSlaHours,
                normalized,
                normalized,
                SourceConfig);
        }

        return new KmoConfigEntry(
            KmoConfigKeys.PendingMaterialSlaHours,
            configuredValue,
            DefaultPendingMaterialSlaHours.ToString(CultureInfo.InvariantCulture),
            SourceDefault,
            IsFallback: true,
            FallbackSource: "DEFAULT_24_HOURS");
    }
}
