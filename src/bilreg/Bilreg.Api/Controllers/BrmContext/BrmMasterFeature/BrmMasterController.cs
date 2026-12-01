using Bilreg.Application.BrmContext.BrmMasterFeature;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuna.Lib.ActionResultHelper;

namespace Bilreg.Api.Controllers.BrmContext.BrmMasterFeature;

[Route("api/brm/master")]
[ApiController]
[Authorize]
public class BrmMasterController : ControllerBase
{
    private readonly IMediator _mediator;

    public BrmMasterController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpPost("icd10/search")]
    public async Task<IActionResult> SearchIcd10([FromBody] BrmSearchKeywordRequest request, CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmSearchIcd10Query(request?.Keyword ?? string.Empty), ct));

    [HttpGet("icd10/{id}")]
    public async Task<IActionResult> GetIcd10(string id, CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmGetIcd10Query(id), ct));

    [HttpPost("icd9cm/search")]
    public async Task<IActionResult> SearchIcd9Cm([FromBody] BrmSearchKeywordRequest request, CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmSearchIcd9CmQuery(request?.Keyword ?? string.Empty), ct));

    [HttpGet("icd9cm/{id}")]
    public async Task<IActionResult> GetIcd9Cm(string id, CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmGetIcd9CmQuery(id), ct));

    [HttpGet("keadaan-keluar-dk")]
    public async Task<IActionResult> ListKeadaanKeluarDk(CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmListKeadaanKeluarDkQuery(), ct));

    [HttpGet("cara-keluar-dk")]
    public async Task<IActionResult> ListCaraKeluarDk(CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmListCaraKeluarDkQuery(), ct));

    [HttpGet("tempat-lahir-dk")]
    public async Task<IActionResult> ListTempatLahirDk(CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmListTempatLahirDkQuery(), ct));

    [HttpGet("sebab-mati")]
    public async Task<IActionResult> ListSebabMati(CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmListSebabMatiQuery(), ct));

    [HttpGet("alasan-pulang-paksa")]
    public async Task<IActionResult> ListAlasanPulangPaksa(CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmListAlasanPulangPaksaQuery(), ct));

    [HttpGet("cara-lahir-dk")]
    public async Task<IActionResult> ListCaraLahirDk(CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmListCaraLahirDkQuery(), ct));

    [HttpGet("pembantu-persalinan-dk")]
    public async Task<IActionResult> ListPembantuPersalinanDk(CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmListPembantuPersalinanDkQuery(), ct));

    [HttpGet("sebab-abortus-dk")]
    public async Task<IActionResult> ListSebabAbortusDk(CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmListSebabAbortusDkQuery(), ct));

    [HttpGet("keadaan-lahir-dk")]
    public async Task<IActionResult> ListKeadaanLahirDk(CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmListKeadaanLahirDkQuery(), ct));

    [HttpGet("jenis-lahir-kembar-dk")]
    public async Task<IActionResult> ListJenisLahirKembarDk(CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmListJenisLahirKembarDkQuery(), ct));

    [HttpGet("periode-bayi-mati-dk")]
    public async Task<IActionResult> ListPeriodeBayiMatiDk(CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmListPeriodeBayiMatiDkQuery(), ct));

    [HttpGet("infectious")]
    public async Task<IActionResult> ListInfectious(CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmListInfectiousQuery(), ct));

    [HttpGet("icd-detail-site/{icdId}")]
    public async Task<IActionResult> ListIcdDetailSite(string icdId, CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmListIcdDetailSiteQuery(icdId), ct));

    [HttpGet("icd-detail-neoplasma")]
    public async Task<IActionResult> ListIcdDetailNeoplasma(CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmListIcdDetailNeoplasmaQuery(), ct));

    [HttpGet("jenis-layanan-non-inap")]
    public async Task<IActionResult> ListJenisLayananNonInap(CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmListJenisLayananNonInapQuery(), ct));

    [HttpGet("layanan-dk-ranap")]
    public async Task<IActionResult> ListLayananDkRanap(CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmListLayananDkRanapQuery(), ct));

    [HttpPost("snomed-ct/body-site/search")]
    public async Task<IActionResult> SearchSnomedBodySite([FromBody] BrmSearchKeywordRequest request, CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmSearchSnomedBodySiteQuery(request?.Keyword ?? string.Empty), ct));

    [HttpPost("snomed-ct/procedure-category/search")]
    public async Task<IActionResult> SearchSnomedProcedureCategory([FromBody] BrmSearchKeywordRequest request, CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmSearchSnomedProcedureCategoryQuery(request?.Keyword ?? string.Empty), ct));

    [HttpGet("eoc-type")]
    public async Task<IActionResult> ListEocType(CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new BrmListEocTypeQuery(), ct));

    private IActionResult ToActionResult<T>(BrmGatewayResult<T> result)
    {
        if (result.Success)
            return Ok(new JSendOk(result.Data!));

        var statusCode = result.StatusCode is >= 400 and < 600
            ? result.StatusCode
            : StatusCodes.Status502BadGateway;
        var jsendStatus = statusCode >= 500 ? "error" : "fail";
        return StatusCode(statusCode, new JSend(statusCode, jsendStatus, result.ErrorMessage ?? "Upstream error"));
    }
}
