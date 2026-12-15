using Bilreg.Api.Authorization;
using Bilreg.Application.PurchaseContext.ReturBeliFeature.UseCases;
using Bilreg.Application.Shared;
using Bilreg.Domain.PurchaseContext.ReturBeliFeature;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nuna.Lib.ActionResultHelper;

namespace Bilreg.Api.Controllers.PurchaseContext.ReturBeliFeature;

/// <summary>
/// HTTP request body untuk endpoint PUT pembaruan draf Retur Beli.
/// Identitas dokumen diambil dari route dan identitas aktor dari konteks
/// terautentikasi, sehingga body tidak memuat ReturBeliId/UserId.
/// </summary>
public record ReturBeliUpdateDraftRequest(
    string SupplierId,
    string GudangId,
    string AlasanRetur,
    KompensasiReturEnum Kompensasi,
    IEnumerable<ReturBeliItemCommand> Items,
    string? DoReffId = null,
    decimal Pembulatan = 0m,
    DateTime? ReturBeliDate = null);

[Route("api/purchase/retur-beli")]
[ApiController]
[Authorize]
public class ReturBeliController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ICurrentUserContext _currentUserContext;

    public ReturBeliController(IMediator mediator, ICurrentUserContext currentUserContext)
    {
        _mediator = mediator;
        _currentUserContext = currentUserContext;
    }

    [HttpPost("draft")]
    public async Task<IActionResult> CreateDraft([FromBody] ReturBeliCreateDraftCommand cmd)
    {
        var effectiveCmd = cmd with { UserId = _currentUserContext.GetActorUserId() };
        var response = await _mediator.Send(effectiveCmd);
        return Ok(new JSendOk(response));
    }

    [HttpPut("draft/{id}")]
    public async Task<IActionResult> UpdateDraft(string id, [FromBody] ReturBeliUpdateDraftRequest request)
    {
        var effectiveCmd = new ReturBeliUpdateDraftCommand(
            ReturBeliId: id,
            SupplierId: request.SupplierId,
            GudangId: request.GudangId,
            AlasanRetur: request.AlasanRetur,
            Kompensasi: request.Kompensasi,
            UserId: _currentUserContext.GetActorUserId(),
            Items: request.Items,
            DoReffId: request.DoReffId,
            Pembulatan: request.Pembulatan,
            ReturBeliDate: request.ReturBeliDate);
        var response = await _mediator.Send(effectiveCmd);
        return Ok(new JSendOk(response));
    }

    [HttpPost("void-draft")]
    public async Task<IActionResult> VoidDraft([FromBody] ReturBeliVoidDraftCommand cmd)
    {
        var effectiveCmd = cmd with { UserId = _currentUserContext.GetActorUserId() };
        var response = await _mediator.Send(effectiveCmd);
        return Ok(new JSendOk(response));
    }

    [HttpPost("confirm")]
    [Authorize(Policy = ReturBeliSupervisorPolicies.PolicyName)]
    public async Task<IActionResult> Confirm([FromBody] ReturBeliConfirmCommand cmd)
    {
        var effectiveCmd = cmd with { UserId = _currentUserContext.GetActorUserId() };
        var response = await _mediator.Send(effectiveCmd);
        return Ok(new JSendOk(response));
    }

    [HttpPost("direct-confirm")]
    [Authorize(Policy = ReturBeliSupervisorPolicies.PolicyName)]
    public async Task<IActionResult> DirectConfirm([FromBody] ReturBeliDirectConfirmCommand cmd)
    {
        var effectiveCmd = cmd with { UserId = _currentUserContext.GetActorUserId() };
        var response = await _mediator.Send(effectiveCmd);
        return Ok(new JSendOk(response));
    }

    [HttpPost("void-confirmed")]
    [Authorize(Policy = ReturBeliSupervisorPolicies.PolicyName)]
    public async Task<IActionResult> VoidConfirmed([FromBody] ReturBeliVoidConfirmedCommand cmd)
    {
        var effectiveCmd = cmd with { UserId = _currentUserContext.GetActorUserId() };
        var response = await _mediator.Send(effectiveCmd);
        return Ok(new JSendOk(response));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Get(string id)
    {
        var query = new ReturBeliGetQuery(id);
        var response = await _mediator.Send(query);
        return Ok(new JSendOk(response));
    }

    [HttpGet]
    public async Task<IActionResult> ListByPeriode([FromQuery] string tglAwal, [FromQuery] string tglAkhir)
    {
        var query = new ReturBeliListByPeriodeQuery(tglAwal, tglAkhir);
        var response = await _mediator.Send(query);
        return Ok(new JSendOk(response));
    }

    [HttpGet("stok-kandidat")]
    public async Task<IActionResult> ListStokKandidat(
        [FromQuery] string layananId,
        [FromQuery] string? search = null,
        [FromQuery] int limit = 100)
    {
        var query = new ReturBeliListStokKandidatQuery(layananId, search, limit);
        var response = await _mediator.Send(query);
        return Ok(new JSendOk(response));
    }

    [HttpGet("confirmed-do")]
    public async Task<IActionResult> ListConfirmedDo(
        [FromQuery] string? supplierId = null,
        [FromQuery] string? layananId = null,
        [FromQuery] string? search = null,
        [FromQuery] string? tglAwal = null,
        [FromQuery] string? tglAkhir = null,
        [FromQuery] int limit = 50)
    {
        var query = new ReturBeliListConfirmedDoQuery(
            supplierId,
            layananId,
            search,
            tglAwal,
            tglAkhir,
            limit);
        var response = await _mediator.Send(query);
        return Ok(new JSendOk(response));
    }
}
