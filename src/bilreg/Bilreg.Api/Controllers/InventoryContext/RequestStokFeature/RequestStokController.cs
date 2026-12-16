using Bilreg.Application.InventoryContext.RequestStokFeature.UseCases;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nuna.Lib.ActionResultHelper;

namespace Bilreg.Api.Controllers.InventoryContext.RequestStokFeature;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class RequestStokController : ControllerBase
{
    private readonly IMediator _mediator;

    public RequestStokController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpPost("submit-batch")]
    public async Task<IActionResult> SubmitBatch([FromBody] RequestStokSubmitBatchCommand cmd)
    {
        var resolvedCmd = ResolveUserId(cmd, static (c, userId) => c with { UserId = userId }, c => c.UserId);
        var response = await _mediator.Send(resolvedCmd);
        return Ok(new JSendOk(response));
    }

    [HttpGet("layanan/{layananId}")]
    public async Task<IActionResult> ListByLayanan(string layananId, [FromQuery] bool openOnly = true)
    {
        var query = new RequestStokListByLayananQuery(layananId, openOnly);
        var response = await _mediator.Send(query);
        return Ok(new JSendOk(response));
    }

    [HttpGet("open")]
    public async Task<IActionResult> ListOpen()
    {
        var query = new RequestStokListOpenQuery();
        var response = await _mediator.Send(query);
        return Ok(new JSendOk(response));
    }

    [HttpPost("close")]
    public async Task<IActionResult> Close([FromBody] RequestStokCloseCommand cmd)
    {
        var resolvedCmd = ResolveUserId(cmd, static (c, userId) => c with { UserId = userId }, c => c.UserId);
        var response = await _mediator.Send(resolvedCmd);
        return Ok(new JSendOk(response));
    }

    private T ResolveUserId<T>(T cmd, Func<T, string, T> withUserId, Func<T, string> getUserId)
    {
        if (cmd is null || !string.IsNullOrWhiteSpace(getUserId(cmd)))
            return cmd;

        var claimUser = User?.Identity?.Name;
        return string.IsNullOrWhiteSpace(claimUser) ? cmd : withUserId(cmd, claimUser);
    }
}
