using Bilreg.Application.BrmContext.BrmMasterFeature;
using Bilreg.Application.BrmContext.DiagnosisSnomedFeature;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuna.Lib.ActionResultHelper;

namespace Bilreg.Api.Controllers.BrmContext.DiagnosisSnomedFeature;

[Route("api/brm/snomed-procedure")]
[ApiController]
[Authorize]
public class DiagnosisSnomedController : ControllerBase
{
    private readonly IMediator _mediator;

    public DiagnosisSnomedController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("reg/{regId}")]
    public async Task<IActionResult> ListSnomedProcedure(string regId, CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new ListSnomedProcedureQuery(regId), ct));

    [HttpPost]
    public async Task<IActionResult> AddSnomedProcedure(
        [FromBody] AddSnomedProcedureCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpPut("remove")]
    public async Task<IActionResult> RemoveSnomedProcedure(
        [FromBody] RemoveSnomedProcedureCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpPut("set-urut")]
    public async Task<IActionResult> SetUrut(
        [FromBody] SnomedProcedureSetUrutCommand command,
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
