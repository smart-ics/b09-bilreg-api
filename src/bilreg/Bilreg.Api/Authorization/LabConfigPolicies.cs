namespace Bilreg.Api.Authorization;

/// <summary>
/// Kebijakan otorisasi untuk endpoint konfigurasi laboratorium (BILRG_LabConfig),
/// membatasi perubahan ke peran LAB-SPV / LabSupervisor / admin / administrator / celestial
/// dengan pencocokan role case-insensitive.
/// </summary>
public static class LabConfigPolicies
{
    public const string PolicyName = "LabConfig";
    public static readonly string[] AllowedRoles =
        ["LAB-SPV", "LabSupervisor", "admin", "administrator", "celestial"];
}
