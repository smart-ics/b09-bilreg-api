namespace Bilreg.Application.BrmContext.BrmMasterFeature;

/// <summary>
/// Kontrak gateway integrasi dari Bilreg.Application ke EMR25 API untuk data master kodifikasi dan morbiditas.
/// </summary>
public interface IBrmMasterEmrGateway
{
    Task<BrmGatewayResult<IEnumerable<BrmIcd10Dto>>> SearchIcd10(string keyword, CancellationToken ct = default);
    Task<BrmGatewayResult<BrmIcd10Dto>> GetIcd10(string id, CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmIcd9CmDto>>> SearchIcd9Cm(string keyword, CancellationToken ct = default);
    Task<BrmGatewayResult<BrmIcd9CmDto>> GetIcd9Cm(string id, CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmKeadaanKeluarDkDto>>> ListKeadaanKeluarDk(CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmCaraKeluarDkDto>>> ListCaraKeluarDk(CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmTempatLahirDkDto>>> ListTempatLahirDk(CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmSebabMatiDto>>> ListSebabMati(CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmAlasanPulangPaksaDto>>> ListAlasanPulangPaksa(CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmCaraLahirDkDto>>> ListCaraLahirDk(CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmPembantuPersalinanDkDto>>> ListPembantuPersalinanDk(CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmSebabAbortusDkDto>>> ListSebabAbortusDk(CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmKeadaanLahirDkDto>>> ListKeadaanLahirDk(CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmJenisLahirKembarDkDto>>> ListJenisLahirKembarDk(CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmPeriodeBayiMatiDkDto>>> ListPeriodeBayiMatiDk(CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmInfectiousDto>>> ListInfectious(CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmIcdDetailSiteDto>>> ListIcdDetailSite(string icdId, CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmIcdDetailNeoplasmaDto>>> ListIcdDetailNeoplasma(CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmJenisLayananNonInapDto>>> ListJenisLayananNonInap(CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmLayananDkRanapDto>>> ListLayananDkRanap(CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmSnomedBodySiteDto>>> SearchSnomedBodySite(string keyword, CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmSnomedProcedureCategoryDto>>> SearchSnomedProcedureCategory(string keyword, CancellationToken ct = default);
    Task<BrmGatewayResult<IEnumerable<BrmEocTypeDto>>> ListEocType(CancellationToken ct = default);
}
