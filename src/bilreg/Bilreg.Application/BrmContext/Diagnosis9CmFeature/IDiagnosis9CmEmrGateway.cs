using Bilreg.Application.BrmContext.BrmMasterFeature;

namespace Bilreg.Application.BrmContext.Diagnosis9CmFeature;

/// <summary>
/// Kontrak gateway integrasi dari Bilreg.Application ke EMR25 API untuk pengelolaan tindakan ICD-9-CM.
/// </summary>
public interface IDiagnosis9CmEmrGateway
{
    Task<BrmGatewayResult<IEnumerable<BrmDiagnosis9CmItemDto>>> ListByRegId(string regId, CancellationToken ct = default);
    Task<BrmGatewayResult<BrmAddDiagnosis9CmResultDto>> Add(AddDiagnosis9CmRequest request, CancellationToken ct = default);
    Task<BrmGatewayResult<string>> Remove(RemoveDiagnosis9CmRequest request, CancellationToken ct = default);
    Task<BrmGatewayResult<string>> DeleteByRegId(DeleteRegDiagnosis9CmRequest request, CancellationToken ct = default);
    Task<BrmGatewayResult<string>> SetUrut(Diagnosis9CmSetUrutRequest request, CancellationToken ct = default);
}
