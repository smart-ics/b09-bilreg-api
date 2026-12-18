namespace Bilreg.Domain.ApotekContext.ConfigFeature;

public static class AptConfigKeys
{
    public const string LayananApotek = "LAYANAN_APOTEK";
    public const string DefaultLayananId = "DEFAULT_LAYANAN_ID";
    public const string TaxPenjualan = "TAX_PENJUALAN";
    public const decimal DefaultTaxPenjualanPersen = 11m;

    // Pre-defined per-Workstation device settings stored in BILRG_AptConfigLocal
    public const string PrinterProxyPort = "PRINTER_PROXY_PORT";
    public const string AudioEnabled = "AUDIO_ENABLED";
    public const string PollIntervalMs = "POLL_INTERVAL_MS";
    public const string LocationName = "LOCATION_NAME";
}

public record AptConfigModel(
    string ConfigKey,
    string ConfigValue,
    string CrtUser,
    DateTime CrtDate,
    string UpdUser,
    DateTime UpdDate);

public record AptConfigLocalModel(
    string ConfigKey,
    string WorkstationId,
    string ConfigValue,
    string CrtUser,
    DateTime CrtDate,
    string UpdUser,
    DateTime UpdDate);
