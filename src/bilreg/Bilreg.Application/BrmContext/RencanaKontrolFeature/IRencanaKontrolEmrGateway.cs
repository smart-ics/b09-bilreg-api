using Bilreg.Application.BrmContext.BrmMasterFeature;

namespace Bilreg.Application.BrmContext.RencanaKontrolFeature;

/// <summary>
/// Kontrak gateway integrasi dari Bilreg.Application ke EMR25 API untuk pengelolaan Rencana Kontrol / Episode of Care.
/// </summary>
public interface IRencanaKontrolEmrGateway
{
    Task<BrmGatewayResult<IEnumerable<BrmRencanaKontrolItemDto>>> ListByPasienId(string pasienId, CancellationToken ct = default);
    Task<BrmGatewayResult<string>> PatchEocType(PatchRencanaKontrolEocRequest request, CancellationToken ct = default);
}
