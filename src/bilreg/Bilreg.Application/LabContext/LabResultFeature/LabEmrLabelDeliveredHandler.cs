using Bilreg.Application.Shared.EmrLabelFeature;

namespace Bilreg.Application.LabContext.LabResultFeature;

public class LabEmrLabelDeliveredHandler : IEmrLabelDeliveredHandler
{
    public const string SOURCE_CONTEXT = "Lab.HasilLab";

    private readonly ILabResultEmrLabelUpdater _updater;

    public LabEmrLabelDeliveredHandler(ILabResultEmrLabelUpdater updater)
    {
        _updater = updater ?? throw new ArgumentNullException(nameof(updater));
    }

    public string SourceContext => SOURCE_CONTEXT;

    public Task HandleAsync(EmrLabelDeliveredEvent evt, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evt);

        if (string.IsNullOrWhiteSpace(evt.ReffId) || string.IsNullOrWhiteSpace(evt.EmrLabelId))
            return Task.CompletedTask;

        _updater.UpdateEmrLabelIdByBillingTindakanId(evt.ReffId, evt.EmrLabelId);
        return Task.CompletedTask;
    }
}
