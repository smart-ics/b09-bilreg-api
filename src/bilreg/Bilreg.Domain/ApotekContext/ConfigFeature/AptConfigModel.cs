namespace Bilreg.Domain.ApotekContext.ConfigFeature;

public static class AptConfigKeys
{
    public const string LayananApotek = "LAYANAN_APOTEK";
}

public record AptConfigModel(
    string ConfigKey,
    string ConfigValue,
    string CrtUser,
    DateTime CrtDate,
    string UpdUser,
    DateTime UpdDate);
