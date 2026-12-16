namespace Bilreg.Api.Authorization;

/// <summary>
/// Kebijakan otorisasi untuk endpoint konfigurasi apotek (BILRG_AptConfig),
 /// membatasi perubahan ke peran Administrator / ApotekerSupervisor / Celestial
 /// dengan pencocokan role case-insensitive.
/// </summary>
public static class ApotekConfigPolicies
{
    public const string PolicyName = "ApotekConfig";
    public static readonly string[] AllowedRoles =
        ["Administrator", "ApotekerSupervisor", "Celestial"];
}
