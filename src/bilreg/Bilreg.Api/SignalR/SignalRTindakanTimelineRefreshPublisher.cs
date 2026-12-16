using Bilreg.Application.ChargeContext.TindakanFeature;
using Microsoft.AspNetCore.SignalR;

namespace Bilreg.Api.SignalR;

public sealed class SignalRTindakanTimelineRefreshPublisher(
    IHubContext<AdmissionQueueRefreshHub> hubContext,
    ILogger<SignalRTindakanTimelineRefreshPublisher> logger) : ITindakanTimelineRefreshPublisher
{
    public async Task PublishRefreshHint(
        string regId,
        string layananId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await hubContext.Clients.All.SendAsync(
                TindakanTimelineRefreshContracts.RefreshHintEvent,
                new TindakanTimelineRefreshHint(regId, layananId, reason),
                cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Tindakan timeline SignalR refresh hint failed for RegId {RegId}, LayananId {LayananId}, Reason {Reason}; write truth is unchanged",
                regId,
                layananId,
                reason);
        }
    }
}
