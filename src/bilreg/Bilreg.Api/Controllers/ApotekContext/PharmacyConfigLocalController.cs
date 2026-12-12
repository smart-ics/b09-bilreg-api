using Bilreg.Api.Authorization;
using Bilreg.Application.ApotekContext.ConfigFeature;
using Bilreg.Application.ApotekContext.Shared;
using Bilreg.Application.Shared;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nuna.Lib.ActionResultHelper;

namespace Bilreg.Api.Controllers.ApotekContext;

public record ReplaceAptConfigLocalRequest(IReadOnlyList<string>? Values = null);

[ApiController]
[Authorize]
[Route("api/v1/pharmacy-config-local")]
public class PharmacyConfigLocalController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ICurrentUserContext _user;
    private readonly ILogger<PharmacyConfigLocalController> _logger;

    public PharmacyConfigLocalController(
        IMediator mediator,
        ICurrentUserContext user,
        ILogger<PharmacyConfigLocalController> logger)
    {
        _mediator = mediator;
        _user = user;
        _logger = logger;
    }

    [HttpGet("{configKey}/{workstationId}")]
    [Authorize(Policy = ApotekConfigLocalPolicies.PolicyName)]
    public async Task<IActionResult> GetByKeyWorkstation(
        [FromRoute] string configKey,
        [FromRoute] string workstationId)
    {
        var actor = _user.GetActorUserId() ?? "ANONYMOUS";
        _logger.LogInformation(
            "Get pharmacy-config-local ConfigKey={ConfigKey} WorkstationId={WorkstationId} Actor={Actor}",
            configKey,
            workstationId,
            actor);

        var result = await _mediator.Send(new GetAptConfigLocalQry(configKey, workstationId));
        return Ok(new JSendOk(result));
    }

    [HttpPut("{configKey}/{workstationId}")]
    [Authorize(Policy = ApotekConfigLocalPolicies.PolicyName)]
    public async Task<IActionResult> ReplaceByKeyWorkstation(
        [FromRoute] string configKey,
        [FromRoute] string workstationId,
        [FromBody] ReplaceAptConfigLocalRequest request)
    {
        if (request is null)
            throw new ArgumentException("Request body wajib diisi.", nameof(request));

        var actor = AptActor.Require(_user);
        _logger.LogInformation(
            "Replace pharmacy-config-local ConfigKey={ConfigKey} WorkstationId={WorkstationId} Actor={Actor}",
            configKey,
            workstationId,
            actor);

        var result = await _mediator.Send(new ReplaceAptConfigLocalCmd(
            ConfigKey: configKey,
            WorkstationId: workstationId,
            Values: request.Values ?? [],
            UserId: actor));

        return Ok(new JSendOk(result));
    }
}
