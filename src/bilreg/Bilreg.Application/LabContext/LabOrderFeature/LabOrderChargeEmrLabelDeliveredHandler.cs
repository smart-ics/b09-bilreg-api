using System.Globalization;
using Bilreg.Application.Shared.EmrLabelFeature;

namespace Bilreg.Application.LabContext.LabOrderFeature;

public class LabOrderChargeEmrLabelDeliveredHandler : IEmrLabelDeliveredHandler
{
    public const string SOURCE_CONTEXT = "Lab.OrderCharge";

    private readonly ILabOrderItemEmrLabelUpdater _updater;

    public LabOrderChargeEmrLabelDeliveredHandler(ILabOrderItemEmrLabelUpdater updater)
    {
        _updater = updater ?? throw new ArgumentNullException(nameof(updater));
    }

    public string SourceContext => SOURCE_CONTEXT;

    public Task HandleAsync(EmrLabelDeliveredEvent evt, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evt);

        if (string.IsNullOrWhiteSpace(evt.ReffId) || string.IsNullOrWhiteSpace(evt.EmrLabelId))
            return Task.CompletedTask;

        var reffId = evt.ReffId.Trim();
        var dashIdx = reffId.LastIndexOf('-');
        if (dashIdx <= 0 || dashIdx >= reffId.Length - 1)
            return Task.CompletedTask;

        var orderId = reffId[..dashIdx].Trim();
        var itemNoPart = reffId[(dashIdx + 1)..].Trim();

        if (string.IsNullOrWhiteSpace(orderId)
            || !int.TryParse(itemNoPart, NumberStyles.None, CultureInfo.InvariantCulture, out var itemNo)
            || itemNo <= 0)
            return Task.CompletedTask;

        _updater.UpdateEmrLabelId(orderId, itemNo, evt.EmrLabelId);
        return Task.CompletedTask;
    }
}
