using System.Text.Json;
using Bilreg.Application.BrmContext.BrmMasterFeature;

namespace Bilreg.Application.BrmContext.MorbiditasFeature;

/// <summary>
/// Gateway interface untuk meneruskan operasi rekaman morbiditas ke layanan EMR25 API.
/// </summary>
public interface IMorbiditasEmrGateway
{
    Task<BrmGatewayResult<string>> Create(BrmMorbiditasCreateRequest request, CancellationToken ct = default);
    Task<BrmGatewayResult<BrmMorbiditasGetDto>> GetByRegId(string regId, CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmMorbiditasPasienListItemDto>>> ListPasien(string tglYmd, string? layananId = null, string? dokterId = null, CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmMorbiditasListItemDto>>> ListByPeriode(string tgl1, string tgl2, CancellationToken ct = default);

    Task<BrmGatewayResult<string>> AddDischarge(BrmMorbiditasDischargeRequest request, CancellationToken ct = default);
    Task<BrmGatewayResult<string>> AddProcedure(BrmMorbiditasProcedureRequest request, CancellationToken ct = default);
    Task<BrmGatewayResult<string>> AddAdditionalCare(BrmMorbiditasAdditionalCareRequest request, CancellationToken ct = default);
    Task<BrmGatewayResult<string>> AddMaternal(BrmMorbiditasMaternalRequest request, CancellationToken ct = default);
    Task<BrmGatewayResult<string>> AddNeonatal(BrmMorbiditasNeonatalRequest request, CancellationToken ct = default);
    Task<BrmGatewayResult<string>> SetLayanan(BrmMorbiditasSetLayananRequest request, CancellationToken ct = default);

    Task<BrmGatewayResult<string>> AddDiagReguler(BrmMorbiditasAddDiagRegulerRequest request, CancellationToken ct = default);
    Task<BrmGatewayResult<string>> AddDiagRegulerDetailSite(BrmMorbiditasAddDiagRegulerDetailSiteRequest request, CancellationToken ct = default);
    Task<BrmGatewayResult<string>> AddDiagKecelakaan(BrmMorbiditasAddDiagKecelakaanRequest request, CancellationToken ct = default);
    Task<BrmGatewayResult<string>> AddDiagNeoplasma(BrmMorbiditasAddDiagNeoplasmaRequest request, CancellationToken ct = default);
    Task<BrmGatewayResult<string>> AddDiagDagger(BrmMorbiditasAddDiagDaggerRequest request, CancellationToken ct = default);
    Task<BrmGatewayResult<string>> AddDiagDaggerOptional(BrmMorbiditasAddDiagDaggerOptionalRequest request, CancellationToken ct = default);
    Task<BrmGatewayResult<string>> AddDiagKetunaan(BrmMorbiditasAddDiagKetunaanRequest request, CancellationToken ct = default);
    Task<BrmGatewayResult<string>> DeleteDiag(BrmMorbiditasDeleteDiagRequest request, CancellationToken ct = default);
    Task<BrmGatewayResult<string>> SetDiagUrut(BrmMorbiditasDiagSetUrutRequest request, CancellationToken ct = default);

    Task<BrmGatewayResult<string>> Verify(BrmMorbiditasVerifyRequest request, CancellationToken ct = default);
    Task<BrmGatewayResult<string>> Unlock(BrmMorbiditasUnlockRequest request, CancellationToken ct = default);

    Task<BrmGatewayResult<JsonElement?>> GetDoctorDiagnosis(string regId, CancellationToken ct = default);
    Task<BrmGatewayResult<JsonElement?>> GetChart(string chartId, CancellationToken ct = default);
}
