using Bilreg.Application.RadContext.RadJadwalFeature;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nuna.Lib.ActionResultHelper;

namespace Bilreg.Api.Controllers.RadContext;

[Route("api/rad/schedule-param")]
[ApiController]
[Authorize]
public class RadScheduleParamController : ControllerBase
{
    private readonly IMediator _mediator;

    public RadScheduleParamController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? modality = null,
        [FromQuery] bool activeOnly = true,
        CancellationToken ct = default)
    {
        var response = await _mediator.Send(new RadScheduleParamListQuery(modality, activeOnly), ct);
        return Ok(new JSendOk(response));
    }

    [HttpGet("resolve")]
    public async Task<IActionResult> Resolve(
        [FromQuery] string modality,
        [FromQuery] string? tarifId = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(modality))
            return BadRequest(new JSendFail("Parameter modality wajib diisi."));

        var response = await _mediator.Send(new RadScheduleParamResolveQuery(modality, tarifId), ct);
        return Ok(new JSendOk(response));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Get(string id, CancellationToken ct = default)
    {
        var response = await _mediator.Send(new RadScheduleParamGetQuery(id), ct);
        if (response is null)
            return NotFound(new JSendFail($"Parameter penjadwalan '{id}' tidak ditemukan."));

        return Ok(new JSendOk(response));
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] RadScheduleParamCreateCmd cmd,
        CancellationToken ct = default)
    {
        var response = await _mediator.Send(cmd, ct);
        return Ok(new JSendOk(response));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateRadScheduleParamRequest req,
        CancellationToken ct = default)
    {
        var cmd = new RadScheduleParamUpdateCmd(
            id,
            req.Modality,
            req.TarifId,
            req.TarifName,
            req.DurationMinutes,
            req.TurnaroundBufferMinutes,
            req.PreparationNotes,
            req.LabRequirements,
            req.IsActive,
            req.UserId);
        var response = await _mediator.Send(cmd, ct);
        return Ok(new JSendOk(response));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        await _mediator.Send(new RadScheduleParamDeleteCmd(id), ct);
        return Ok(new JSendOk(new { message = "Parameter penjadwalan berhasil dihapus." }));
    }

    public record UpdateRadScheduleParamRequest(
        string Modality,
        string? TarifId,
        string? TarifName,
        int DurationMinutes,
        int TurnaroundBufferMinutes,
        string? PreparationNotes,
        string? LabRequirements,
        bool IsActive,
        string UserId);
}
