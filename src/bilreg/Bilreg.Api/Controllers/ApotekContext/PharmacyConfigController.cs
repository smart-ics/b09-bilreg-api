using Bilreg.Api.Authorization;
using Bilreg.Application.ApotekContext.ConfigFeature;
using Bilreg.Application.ApotekContext.Shared;
using Bilreg.Application.Shared;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nuna.Lib.ActionResultHelper;

namespace Bilreg.Api.Controllers.ApotekContext;

public record ReplaceAptConfigRequest(IReadOnlyList<string>? Values = null);

[ApiController]
[Authorize]
[Route("api/v1/pharmacy-config")]
public class PharmacyConfigController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ICurrentUserContext _user;

    public PharmacyConfigController(IMediator mediator, ICurrentUserContext user)
    {
        _mediator = mediator;
        _user = user;
    }

    [HttpGet("layanan-apotek")]
    public async Task<IActionResult> GetLayananApotek()
    {
        var result = await _mediator.Send(new GetLayananApotekQry());
        return Ok(new JSendOk(result));
    }

    [HttpGet("{configKey}")]
    public async Task<IActionResult> GetByKey([FromRoute] string configKey)
    {
        var result = await _mediator.Send(new GetAptConfigQry(configKey));
        return Ok(new JSendOk(result));
    }

    [HttpPut("{configKey}")]
    [Authorize(Policy = ApotekConfigPolicies.PolicyName)]
    public async Task<IActionResult> ReplaceByKey(
        [FromRoute] string configKey,
        [FromBody] ReplaceAptConfigRequest request)
    {
        if (request is null)
            throw new ArgumentException("Request body wajib diisi.", nameof(request));

        var actor = AptActor.Require(_user);
        var result = await _mediator.Send(new ReplaceAptConfigCmd(
            ConfigKey: configKey,
            Values: request.Values ?? [],
            UserId: actor));

        return Ok(new JSendOk(result));
    }
}
