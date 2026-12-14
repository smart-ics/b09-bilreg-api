using Bilreg.Api.Authorization;
using Bilreg.Application.LabContext.ConfigFeature;
using Bilreg.Application.Shared;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nuna.Lib.ActionResultHelper;

namespace Bilreg.Api.Controllers.LabContext.ConfigFeature;

public record ReplaceLabConfigRequest(IReadOnlyList<string>? Values = null);

[ApiController]
[Authorize]
[Route("api/v1/lab-config")]
public class LabConfigController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ICurrentUserContext _user;

    public LabConfigController(IMediator mediator, ICurrentUserContext user)
    {
        _mediator = mediator;
        _user = user;
    }

    [HttpGet("{configKey}")]
    public async Task<IActionResult> GetByKey([FromRoute] string configKey)
    {
        var result = await _mediator.Send(new GetLabConfigQry(configKey));
        return Ok(new JSendOk(result));
    }

    [HttpPut("{configKey}")]
    [Authorize(Policy = LabConfigPolicies.PolicyName)]
    public async Task<IActionResult> ReplaceByKey(
        [FromRoute] string configKey,
        [FromBody] ReplaceLabConfigRequest request)
    {
        if (request is null)
            throw new ArgumentException("Request body wajib diisi.", nameof(request));

        var actor = _user.GetActorUserId();
        var result = await _mediator.Send(new ReplaceLabConfigCmd(
            ConfigKey: configKey,
            Values: request.Values ?? [],
            UserId: actor));

        return Ok(new JSendOk(result));
    }
}
