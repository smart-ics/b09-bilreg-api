namespace Bilreg.Domain.InventoryContext.ConfigFeature;

public static class GudangFarConfigKeys
{
    public const string LayananGudang = "LAYANAN_GUDANG";
}

public record GudangFarConfigModel(
    string ConfigKey,
    string ConfigValue,
    string CrtUser,
    DateTime CrtDate,
    string UpdUser,
    DateTime UpdDate);
