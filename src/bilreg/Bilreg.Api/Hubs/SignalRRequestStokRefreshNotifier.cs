using Bilreg.Application.InventoryContext.RequestStokFeature;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace Bilreg.Api.Hubs;

/// <summary>
/// SignalR notifier adapter that pushes lightweight Request Stok refresh hints
/// to layanan:{layananId} and warehouse:all groups on a best-effort basis.
/// </summary>
public class SignalRRequestStokRefreshNotifier(
    IHubContext<RequestStokHub> hubContext,
    ILogger<SignalRRequestStokRefreshNotifier> logger) : IRequestStokRefreshNotifier
{
    public async Task NotifyRefreshAsync(string layananId, string reason, CancellationToken cancellationToken = default)
    {
        var normalizedLayananId = layananId?.Trim() ?? string.Empty;
        var normalizedReason = reason?.Trim() ?? string.Empty;
        var hint = new RequestStokRefreshHint(normalizedLayananId, normalizedReason);

        try
        {
            if (!string.IsNullOrWhiteSpace(normalizedLayananId))
            {
                await hubContext.Clients
                    .Group(RequestStokContracts.LayananGroup(normalizedLayananId))
                    .SendAsync(RequestStokContracts.NotifyRequestStokRefreshEvent, hint, cancellationToken);
            }

            await hubContext.Clients
                .Group(RequestStokContracts.WarehouseAllGroup)
                .SendAsync(RequestStokContracts.NotifyRequestStokRefreshEvent, hint, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "RequestStok SignalR refresh hint failed for LayananId {LayananId}, Reason {Reason}; persisted state remains unchanged",
                normalizedLayananId,
                normalizedReason);
        }
    }
}
