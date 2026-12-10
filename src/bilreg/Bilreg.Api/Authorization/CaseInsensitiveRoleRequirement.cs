using Microsoft.AspNetCore.Authorization;

namespace Bilreg.Api.Authorization;

/// <summary>
/// Requirement yang mewajibkan pengguna memiliki minimal satu role dari daftar
/// yang diizinkan, dengan pencocokan role secara case-insensitive.
/// </summary>
public sealed class CaseInsensitiveRoleRequirement : IAuthorizationRequirement
{
    public CaseInsensitiveRoleRequirement(string[] allowedRoles)
    {
        AllowedRoles = allowedRoles;
    }

    public IReadOnlyList<string> AllowedRoles { get; }
}
