namespace Bilreg.Application.Shared.EmrLabelFeature;

public record EmrLabelDeliveredEvent(
    string QueueId,
    string SourceContext,
    string RegId,
    string ReffId,
    string LabelTypeId,
    string? EmrLabelId,
    DateTime DeliveredAt);

public interface IEmrLabelDeliveredHandler
{
    string SourceContext { get; }

    Task HandleAsync(EmrLabelDeliveredEvent evt, CancellationToken cancellationToken = default);
}
