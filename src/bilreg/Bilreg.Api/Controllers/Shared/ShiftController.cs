using Bilreg.Application.Shared.ShiftFeature;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuna.Lib.ActionResultHelper;

namespace Bilreg.Api.Controllers.Shared;

[Route("api/shift")]
[ApiController]
[Authorize]
public class ShiftController : ControllerBase
{
    private readonly IMediator _mediator;

    public ShiftController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMasterShift()
    {
        var query = new GetMasterShiftQuery();
        var result = await _mediator.Send(query);
        return Ok(new JSendOk(result));
    }
}
