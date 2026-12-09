using Bilreg.Application.Shared.EmrLabelFeature;

namespace Bilreg.Application.IgdContext.TindakanIgdFeature;

public class TindakanIgdEmrLabelDeliveredHandler : IEmrLabelDeliveredHandler
{
    public const string SOURCE_CONTEXT = "Igd.Tindakan";

    private readonly ITindakanIgdEmrLabelUpdater _updater;
    private readonly IEmrLabelOutboundEnqueueService? _enqueueService;

    public TindakanIgdEmrLabelDeliveredHandler(
        ITindakanIgdEmrLabelUpdater updater,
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

        var updated = _updater.TryUpdateEmrLabelIdIfExists(evt.ReffId, evt.EmrLabelId);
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
