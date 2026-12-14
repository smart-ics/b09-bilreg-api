using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace Bilreg.Api.Authorization;

/// <summary>
/// Authorization policies for target KMO Operation endpoints using existing roles and claims.
/// No new permission or claim is introduced.
/// </summary>
public static class KmoAuthorizationPolicies
{
    public const string OperationPolicy = "KmoOperation";
    public const string MaterialPolicy = "KmoMaterial";
    public const string PacuPolicy = "KmoPacu";
    public const string EmrCallbackPolicy = "KmoEmrCallback";
    public const string SupervisorOverridePolicy = "KmoSupervisorOverride";
    public const string ConfigPolicy = "KmoConfig";

    private const string SystemTokenSubject = "BilregApiAccessToken";

    public static readonly string[] OperationAllowedRoles =
        ["KO-USER", "KO-SPV", "admin", "administrator", "celestial"];

    public static readonly string[] MaterialAllowedRoles =
        ["APT-USER", "APT-SPV", "ApotekerSupervisor", "GF-USER", "GF-SPV", "KO-SPV", "admin", "administrator", "celestial"];

    public static readonly string[] PacuAllowedRoles =
        ["KO-USER", "KO-SPV", "BRI-USER", "BRI-SPV", "admin", "administrator", "celestial"];

    public static readonly string[] SupervisorOverrideAllowedRoles =
        ["KO-SPV", "APT-SPV", "GF-SPV", "ApotekerSupervisor", "admin", "administrator", "celestial"];

    public static readonly string[] ConfigAllowedRoles =
        ["KO-SPV", "admin", "administrator", "celestial"];

    public static readonly string[] EmrCallbackAllowedRoles =
        ["KO-SPV", "admin", "administrator", "celestial"];

    internal static bool IsSystemIntegrationToken(ClaimsPrincipal user)
    {
        var subjects = new[]
        {
            user.FindFirstValue("sub"),
            user.FindFirstValue(ClaimTypes.NameIdentifier),
            user.FindFirstValue(ClaimTypes.Name),
            user.Identity?.Name
        };

        return subjects.Any(s => string.Equals(s?.Trim(), SystemTokenSubject, StringComparison.OrdinalIgnoreCase));
    }
}

public sealed class KmoEmrCallbackRequirement : IAuthorizationRequirement;

/// <summary>
/// Authorizes authenticated EMR integration tokens (BilregApiAccessToken) or existing KMO supervisor/super roles.
/// </summary>
public sealed class KmoEmrCallbackAuthorizationHandler : AuthorizationHandler<KmoEmrCallbackRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        KmoEmrCallbackRequirement requirement)
    {
        if (context.User?.Identity?.IsAuthenticated != true)
            return Task.CompletedTask;

        if (KmoAuthorizationPolicies.IsSystemIntegrationToken(context.User))
        {
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        var userRoles = context.User.FindAll(ClaimTypes.Role)
            .Concat(context.User.FindAll("role"))
            .Select(c => c.Value?.Trim() ?? string.Empty)
            .Where(v => v.Length > 0);

        if (userRoles.Any(role => KmoAuthorizationPolicies.EmrCallbackAllowedRoles.Contains(role, StringComparer.OrdinalIgnoreCase)))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
