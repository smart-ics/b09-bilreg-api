using Bilreg.Application.BrmContext.BrmMasterFeature;
using Bilreg.Application.BrmContext.MorbiditasFeature;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuna.Lib.ActionResultHelper;

namespace Bilreg.Api.Controllers.BrmContext.MorbiditasFeature;

[Route("api/brm/morbiditas")]
[ApiController]
[Authorize]
public class MorbiditasController : ControllerBase
{
    private readonly IMediator _mediator;

    public MorbiditasController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateMorbiditasCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpGet("worklist")]
    public async Task<IActionResult> ListPasien(
        [FromQuery] string tglYmd,
        [FromQuery] string? layananId = null,
        [FromQuery] string? dokterId = null,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new ListMorbiditasPasienQuery(tglYmd, layananId, dokterId), ct));

    [HttpGet("periode/{tgl1}/{tgl2}")]
    public async Task<IActionResult> ListByPeriode(
        string tgl1,
        string tgl2,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new ListMorbiditasByPeriodeQuery(tgl1, tgl2), ct));

    [HttpGet("{regId}")]
    public async Task<IActionResult> GetByRegId(string regId, CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new GetMorbiditasByRegIdQuery(regId), ct));

    [HttpGet("{regId}/doctor-diagnosis")]
    public async Task<IActionResult> GetDoctorDiagnosis(string regId, CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new GetDoctorDiagnosisQuery(regId), ct));

    [HttpGet("chart/{chartId}")]
    public async Task<IActionResult> GetChart(string chartId, CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new GetChartQuery(chartId), ct));

    [HttpPatch("discharge")]
    public async Task<IActionResult> AddDischarge(
        [FromBody] AddMorbiditasDischargeCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpPatch("procedure")]
    public async Task<IActionResult> AddProcedure(
        [FromBody] AddMorbiditasProcedureCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpPatch("additionalCare")]
    public async Task<IActionResult> AddAdditionalCare(
        [FromBody] AddMorbiditasAdditionalCareCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpPatch("maternal")]
    public async Task<IActionResult> AddMaternal(
        [FromBody] AddMorbiditasMaternalCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpPatch("neonatal")]
    public async Task<IActionResult> AddNeonatal(
        [FromBody] AddMorbiditasNeonatalCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpPut("layanan")]
    public async Task<IActionResult> SetLayanan(
        [FromBody] SetMorbiditasLayananCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpPatch("diag/reguler")]
    public async Task<IActionResult> AddDiagReguler(
        [FromBody] AddMorbiditasDiagRegulerCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpPatch("diag/detail-site")]
    public async Task<IActionResult> AddDiagRegulerDetailSite(
        [FromBody] AddMorbiditasDiagRegulerDetailSiteCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpPatch("diag/kecelakaan")]
    public async Task<IActionResult> AddDiagKecelakaan(
        [FromBody] AddMorbiditasDiagKecelakaanCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpPatch("diag/neoplasma")]
    public async Task<IActionResult> AddDiagNeoplasma(
        [FromBody] AddMorbiditasDiagNeoplasmaCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpPatch("diag/dagger")]
    public async Task<IActionResult> AddDiagDagger(
        [FromBody] AddMorbiditasDiagDaggerCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpPatch("diag/dagger-optional")]
    public async Task<IActionResult> AddDiagDaggerOptional(
        [FromBody] AddMorbiditasDiagDaggerOptionalCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpPatch("diag/ketunaan")]
    public async Task<IActionResult> AddDiagKetunaan(
        [FromBody] AddMorbiditasDiagKetunaanCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpDelete("diag")]
    public async Task<IActionResult> DeleteDiag(
        [FromBody] DeleteMorbiditasDiagCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpPut("diag/set-urut")]
    public async Task<IActionResult> SetDiagUrut(
        [FromBody] SetMorbiditasDiagUrutCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpPut("verify")]
    public async Task<IActionResult> Verify(
        [FromBody] VerifyMorbiditasCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpPut("unlock")]
    public async Task<IActionResult> Unlock(
        [FromBody] UnlockMorbiditasCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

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
