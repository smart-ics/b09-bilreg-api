using System.Text.Json;
using Bilreg.Application.BrmContext.BrmMasterFeature;

namespace Bilreg.Application.BrmContext.DiagnosisSnomedFeature;

/// <summary>
/// Kontrak gateway integrasi dari Bilreg.Application ke EMR25 API untuk pengelolaan SNOMED CT Procedure.
/// </summary>
public interface IDiagnosisSnomedEmrGateway
{
    Task<BrmGatewayResult<IEnumerable<BrmSnomedProcedureItemDto>>> ListByRegId(string regId, CancellationToken ct = default);
    Task<BrmGatewayResult<JsonElement?>> Add(AddSnomedProcedureRequest request, CancellationToken ct = default);
    Task<BrmGatewayResult<string>> Remove(RemoveSnomedProcedureRequest request, CancellationToken ct = default);
    Task<BrmGatewayResult<string>> SetUrut(SnomedProcedureSetUrutRequest request, CancellationToken ct = default);
}
