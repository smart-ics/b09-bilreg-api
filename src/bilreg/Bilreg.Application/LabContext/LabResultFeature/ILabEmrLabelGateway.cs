namespace Bilreg.Application.LabContext.LabResultFeature;

/// <summary>
/// Outcome of an outbound HTTP call to EMR 2.5 <c>POST /api/Label/syncHasilLab</c>.
/// </summary>
public record LabEmrLabelGatewayResult(bool Success, string? ErrorMessage);

/// <summary>
/// Outbound port for pushing verified non-Oware lab result labels to <c>a054_emr25_api</c>.
/// Implemented in Infrastructure by <c>LabEmrLabelGateway</c>.
/// </summary>
public interface ILabEmrLabelGateway
{
    Task<LabEmrLabelGatewayResult> SyncHasilLab(
        LabEmrLabelSyncPayload payload,
        CancellationToken cancellationToken = default);

    Task<LabEmrLabelGatewayResult> SyncHasilLab(
        string payloadJson,
        CancellationToken cancellationToken = default);
}
