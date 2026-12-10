namespace Bilreg.Application.Shared.EmrLabelFeature;

public record EmrLabelGatewayResult(bool Success, string? ErrorMessage, string? EmrLabelId = null);

public interface IEmrLabelOutboundGateway
{
    Task<EmrLabelGatewayResult> Send(
        string targetEndpoint,
        string payloadJson,
        CancellationToken cancellationToken = default);

    Task<EmrLabelGatewayResult> Delete(
        string targetEndpoint,
        CancellationToken cancellationToken = default);
}
