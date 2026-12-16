using Ardalis.GuardClauses;
using Bilreg.Application.Shared.User;

namespace Bilreg.Application.PaymentContext.KasirFeature;

public static class KasirSupervisorUsmanAuthHelper
{
    private const string UsmanAppId = "Bilreg";
    private static readonly string[] AuthorizedRoles = ["celestial", "ksr-spv"];

    /// <summary>
    /// Memvalidasi kredensial dan role supervisor kasir melalui layanan Usman.
    /// </summary>
    public static (bool IsValid, string? ResolvedPegId) ValidateSupervisor(
        IUsmanGetUserService usmanGetUserService,
        string userId,
        string password)
    {
        Guard.Against.Null(usmanGetUserService, nameof(usmanGetUserService));

        try
        {
            var usmanRequest = new UsmanGetUserRequest(
                userId.Trim(),
                password.Trim(),
                UsmanAppId);
            var usmanUser = usmanGetUserService.Execute(usmanRequest);
            if (usmanUser is null)
            {
                return (false, null);
            }

            var hasAuthorizedRole = usmanUser.listRole?
                .Any(r => !string.IsNullOrWhiteSpace(r?.Role) &&
                          AuthorizedRoles.Contains(r.Role.Trim(), StringComparer.OrdinalIgnoreCase)) == true;

            if (!hasAuthorizedRole)
            {
                return (false, null);
            }

            var pegId = !string.IsNullOrWhiteSpace(usmanUser.pegId)
                ? usmanUser.pegId.Trim()
                : null;

            return (true, pegId);
        }
        catch (Exception)
        {
            return (false, null);
        }
    }
}
