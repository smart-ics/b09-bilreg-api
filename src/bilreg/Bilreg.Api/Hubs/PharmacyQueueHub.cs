using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Bilreg.Api.Hubs;

/// <summary>
/// Stable wire contracts for Pharmacy Queue SignalR messaging.
/// </summary>
public static class PharmacyQueueContracts
{
    public const string HubPath = "/hubs/pharmacy-queue";
    public const string NotifyWorklistRefreshEvent = "NotifyWorklistRefresh";
    public const string NotifyDisplayRefreshEvent = "NotifyDisplayRefresh";

    public static string LayananGroup(string layananId) => $"layanan:{layananId?.Trim() ?? string.Empty}";
    public static string DisplayGroup(string displayId) => $"display:{displayId?.Trim() ?? string.Empty}";
    public static string WorkstationGroup(string workstationId) => $"workstation:{workstationId?.Trim() ?? string.Empty}";
}

/// <summary>
/// Hint-based refresh notification payload for officer worklist.
/// </summary>
public sealed record PharmacyWorklistRefreshHint(string LayananId);

/// <summary>
/// Hint-based refresh notification payload for display monitors and audio announcement.
/// </summary>
public sealed record PharmacyDisplayRefreshHint(
    string WorkstationId,
    string LayananId,
    string CalledServicePointId,
    long AnnouncementVersion);

/// <summary>
/// SignalR Hub for real-time pharmacy queue notifications.
/// </summary>
[AllowAnonymous]
public class PharmacyQueueHub : Hub
{
    public async Task SubscribeLayanan(string layananId)
    {
        if (!string.IsNullOrWhiteSpace(layananId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, PharmacyQueueContracts.LayananGroup(layananId));
        }
    }

    public async Task UnsubscribeLayanan(string layananId)
    {
        if (!string.IsNullOrWhiteSpace(layananId))
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, PharmacyQueueContracts.LayananGroup(layananId));
        }
    }

    public async Task SubscribeDisplay(string displayId)
    {
        if (!string.IsNullOrWhiteSpace(displayId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, PharmacyQueueContracts.DisplayGroup(displayId));
        }
    }

    public async Task UnsubscribeDisplay(string displayId)
    {
        if (!string.IsNullOrWhiteSpace(displayId))
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, PharmacyQueueContracts.DisplayGroup(displayId));
        }
    }

    public Task JoinLayananGroup(string layananId) => SubscribeLayanan(layananId);
    public Task LeaveLayananGroup(string layananId) => UnsubscribeLayanan(layananId);
    public Task JoinDisplayGroup(string displayId) => SubscribeDisplay(displayId);
    public Task LeaveDisplayGroup(string displayId) => UnsubscribeDisplay(displayId);

    public async Task NotifyWorklistRefresh(string layananId)
    {
        var hint = new PharmacyWorklistRefreshHint(layananId ?? string.Empty);
        if (string.IsNullOrWhiteSpace(layananId))
        {
            await Clients.All.SendAsync(PharmacyQueueContracts.NotifyWorklistRefreshEvent, hint);
        }
        else
        {
            await Clients.Group(PharmacyQueueContracts.LayananGroup(layananId))
                .SendAsync(PharmacyQueueContracts.NotifyWorklistRefreshEvent, hint);
        }
    }

    public async Task NotifyDisplayRefresh(
        string workstationId,
        string layananId,
        string calledServicePointId,
        long announcementVersion)
    {
        var hint = new PharmacyDisplayRefreshHint(
            workstationId ?? string.Empty,
            layananId ?? string.Empty,
            calledServicePointId ?? string.Empty,
            announcementVersion);

        if (string.IsNullOrWhiteSpace(layananId))
        {
            await Clients.All.SendAsync(PharmacyQueueContracts.NotifyDisplayRefreshEvent, hint);
        }
        else
        {
            await Clients.Group(PharmacyQueueContracts.LayananGroup(layananId))
                .SendAsync(PharmacyQueueContracts.NotifyDisplayRefreshEvent, hint);
        }
    }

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
                if (httpContext.Request.Query.TryGetValue("depoId", out var depoId) && !string.IsNullOrWhiteSpace(depoId))
                {
                    await Groups.AddToGroupAsync(Context!.ConnectionId, PharmacyQueueContracts.LayananGroup(depoId!));
                }

                if (httpContext.Request.Query.TryGetValue("displayId", out var displayId) && !string.IsNullOrWhiteSpace(displayId))
                {
                    await Groups.AddToGroupAsync(Context!.ConnectionId, PharmacyQueueContracts.DisplayGroup(displayId!));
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
