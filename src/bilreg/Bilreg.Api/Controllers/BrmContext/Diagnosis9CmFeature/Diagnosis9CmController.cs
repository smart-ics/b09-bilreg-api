using Bilreg.Application.BrmContext.BrmMasterFeature;
using Bilreg.Application.BrmContext.Diagnosis9CmFeature;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuna.Lib.ActionResultHelper;

namespace Bilreg.Api.Controllers.BrmContext.Diagnosis9CmFeature;

[Route("api/brm/diagnosis9cm")]
[ApiController]
[Authorize]
public class Diagnosis9CmController : ControllerBase
{
    private readonly IMediator _mediator;

    public Diagnosis9CmController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("reg/{id}")]
    public async Task<IActionResult> ListDiagnosis9Cm(string id, CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new ListDiagnosis9CmQuery(id), ct));

    [HttpPost]
    public async Task<IActionResult> AddDiagnosis9Cm(
        [FromBody] AddDiagnosis9CmCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpPut("remove")]
    public async Task<IActionResult> RemoveDiagnosis9Cm(
        [FromBody] RemoveDiagnosis9CmCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpDelete]
    public async Task<IActionResult> DeleteByRegId(
        [FromBody] DeleteRegDiagnosis9CmCommand command,
        CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(command, ct));

    [HttpPut("set-urut")]
    public async Task<IActionResult> SetUrut(
        [FromBody] Diagnosis9CmSetUrutCommand command,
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
