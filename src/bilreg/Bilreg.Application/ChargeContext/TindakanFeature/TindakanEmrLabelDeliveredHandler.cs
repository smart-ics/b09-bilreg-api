using Bilreg.Application.Shared.EmrLabelFeature;

namespace Bilreg.Application.ChargeContext.TindakanFeature;

public class TindakanEmrLabelDeliveredHandler : IEmrLabelDeliveredHandler
{
    public const string SOURCE_CONTEXT = "Charge.Tindakan";

    private readonly ITindakanEmrLabelUpdater _updater;

    public TindakanEmrLabelDeliveredHandler(ITindakanEmrLabelUpdater updater)
    {
        _updater = updater ?? throw new ArgumentNullException(nameof(updater));
    }

    public string SourceContext => SOURCE_CONTEXT;

    public Task HandleAsync(EmrLabelDeliveredEvent evt, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evt);

        if (string.IsNullOrWhiteSpace(evt.ReffId) || string.IsNullOrWhiteSpace(evt.EmrLabelId))
            return Task.CompletedTask;

        _updater.UpdateEmrLabelId(evt.ReffId, evt.EmrLabelId);
        return Task.CompletedTask;
    }
}
