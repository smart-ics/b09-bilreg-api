using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Bilreg.Api.Hubs;

/// <summary>
/// Stable wire contracts for Request Stok SignalR messaging.
/// </summary>
public static class RequestStokContracts
{
    public const string HubPath = "/hubs/request-stok";
    public const string NotifyRequestStokRefreshEvent = "NotifyRequestStokRefresh";
    public const string WarehouseAllGroup = "warehouse:all";

    public static string LayananGroup(string layananId) => $"layanan:{layananId?.Trim() ?? string.Empty}";
}

/// <summary>
/// Hint-based refresh notification payload for Request Stok and Warehouse worklists.
/// </summary>
public sealed record RequestStokRefreshHint(string LayananId, string Reason);

/// <summary>
/// SignalR Hub for real-time Request Stok refresh notifications.
/// Serves unit layanan workbenches (layanan:{layananId}) and warehouse queues (warehouse:all).
/// Clients receive lightweight hint payloads; data consistency is maintained by fetching REST snapshots.
/// </summary>
[AllowAnonymous]
public class RequestStokHub : Hub
{
    public async Task SubscribeLayanan(string layananId)
    {
        if (!string.IsNullOrWhiteSpace(layananId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, RequestStokContracts.LayananGroup(layananId));
        }
    }

    public async Task UnsubscribeLayanan(string layananId)
    {
        if (!string.IsNullOrWhiteSpace(layananId))
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, RequestStokContracts.LayananGroup(layananId));
        }
    }

    public Task SubscribeWarehouse() =>
        Groups.AddToGroupAsync(Context.ConnectionId, RequestStokContracts.WarehouseAllGroup);

    public Task UnsubscribeWarehouse() =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, RequestStokContracts.WarehouseAllGroup);

    protected virtual HttpContext? GetCallerHttpContext()
    {
        try
        {
            return Context?.GetHttpContext();
        }
        catch
        {
            return null;
        }
    }

    public override async Task OnConnectedAsync()
    {
        try
        {
            var httpContext = GetCallerHttpContext();
            if (httpContext != null)
            {
                if (httpContext.Request.Query.TryGetValue("layananId", out var layananId) &&
                    !string.IsNullOrWhiteSpace(layananId))
                {
                    await Groups.AddToGroupAsync(Context!.ConnectionId, RequestStokContracts.LayananGroup(layananId!));
                }

                if (httpContext.Request.Query.TryGetValue("warehouse", out var warehouse) &&
                    string.Equals(warehouse.ToString(), "true", StringComparison.OrdinalIgnoreCase))
                {
                    await Groups.AddToGroupAsync(Context!.ConnectionId, RequestStokContracts.WarehouseAllGroup);
                }
            }
        }
        catch
        {
            // Best-effort inspection of connection handshake query
        }

        await base.OnConnectedAsync();
    }
}
