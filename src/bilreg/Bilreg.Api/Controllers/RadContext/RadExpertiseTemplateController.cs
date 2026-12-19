using System.Security.Claims;
using Bilreg.Application.RadContext.RadExpertiseFeature;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nuna.Lib.ActionResultHelper;

namespace Bilreg.Api.Controllers.RadContext;

[Route("api/rad/expertise-template")]
[ApiController]
[Authorize]
public class RadExpertiseTemplateController : ControllerBase
{
    private readonly IMediator _mediator;

    public RadExpertiseTemplateController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? modality = null,
        [FromQuery] string? tarifId = null,
        [FromQuery] bool activeOnly = true,
        [FromQuery] string? ownerUserId = null,
        [FromQuery] bool includeGlobal = true,
        CancellationToken ct = default)
    {
        var response = await _mediator.Send(
            new RadExpertiseTemplateListQuery(modality, tarifId, activeOnly, ownerUserId, includeGlobal), ct);
        return Ok(new JSendOk(response));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Get(string id, CancellationToken ct = default)
    {
        var response = await _mediator.Send(new RadExpertiseTemplateGetQuery(id), ct);
        if (response is null)
            return NotFound(new JSendFail($"Template ekspertise '{id}' tidak ditemukan."));

        return Ok(new JSendOk(response));
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] RadExpertiseTemplateSaveRequest req,
        CancellationToken ct = default)
    {
        if (req is null)
            throw new ArgumentException("Request body wajib diisi.");

        var userId = ResolveUserId(req.UserId);
        var response = await _mediator.Send(new RadExpertiseTemplateCreateCmd(
            TemplateName: req.TemplateName,
            Modality: req.Modality,
            TarifId: req.TarifId,
            TarifName: req.TarifName,
            FindingsTemplate: req.FindingsTemplate,
            ImpressionTemplate: req.ImpressionTemplate,
            RecommendationTemplate: req.RecommendationTemplate,
            UserId: userId,
            OwnerUserId: req.OwnerUserId), ct);

        return Ok(new JSendOk(response));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] RadExpertiseTemplateSaveRequest req,
        CancellationToken ct = default)
    {
        if (req is null)
            throw new ArgumentException("Request body wajib diisi.");

        var userId = ResolveUserId(req.UserId);
        var response = await _mediator.Send(new RadExpertiseTemplateUpdateCmd(
            TemplateId: id,
            TemplateName: req.TemplateName,
            Modality: req.Modality,
            TarifId: req.TarifId,
            TarifName: req.TarifName,
            FindingsTemplate: req.FindingsTemplate,
            ImpressionTemplate: req.ImpressionTemplate,
            RecommendationTemplate: req.RecommendationTemplate,
            IsActive: req.IsActive,
            UserId: userId,
            OwnerUserId: req.OwnerUserId), ct);

        return Ok(new JSendOk(response));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        await _mediator.Send(new RadExpertiseTemplateDeleteCmd(id), ct);
        return Ok(new JSendOk(new { templateId = id, deleted = true }));
    }

    private string? ResolveUserId(string? requestUserId)
    {
        if (!string.IsNullOrWhiteSpace(requestUserId))
            return requestUserId.Trim();

        return User?.FindFirstValue("pegId")
            ?? User?.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User?.Identity?.Name;
    }
}

public record RadExpertiseTemplateSaveRequest(
    string TemplateName,
    string Modality,
    string? TarifId = null,
    string? TarifName = null,
    string? FindingsTemplate = null,
    string? ImpressionTemplate = null,
    string? RecommendationTemplate = null,
    bool IsActive = true,
    string? UserId = null,
    string? OwnerUserId = null);
