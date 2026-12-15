namespace Bilreg.Domain.LabContext.ConfigFeature;

public static class LabConfigKeys
{
    public const string PrintHeaderImageUrl = "PRINT_HEADER_IMAGE_URL";
    public const string PrintFooterImageUrl = "PRINT_FOOTER_IMAGE_URL";
    public const string PrintSigneeType = "PRINT_SIGNEE_TYPE";
    public const string PrintDefaultDokterLab = "PRINT_DEFAULT_DOKTER_LAB";
}

public record LabConfigModel(
    string ConfigKey,
    string ConfigValue,
    string CrtUser,
    DateTime CrtDate,
    string UpdUser,
    DateTime UpdDate);
