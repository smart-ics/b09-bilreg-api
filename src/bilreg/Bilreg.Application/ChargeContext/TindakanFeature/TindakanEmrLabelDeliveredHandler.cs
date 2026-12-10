using Bilreg.Application.Shared.EmrLabelFeature;

namespace Bilreg.Application.ChargeContext.TindakanFeature;

public class TindakanEmrLabelDeliveredHandler : IEmrLabelDeliveredHandler
{
    public const string SOURCE_CONTEXT = "Charge.Tindakan";

    private readonly ITindakanEmrLabelUpdater _updater;
    private readonly IEmrLabelOutboundEnqueueService? _enqueueService;

    public TindakanEmrLabelDeliveredHandler(
        ITindakanEmrLabelUpdater updater,
        IEmrLabelOutboundEnqueueService? enqueueService = null)
    {
        _updater = updater ?? throw new ArgumentNullException(nameof(updater));
        _enqueueService = enqueueService;
    }

    public string SourceContext => SOURCE_CONTEXT;

    public Task HandleAsync(EmrLabelDeliveredEvent evt, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evt);

        if (string.IsNullOrWhiteSpace(evt.ReffId) || string.IsNullOrWhiteSpace(evt.EmrLabelId))
            return Task.CompletedTask;

        var updated = _updater.TryUpdateEmrLabelIdIfActive(evt.ReffId, evt.EmrLabelId);
        if (!updated)
        {
            _enqueueService?.CancelOrEnqueueDelete(
                evt.RegId,
                evt.ReffId,
                evt.LabelTypeId,
                evt.SourceContext,
                evt.EmrLabelId,
                evt.DeliveredAt);
        }

        return Task.CompletedTask;
    }
}
