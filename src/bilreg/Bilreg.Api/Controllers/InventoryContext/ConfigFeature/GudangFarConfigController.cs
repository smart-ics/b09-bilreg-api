using Bilreg.Api.Authorization;
using Bilreg.Application.InventoryContext.ConfigFeature;
using Bilreg.Application.Shared;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nuna.Lib.ActionResultHelper;

namespace Bilreg.Api.Controllers.InventoryContext.ConfigFeature;

public record ReplaceGudangFarConfigRequest(IReadOnlyList<string>? Values = null);

[ApiController]
[Authorize]
[Route("api/v1/gudang-far-config")]
public class GudangFarConfigController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ICurrentUserContext _user;

    public GudangFarConfigController(IMediator mediator, ICurrentUserContext user)
    {
        _mediator = mediator;
        _user = user;
    }

    [HttpGet("layanan-gudang")]
    public async Task<IActionResult> GetLayananGudang()
    {
        var result = await _mediator.Send(new GetLayananGudangQry());
        return Ok(new JSendOk(result));
    }

    [HttpGet("{configKey}")]
    public async Task<IActionResult> GetByKey([FromRoute] string configKey)
    {
        var result = await _mediator.Send(new GetGudangFarConfigQry(configKey));
        return Ok(new JSendOk(result));
    }

    [HttpPut("{configKey}")]
    [Authorize(Policy = GudangFarConfigPolicies.PolicyName)]
    public async Task<IActionResult> ReplaceByKey(
        [FromRoute] string configKey,
        [FromBody] ReplaceGudangFarConfigRequest request)
    {
        if (request is null)
            throw new ArgumentException("Request body wajib diisi.", nameof(request));

        var actor = _user.GetActorUserId();
        var result = await _mediator.Send(new ReplaceGudangFarConfigCmd(
            ConfigKey: configKey,
            Values: request.Values ?? [],
            UserId: actor));

        return Ok(new JSendOk(result));
    }
}
