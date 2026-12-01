using MediatR;

namespace Bilreg.Application.BrmContext.BrmMasterFeature;

public record BrmSearchIcd10Query(string Keyword) : IRequest<BrmGatewayResult<IEnumerable<BrmIcd10Dto>>>;
public record BrmGetIcd10Query(string Id) : IRequest<BrmGatewayResult<BrmIcd10Dto>>;
public record BrmSearchIcd9CmQuery(string Keyword) : IRequest<BrmGatewayResult<IEnumerable<BrmIcd9CmDto>>>;
public record BrmGetIcd9CmQuery(string Id) : IRequest<BrmGatewayResult<BrmIcd9CmDto>>;
public record BrmListKeadaanKeluarDkQuery : IRequest<BrmGatewayResult<IEnumerable<BrmKeadaanKeluarDkDto>>>;
public record BrmListCaraKeluarDkQuery : IRequest<BrmGatewayResult<IEnumerable<BrmCaraKeluarDkDto>>>;
public record BrmListTempatLahirDkQuery : IRequest<BrmGatewayResult<IEnumerable<BrmTempatLahirDkDto>>>;
public record BrmListSebabMatiQuery : IRequest<BrmGatewayResult<IEnumerable<BrmSebabMatiDto>>>;
public record BrmListAlasanPulangPaksaQuery : IRequest<BrmGatewayResult<IEnumerable<BrmAlasanPulangPaksaDto>>>;
public record BrmListCaraLahirDkQuery : IRequest<BrmGatewayResult<IEnumerable<BrmCaraLahirDkDto>>>;
public record BrmListPembantuPersalinanDkQuery : IRequest<BrmGatewayResult<IEnumerable<BrmPembantuPersalinanDkDto>>>;
public record BrmListSebabAbortusDkQuery : IRequest<BrmGatewayResult<IEnumerable<BrmSebabAbortusDkDto>>>;
public record BrmListKeadaanLahirDkQuery : IRequest<BrmGatewayResult<IEnumerable<BrmKeadaanLahirDkDto>>>;
public record BrmListJenisLahirKembarDkQuery : IRequest<BrmGatewayResult<IEnumerable<BrmJenisLahirKembarDkDto>>>;
public record BrmListPeriodeBayiMatiDkQuery : IRequest<BrmGatewayResult<IEnumerable<BrmPeriodeBayiMatiDkDto>>>;
public record BrmListInfectiousQuery : IRequest<BrmGatewayResult<IEnumerable<BrmInfectiousDto>>>;
public record BrmListIcdDetailSiteQuery(string IcdId) : IRequest<BrmGatewayResult<IEnumerable<BrmIcdDetailSiteDto>>>;
public record BrmListIcdDetailNeoplasmaQuery : IRequest<BrmGatewayResult<IEnumerable<BrmIcdDetailNeoplasmaDto>>>;
public record BrmListJenisLayananNonInapQuery : IRequest<BrmGatewayResult<IEnumerable<BrmJenisLayananNonInapDto>>>;
public record BrmListLayananDkRanapQuery : IRequest<BrmGatewayResult<IEnumerable<BrmLayananDkRanapDto>>>;
public record BrmSearchSnomedBodySiteQuery(string Keyword) : IRequest<BrmGatewayResult<IEnumerable<BrmSnomedBodySiteDto>>>;
public record BrmSearchSnomedProcedureCategoryQuery(string Keyword) : IRequest<BrmGatewayResult<IEnumerable<BrmSnomedProcedureCategoryDto>>>;
public record BrmListEocTypeQuery : IRequest<BrmGatewayResult<IEnumerable<BrmEocTypeDto>>>;

public class BrmMasterQueryHandlers(IBrmMasterEmrGateway gateway)
    : IRequestHandler<BrmSearchIcd10Query, BrmGatewayResult<IEnumerable<BrmIcd10Dto>>>,
      IRequestHandler<BrmGetIcd10Query, BrmGatewayResult<BrmIcd10Dto>>,
      IRequestHandler<BrmSearchIcd9CmQuery, BrmGatewayResult<IEnumerable<BrmIcd9CmDto>>>,
      IRequestHandler<BrmGetIcd9CmQuery, BrmGatewayResult<BrmIcd9CmDto>>,
      IRequestHandler<BrmListKeadaanKeluarDkQuery, BrmGatewayResult<IEnumerable<BrmKeadaanKeluarDkDto>>>,
      IRequestHandler<BrmListCaraKeluarDkQuery, BrmGatewayResult<IEnumerable<BrmCaraKeluarDkDto>>>,
      IRequestHandler<BrmListTempatLahirDkQuery, BrmGatewayResult<IEnumerable<BrmTempatLahirDkDto>>>,
      IRequestHandler<BrmListSebabMatiQuery, BrmGatewayResult<IEnumerable<BrmSebabMatiDto>>>,
      IRequestHandler<BrmListAlasanPulangPaksaQuery, BrmGatewayResult<IEnumerable<BrmAlasanPulangPaksaDto>>>,
      IRequestHandler<BrmListCaraLahirDkQuery, BrmGatewayResult<IEnumerable<BrmCaraLahirDkDto>>>,
      IRequestHandler<BrmListPembantuPersalinanDkQuery, BrmGatewayResult<IEnumerable<BrmPembantuPersalinanDkDto>>>,
      IRequestHandler<BrmListSebabAbortusDkQuery, BrmGatewayResult<IEnumerable<BrmSebabAbortusDkDto>>>,
      IRequestHandler<BrmListKeadaanLahirDkQuery, BrmGatewayResult<IEnumerable<BrmKeadaanLahirDkDto>>>,
      IRequestHandler<BrmListJenisLahirKembarDkQuery, BrmGatewayResult<IEnumerable<BrmJenisLahirKembarDkDto>>>,
      IRequestHandler<BrmListPeriodeBayiMatiDkQuery, BrmGatewayResult<IEnumerable<BrmPeriodeBayiMatiDkDto>>>,
      IRequestHandler<BrmListInfectiousQuery, BrmGatewayResult<IEnumerable<BrmInfectiousDto>>>,
      IRequestHandler<BrmListIcdDetailSiteQuery, BrmGatewayResult<IEnumerable<BrmIcdDetailSiteDto>>>,
      IRequestHandler<BrmListIcdDetailNeoplasmaQuery, BrmGatewayResult<IEnumerable<BrmIcdDetailNeoplasmaDto>>>,
      IRequestHandler<BrmListJenisLayananNonInapQuery, BrmGatewayResult<IEnumerable<BrmJenisLayananNonInapDto>>>,
      IRequestHandler<BrmListLayananDkRanapQuery, BrmGatewayResult<IEnumerable<BrmLayananDkRanapDto>>>,
      IRequestHandler<BrmSearchSnomedBodySiteQuery, BrmGatewayResult<IEnumerable<BrmSnomedBodySiteDto>>>,
      IRequestHandler<BrmSearchSnomedProcedureCategoryQuery, BrmGatewayResult<IEnumerable<BrmSnomedProcedureCategoryDto>>>,
      IRequestHandler<BrmListEocTypeQuery, BrmGatewayResult<IEnumerable<BrmEocTypeDto>>>
{
    public Task<BrmGatewayResult<IEnumerable<BrmIcd10Dto>>> Handle(BrmSearchIcd10Query request, CancellationToken ct)
        => gateway.SearchIcd10(request.Keyword, ct);

    public Task<BrmGatewayResult<BrmIcd10Dto>> Handle(BrmGetIcd10Query request, CancellationToken ct)
        => gateway.GetIcd10(request.Id, ct);

    public Task<BrmGatewayResult<IEnumerable<BrmIcd9CmDto>>> Handle(BrmSearchIcd9CmQuery request, CancellationToken ct)
        => gateway.SearchIcd9Cm(request.Keyword, ct);

    public Task<BrmGatewayResult<BrmIcd9CmDto>> Handle(BrmGetIcd9CmQuery request, CancellationToken ct)
        => gateway.GetIcd9Cm(request.Id, ct);

    public Task<BrmGatewayResult<IEnumerable<BrmKeadaanKeluarDkDto>>> Handle(BrmListKeadaanKeluarDkQuery request, CancellationToken ct)
        => gateway.ListKeadaanKeluarDk(ct);

    public Task<BrmGatewayResult<IEnumerable<BrmCaraKeluarDkDto>>> Handle(BrmListCaraKeluarDkQuery request, CancellationToken ct)
        => gateway.ListCaraKeluarDk(ct);

    public Task<BrmGatewayResult<IEnumerable<BrmTempatLahirDkDto>>> Handle(BrmListTempatLahirDkQuery request, CancellationToken ct)
        => gateway.ListTempatLahirDk(ct);

    public Task<BrmGatewayResult<IEnumerable<BrmSebabMatiDto>>> Handle(BrmListSebabMatiQuery request, CancellationToken ct)
        => gateway.ListSebabMati(ct);

    public Task<BrmGatewayResult<IEnumerable<BrmAlasanPulangPaksaDto>>> Handle(BrmListAlasanPulangPaksaQuery request, CancellationToken ct)
        => gateway.ListAlasanPulangPaksa(ct);

    public Task<BrmGatewayResult<IEnumerable<BrmCaraLahirDkDto>>> Handle(BrmListCaraLahirDkQuery request, CancellationToken ct)
        => gateway.ListCaraLahirDk(ct);

    public Task<BrmGatewayResult<IEnumerable<BrmPembantuPersalinanDkDto>>> Handle(BrmListPembantuPersalinanDkQuery request, CancellationToken ct)
        => gateway.ListPembantuPersalinanDk(ct);

    public Task<BrmGatewayResult<IEnumerable<BrmSebabAbortusDkDto>>> Handle(BrmListSebabAbortusDkQuery request, CancellationToken ct)
        => gateway.ListSebabAbortusDk(ct);

    public Task<BrmGatewayResult<IEnumerable<BrmKeadaanLahirDkDto>>> Handle(BrmListKeadaanLahirDkQuery request, CancellationToken ct)
        => gateway.ListKeadaanLahirDk(ct);

    public Task<BrmGatewayResult<IEnumerable<BrmJenisLahirKembarDkDto>>> Handle(BrmListJenisLahirKembarDkQuery request, CancellationToken ct)
        => gateway.ListJenisLahirKembarDk(ct);

    public Task<BrmGatewayResult<IEnumerable<BrmPeriodeBayiMatiDkDto>>> Handle(BrmListPeriodeBayiMatiDkQuery request, CancellationToken ct)
        => gateway.ListPeriodeBayiMatiDk(ct);

    public Task<BrmGatewayResult<IEnumerable<BrmInfectiousDto>>> Handle(BrmListInfectiousQuery request, CancellationToken ct)
        => gateway.ListInfectious(ct);

    public Task<BrmGatewayResult<IEnumerable<BrmIcdDetailSiteDto>>> Handle(BrmListIcdDetailSiteQuery request, CancellationToken ct)
        => gateway.ListIcdDetailSite(request.IcdId, ct);

    public Task<BrmGatewayResult<IEnumerable<BrmIcdDetailNeoplasmaDto>>> Handle(BrmListIcdDetailNeoplasmaQuery request, CancellationToken ct)
        => gateway.ListIcdDetailNeoplasma(ct);

    public Task<BrmGatewayResult<IEnumerable<BrmJenisLayananNonInapDto>>> Handle(BrmListJenisLayananNonInapQuery request, CancellationToken ct)
        => gateway.ListJenisLayananNonInap(ct);

    public Task<BrmGatewayResult<IEnumerable<BrmLayananDkRanapDto>>> Handle(BrmListLayananDkRanapQuery request, CancellationToken ct)
        => gateway.ListLayananDkRanap(ct);

    public Task<BrmGatewayResult<IEnumerable<BrmSnomedBodySiteDto>>> Handle(BrmSearchSnomedBodySiteQuery request, CancellationToken ct)
        => gateway.SearchSnomedBodySite(request.Keyword, ct);

    public Task<BrmGatewayResult<IEnumerable<BrmSnomedProcedureCategoryDto>>> Handle(BrmSearchSnomedProcedureCategoryQuery request, CancellationToken ct)
        => gateway.SearchSnomedProcedureCategory(request.Keyword, ct);

    public Task<BrmGatewayResult<IEnumerable<BrmEocTypeDto>>> Handle(BrmListEocTypeQuery request, CancellationToken ct)
        => gateway.ListEocType(ct);
}
