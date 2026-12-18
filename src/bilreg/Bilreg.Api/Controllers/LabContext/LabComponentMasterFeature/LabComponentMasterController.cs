using Bilreg.Application.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nuna.Lib.ActionResultHelper;

namespace Bilreg.Api.Controllers.LabContext.LabComponentMasterFeature;

[Route("api/LabContext/LabComponentMasterFeature")]
[ApiController]
[Authorize]
public class LabComponentMasterController : ControllerBase
{
    private readonly IMediator _mediator;

    public LabComponentMasterController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("components")]
    public async Task<IActionResult> ListComponents(
        [FromQuery] bool activeOnly = true,
        [FromQuery] string? search = null)
    {
        var response = await _mediator.Send(new LabComponentMasterListQuery(activeOnly, search));
        return Ok(new JSendOk(response));
    }

    [HttpGet("components/{componentId}")]
    public async Task<IActionResult> GetComponent(string componentId)
    {
        var response = await _mediator.Send(new LabComponentMasterGetQuery(componentId));
        return Ok(new JSendOk(response));
    }

    [HttpPost("components")]
    public async Task<IActionResult> CreateComponent(LabComponentMasterCreateCmd cmd)
    {
        var response = await _mediator.Send(cmd);
        return Ok(new JSendOk(response));
    }

    [HttpPut("components/{componentId}")]
    public async Task<IActionResult> UpdateComponent(
        string componentId,
        LabComponentMasterUpdateBody body)
    {
        var cmd = new LabComponentMasterUpdateCmd(
            componentId,
            body.LoincCode,
            body.ComponentCode,
            body.ComponentName,
            body.ComponentNameIndonesia,
            body.ResultType,
            body.DefaultUnit,
            body.IsSystem,
            body.IsActive,
            body.LoincScale,
            body.Options,
            body.ReferenceRanges);
        var response = await _mediator.Send(cmd);
        return Ok(new JSendOk(response));
    }

    [HttpDelete("components/{componentId}")]
    public async Task<IActionResult> DeleteComponent(string componentId)
    {
        await _mediator.Send(new LabComponentMasterDeleteCmd(componentId));
        return Ok(new JSendOk("Done"));
    }
}

public record LabComponentMasterUpdateBody(
    string? LoincCode,
    string ComponentCode,
    string ComponentName,
    string? ComponentNameIndonesia,
    LabResultTypeEnum ResultType,
    string DefaultUnit,
    bool IsSystem,
    bool IsActive,
    string? LoincScale = null,
    IReadOnlyList<LabComponentOptionInput>? Options = null,
    IReadOnlyList<LabReferenceRangeRuleInput>? ReferenceRanges = null);
