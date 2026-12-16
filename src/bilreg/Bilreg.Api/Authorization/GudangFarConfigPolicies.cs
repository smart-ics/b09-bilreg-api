namespace Bilreg.Api.Authorization;

/// <summary>
/// Kebijakan otorisasi untuk endpoint konfigurasi Gudang Farmasi (BILRG_GudangFarConfig),
/// membatasi perubahan ke peran GF-SPV / admin / administrator / celestial
/// dengan pencocokan role case-insensitive.
/// </summary>
public static class GudangFarConfigPolicies
{
    public const string PolicyName = "GudangFarConfig";
    public static readonly string[] AllowedRoles =
        ["GF-SPV", "admin", "administrator", "celestial"];
}
