namespace Bilreg.Api.Authorization;

/// <summary>
/// Kebijakan otorisasi untuk endpoint konfigurasi apotek per workstation (BILRG_AptConfigLocal),
/// mengizinkan seluruh peran operasional Apotek (APT-USER / APT-SPV / Apoteker / ApotekerSupervisor /
/// admin / administrator / celestial) dengan pencocokan role case-insensitive.
/// </summary>
public static class ApotekConfigLocalPolicies
{
    public const string PolicyName = "ApotekConfigLocal";
    public static readonly string[] AllowedRoles =
        ["APT-USER", "APT-SPV", "Apoteker", "ApotekerSupervisor", "admin", "administrator", "celestial"];
}
