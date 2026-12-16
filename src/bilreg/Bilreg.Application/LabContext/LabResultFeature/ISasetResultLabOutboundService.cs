namespace Bilreg.Application.LabContext.LabResultFeature;

public record SasetStageResult(bool IsSuccess, string? ErrorMessage = null);

public interface ISasetResultLabOutboundService
{
    Task<SasetStageResult> StageLabResultAsync(string icsId, CancellationToken cancellationToken = default);
}
