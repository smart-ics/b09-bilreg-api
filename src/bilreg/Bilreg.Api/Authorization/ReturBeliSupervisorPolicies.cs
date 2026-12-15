namespace Bilreg.Api.Authorization;

/// <summary>
/// Kebijakan otorisasi untuk endpoint pengawasan Retur Pembelian Barang
/// (confirm, direct-confirm, void-confirmed), membatasi aksi ke peran
/// GF-SPV / admin / administrator / celestial dengan pencocokan role case-insensitive.
/// </summary>
public static class ReturBeliSupervisorPolicies
{
    public const string PolicyName = "ReturBeliSupervisor";
    public static readonly string[] AllowedRoles =
        ["GF-SPV", "admin", "administrator", "celestial"];
}
