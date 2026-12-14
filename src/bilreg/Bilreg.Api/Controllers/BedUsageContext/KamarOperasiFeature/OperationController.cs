using System.Security.Claims;
using Bilreg.Api.Authorization;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;
using Bilreg.Application.Shared;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nuna.Lib.ActionResultHelper;

namespace Bilreg.Api.Controllers.BedUsageContext.KamarOperasiFeature;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class OperationController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ICurrentUserContext? _currentUserContext;

    public OperationController(IMediator mediator, ICurrentUserContext? currentUserContext = null)
    {
        _mediator = mediator;
        _currentUserContext = currentUserContext;
    }

    [HttpGet]
    [Route("CockpitList")]
    [Authorize(Policy = KmoAuthorizationPolicies.OperationPolicy)]
    public async Task<IActionResult> CockpitList(
        [FromQuery] DateOnly? businessDate = null,
        [FromQuery] string? keyword = null,
        [FromQuery] KmoOperationState? status = null,
        [FromQuery] bool? cito = null,
        [FromQuery] bool includeOvernight = false,
        [FromQuery] bool includePendingMaterial = true,
        CancellationToken cancellationToken = default)
    {
        var req = new KmoCockpitListRequest(
            BusinessDate: businessDate ?? DateOnly.FromDateTime(DateTime.Today),
            Keyword: keyword,
            Status: status,
            Cito: cito,
            IncludeOvernight: includeOvernight,
            IncludePendingMaterial: includePendingMaterial);
        var response = await _mediator.Send(new GetKmoCockpitListQuery(req, ResolveCorrelationId()), cancellationToken);
        return Ok(new JSendOk(response));
    }

    [HttpGet]
    [Route("Detail/{orderOpId}")]
    [Authorize(Policy = KmoAuthorizationPolicies.OperationPolicy)]
    public async Task<IActionResult> Detail(string orderOpId, CancellationToken cancellationToken = default)
    {
        var response = await _mediator.Send(new GetKmoCockpitDetailQuery(orderOpId, ResolveCorrelationId()), cancellationToken);
        return Ok(new JSendOk(response));
    }

    [HttpPost]
    [Route("Start")]
    [Authorize(Policy = KmoAuthorizationPolicies.OperationPolicy)]
    public async Task<IActionResult> StartOp(KmoStartCommand cmd, CancellationToken cancellationToken = default)
    {
        var response = await _mediator.Send(cmd with { Context = HydrateActor(cmd.Context) }, cancellationToken);
        return Ok(new JSendOk(response));
    }

    [HttpPost]
    [Route("SaveProgress")]
    [Authorize(Policy = KmoAuthorizationPolicies.OperationPolicy)]
    public async Task<IActionResult> SaveProgress(KmoSaveProgressCommand cmd, CancellationToken cancellationToken = default)
    {
        var response = await _mediator.Send(cmd with { Context = HydrateActor(cmd.Context) }, cancellationToken);
        return Ok(new JSendOk(response));
    }

    [HttpPost]
    [Route("WhoChecklist")]
    [Authorize(Policy = KmoAuthorizationPolicies.OperationPolicy)]
    public async Task<IActionResult> WhoChecklist(KmoWhoChecklistCommand cmd, CancellationToken cancellationToken = default)
    {
        var response = await _mediator.Send(cmd with { Context = HydrateActor(cmd.Context) }, cancellationToken);
        return Ok(new JSendOk(response));
    }

    [HttpPost]
    [Route("ActualTeam")]
    [Authorize(Policy = KmoAuthorizationPolicies.OperationPolicy)]
    public async Task<IActionResult> ActualTeam(KmoActualTeamCommand cmd, CancellationToken cancellationToken = default)
    {
        var response = await _mediator.Send(cmd with { Context = HydrateActor(cmd.Context) }, cancellationToken);
        return Ok(new JSendOk(response));
    }

    [HttpPost]
    [Route("Finish")]
    [Authorize(Policy = KmoAuthorizationPolicies.OperationPolicy)]
    public async Task<IActionResult> FinishOp(KmoFinishCommand cmd, CancellationToken cancellationToken = default)
    {
        var response = await _mediator.Send(cmd with { Context = HydrateActor(cmd.Context) }, cancellationToken);
        return Ok(new JSendOk(response));
    }

    [HttpPost]
    [Route("EarlyExit")]
    [Authorize(Policy = KmoAuthorizationPolicies.OperationPolicy)]
    public async Task<IActionResult> EarlyExit(KmoEarlyExitCommand cmd, CancellationToken cancellationToken = default)
    {
        var response = await _mediator.Send(cmd with { Context = HydrateActor(cmd.Context) }, cancellationToken);
        return Ok(new JSendOk(response));
    }

    [HttpPost]
    [Route("Material/Stage")]
    [Authorize(Policy = KmoAuthorizationPolicies.MaterialPolicy)]
    public async Task<IActionResult> MaterialStage(KmoMaterialStageCommand cmd, CancellationToken cancellationToken = default)
    {
        var response = await _mediator.Send(cmd with { Context = HydrateActor(cmd.Context) }, cancellationToken);
        return Ok(new JSendOk(response));
    }

    [HttpPost]
    [Route("Material/Finalize")]
    [Authorize(Policy = KmoAuthorizationPolicies.MaterialPolicy)]
    public async Task<IActionResult> MaterialFinalize(KmoMaterialFinalizeCommand cmd, CancellationToken cancellationToken = default)
    {
        var response = await _mediator.Send(cmd with { Context = HydrateActor(cmd.Context) }, cancellationToken);
        return Ok(new JSendOk(response));
    }

    [HttpPost]
    [Route("Material/Amend")]
    [Authorize(Policy = KmoAuthorizationPolicies.SupervisorOverridePolicy)]
    public async Task<IActionResult> MaterialAmend(KmoMaterialAmendCommand cmd, CancellationToken cancellationToken = default)
    {
        var response = await _mediator.Send(cmd with { Context = HydrateActor(cmd.Context) }, cancellationToken);
        return Ok(new JSendOk(response));
    }

    [HttpPost]
    [Route("Material/Reversal")]
    [Authorize(Policy = KmoAuthorizationPolicies.SupervisorOverridePolicy)]
    public async Task<IActionResult> MaterialReversal(KmoMaterialReversalCommand cmd, CancellationToken cancellationToken = default)
    {
        var response = await _mediator.Send(cmd with { Context = HydrateActor(cmd.Context) }, cancellationToken);
        return Ok(new JSendOk(response));
    }

    [HttpPost]
    [Route("PacuProgress")]
    [Authorize(Policy = KmoAuthorizationPolicies.PacuPolicy)]
    public async Task<IActionResult> PacuProgress(KmoPacuProgressCommand cmd, CancellationToken cancellationToken = default)
    {
        var response = await _mediator.Send(cmd with { Context = HydrateActor(cmd.Context) }, cancellationToken);
        return Ok(new JSendOk(response));
    }

    [HttpPost]
    [Route("Discharge")]
    [Authorize(Policy = KmoAuthorizationPolicies.PacuPolicy)]
    public async Task<IActionResult> Discharge(KmoDischargeCommand cmd, CancellationToken cancellationToken = default)
    {
        var response = await _mediator.Send(cmd with { Context = HydrateActor(cmd.Context) }, cancellationToken);
        return Ok(new JSendOk(response));
    }

    [HttpPost]
    [Route("EmergencyDischargeOverride")]
    [Authorize(Policy = KmoAuthorizationPolicies.SupervisorOverridePolicy)]
    public async Task<IActionResult> EmergencyDischargeOverride(
        KmoEmergencyDischargeOverrideCommand cmd,
        CancellationToken cancellationToken = default)
    {
        var response = await _mediator.Send(cmd with { Context = HydrateActor(cmd.Context) }, cancellationToken);
        return Ok(new JSendOk(response));
    }

    [HttpPost]
    [Route("EmrCallback")]
    [Authorize(Policy = KmoAuthorizationPolicies.EmrCallbackPolicy)]
    public async Task<IActionResult> EmrCallback(KmoEmrCallbackCommand cmd, CancellationToken cancellationToken = default)
    {
        var response = await _mediator.Send(cmd with { Context = HydrateActor(cmd.Context) }, cancellationToken);
        return Ok(new JSendOk(response));
    }

    [HttpGet]
    [Route("Config")]
    [Authorize(Policy = KmoAuthorizationPolicies.OperationPolicy)]
    public async Task<IActionResult> GetConfig(CancellationToken cancellationToken = default)
    {
        var response = await _mediator.Send(new GetKmoConfigQuery(), cancellationToken);
        return Ok(new JSendOk(response));
    }

    [HttpPut]
    [Route("Config")]
    [Authorize(Policy = KmoAuthorizationPolicies.ConfigPolicy)]
    public async Task<IActionResult> UpdateConfig(KmoConfigUpdate request, CancellationToken cancellationToken = default)
    {
        var hydratedContext = HydrateActor(request.Context);
        var response = await _mediator.Send(
            new UpdateKmoConfigCommand(request.ConfigKey, request.ConfigValue, hydratedContext),
            cancellationToken);
        return Ok(new JSendOk(response));
    }

    private string? ResolveCorrelationId()
    {
        var header = HttpContext?.Request?.Headers["X-Correlation-ID"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(header))
            return header;
        return HttpContext?.TraceIdentifier;
    }

    private KmoCommandContext HydrateActor(KmoCommandContext context)
    {
        if (context is null || !string.IsNullOrWhiteSpace(context.ActorId))
            return context!;

        var actorId = _currentUserContext?.GetActorUserId();
        if (string.IsNullOrWhiteSpace(actorId))
            actorId = GetUserId();

        return string.IsNullOrWhiteSpace(actorId)
            ? context
            : context with { ActorId = actorId };
    }

    private string GetUserId()
    {
        var user = HttpContext?.User;
        if (user is null)
            return string.Empty;

        return user.FindFirstValue("UserId")
            ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? user.FindFirstValue("pegId")
            ?? user.FindFirstValue("sub")
            ?? user.FindFirstValue(ClaimTypes.Name)
            ?? user.FindFirstValue(ClaimTypes.Email)
            ?? user.Identity?.Name
            ?? string.Empty;
    }
}
