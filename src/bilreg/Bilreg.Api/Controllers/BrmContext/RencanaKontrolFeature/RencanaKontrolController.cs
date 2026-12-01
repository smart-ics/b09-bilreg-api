using Bilreg.Application.BrmContext.BrmMasterFeature;
using Bilreg.Application.BrmContext.RencanaKontrolFeature;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuna.Lib.ActionResultHelper;

namespace Bilreg.Api.Controllers.BrmContext.RencanaKontrolFeature;

[Route("api/brm/rencana-kontrol")]
[ApiController]
[Authorize]
public class RencanaKontrolController : ControllerBase
{
    private readonly IMediator _mediator;

    public RencanaKontrolController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("pasien/{pasienId}")]
    public async Task<IActionResult> ListRencanaKontrol(string pasienId, CancellationToken ct = default)
        => ToActionResult(await _mediator.Send(new ListRencanaKontrolQuery(pasienId), ct));

    [HttpPatch("eoc-type")]
    public async Task<IActionResult> PatchEocType(
        [FromBody] PatchRencanaKontrolEocCommand command,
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
