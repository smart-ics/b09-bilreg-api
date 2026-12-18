using Bilreg.Application.ApotekContext.QueueFeature;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace Bilreg.Api.Hubs;

/// <summary>
/// SignalR publisher adapter that broadcasts pharmacy queue domain events to client web applications and displays.
/// </summary>
public class SignalRPharmacyQueuePublisher(
    IHubContext<PharmacyQueueHub> hubContext,
    ILogger<SignalRPharmacyQueuePublisher> logger) : IPharmacyQueuePublisher
{
    public async Task PublishWorklistRefresh(string layananId, CancellationToken cancellationToken = default)
    {
        try
        {
            var hint = new PharmacyWorklistRefreshHint(layananId ?? string.Empty);
            if (string.IsNullOrWhiteSpace(layananId))
            {
                await hubContext.Clients.All.SendAsync(
                    PharmacyQueueContracts.NotifyWorklistRefreshEvent,
                    hint,
                    cancellationToken);
            }
            else
            {
                await hubContext.Clients.Group(PharmacyQueueContracts.LayananGroup(layananId)).SendAsync(
                    PharmacyQueueContracts.NotifyWorklistRefreshEvent,
                    hint,
                    cancellationToken);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Pharmacy queue SignalR worklist refresh hint failed for LayananId {LayananId}; queue state remains unchanged",
                layananId);
        }
    }

    public async Task PublishDisplayRefresh(
        string workstationId,
        string layananId,
        string calledServicePointId,
        long announcementVersion,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var hint = new PharmacyDisplayRefreshHint(
                workstationId ?? string.Empty,
                layananId ?? string.Empty,
                calledServicePointId ?? string.Empty,
                announcementVersion);

            if (string.IsNullOrWhiteSpace(layananId))
            {
                await hubContext.Clients.All.SendAsync(
                    PharmacyQueueContracts.NotifyDisplayRefreshEvent,
                    hint,
                    cancellationToken);
            }
            else
            {
                await hubContext.Clients.Group(PharmacyQueueContracts.LayananGroup(layananId)).SendAsync(
                    PharmacyQueueContracts.NotifyDisplayRefreshEvent,
                    hint,
                    cancellationToken);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Pharmacy queue SignalR display refresh hint failed for WorkstationId {WorkstationId}, LayananId {LayananId}, version {Version}; queue state remains unchanged",
                workstationId,
                layananId,
                announcementVersion);
        }
    }
}
