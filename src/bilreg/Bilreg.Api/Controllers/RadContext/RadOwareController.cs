using Bilreg.Application.RadContext.RadOwareFeature.UseCases;
using Bilreg.Infrastructure.LabContext.LabOwareFeature;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Nuna.Lib.ActionResultHelper;

namespace Bilreg.Api.Controllers.RadContext;

public record RadOwareStatusResponse(bool IsActive);

[Route("api/rad/oware")]
[Route("api/RadContext/RadOwareFeature")]
[ApiController]
[Authorize]
public class RadOwareController : ControllerBase
{
    private readonly IMediator _mediator;

    public RadOwareController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("status")]
    [AllowAnonymous]
    public IActionResult GetStatus([FromServices] IOptions<OwareOptions> options)
    {
        var opt = options.Value;
        return Ok(new JSendOk(new RadOwareStatusResponse(opt.IsConfiguredAndValid)));
    }

    [HttpGet("worklist")]
    public async Task<IActionResult> Worklist(
        [FromQuery] int? queueStatus,
        [FromQuery] string? searchTerm,
        [FromQuery] DateTime? date1,
        [FromQuery] DateTime? date2)
    {
        var response = await _mediator.Send(new RadOwareQueueWorklistQuery(
            queueStatus, searchTerm, date1, date2));
        return Ok(new JSendOk(response));
    }

    [HttpPost("enqueue")]
    public async Task<IActionResult> Enqueue([FromBody] RadOwareQueueEnqueueCmd cmd)
    {
        var response = await _mediator.Send(cmd);
        return Ok(new JSendOk(response));
    }

    [HttpPatch("retry")]
    public async Task<IActionResult> Retry([FromBody] RadOwareRetryCmd cmd)
    {
        var response = await _mediator.Send(cmd);
        return Ok(new JSendOk(response));
    }

    [HttpPost("process")]
    public async Task<IActionResult> Process(
        [FromQuery] int? batchSize,
        [FromQuery] string? userId)
    {
        var response = await _mediator.Send(new RadOwareQueueProcessCmd(batchSize, userId));
        return Ok(new JSendOk(response));
    }
}
