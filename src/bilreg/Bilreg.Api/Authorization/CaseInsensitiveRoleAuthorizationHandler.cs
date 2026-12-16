using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace Bilreg.Api.Authorization;

/// <summary>
/// Handler untuk <see cref="CaseInsensitiveRoleRequirement"/>.
/// Mencocokkan claim role pengguna terhadap daftar role yang diizinkan secara
/// case-insensitive. Diperlukan karena atribut [Authorize(Roles = "...")] bawaan
/// ASP.NET Core bersifat case-sensitive, sementara nilai role pada sistem ini
/// bersifat bebas kapitalisasi (mis. "CELESTIAL" vs "Celestial").
/// </summary>
public sealed class CaseInsensitiveRoleAuthorizationHandler
    : AuthorizationHandler<CaseInsensitiveRoleRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        CaseInsensitiveRoleRequirement requirement)
    {
        if (context.User?.Identity?.IsAuthenticated != true)
            return Task.CompletedTask;

        var allowedRoles = requirement.AllowedRoles
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (allowedRoles.Count == 0)
            return Task.CompletedTask;

        var userRoles = context.User.FindAll(ClaimTypes.Role)
            .Concat(context.User.FindAll("role"))
            .Select(c => c.Value?.Trim() ?? string.Empty)
            .Where(v => v.Length > 0);

        if (userRoles.Any(role => allowedRoles.Contains(role, StringComparer.OrdinalIgnoreCase)))
            context.Succeed(requirement);

        return Task.CompletedTask;
    }
}
