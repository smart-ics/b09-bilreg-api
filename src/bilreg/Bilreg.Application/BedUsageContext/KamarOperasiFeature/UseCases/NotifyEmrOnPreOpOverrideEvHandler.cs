using MediatR;
using Microsoft.Extensions.Logging;

namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;

public class NotifyEmrOnPreOpOverrideEvHandler : INotificationHandler<OkPreOpEmergencyOverriddenEvent>
{
    private readonly IEmrPreOpSignOffTaskService _emrSignOffTaskService;
    private readonly ILogger<NotifyEmrOnPreOpOverrideEvHandler> _logger;

    public NotifyEmrOnPreOpOverrideEvHandler(
        IEmrPreOpSignOffTaskService emrSignOffTaskService,
        ILogger<NotifyEmrOnPreOpOverrideEvHandler> logger)
    {
        _emrSignOffTaskService = emrSignOffTaskService;
        _logger = logger;
    }

    public Task Handle(OkPreOpEmergencyOverriddenEvent notification, CancellationToken cancellationToken)
    {
        var clearance = notification.Clearance;
        if (clearance is null)
        {
            _logger.LogWarning("OkPreOpEmergencyOverriddenEvent diterima dengan Clearance null; notifikasi EMR dilewati.");
            return Task.CompletedTask;
        }

        var cmd = new EmrPreOpSignOffTaskCmd(
            clearance.ClearanceId,
            clearance.ScheduleOpId,
            clearance.OrderOpId,
            clearance.RegId,
            clearance.DokterOverrideId,
            clearance.OverrideRecordedByUserId,
            clearance.AlasanOverride,
            notification.OccurredAt);

        try
        {
            _emrSignOffTaskService.Execute(cmd);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Gagal mengirim tugas sign-off EMR untuk ClearanceId {ClearanceId} (ScheduleOpId {ScheduleOpId}). Transaksi clearance OK tetap dilanjutkan.",
                clearance.ClearanceId,
                clearance.ScheduleOpId);
        }

        return Task.CompletedTask;
    }
}
