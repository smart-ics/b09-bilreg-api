namespace Bilreg.Domain.ApotekContext.ConfigFeature;

public static class AptConfigKeys
{
    public const string LayananApotek = "LAYANAN_APOTEK";
    public const string DefaultLayananId = "DEFAULT_LAYANAN_ID";
    public const string TaxPenjualan = "TAX_PENJUALAN";
    public const decimal DefaultTaxPenjualanPersen = 11m;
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
