using Bilreg.Application.LabContext.LabMasterFeature;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nuna.Lib.ActionResultHelper;

namespace Bilreg.Api.Controllers.LabContext.LabMasterFeature;

[Route("api/LabContext/LabMasterFeature")]
[ApiController]
[Authorize]
public class LabMasterController : ControllerBase
{
    private readonly IMediator _mediator;

    public LabMasterController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("disciplines")]
    public async Task<IActionResult> ListDisciplines([FromQuery] string? search = null)
    {
        var response = await _mediator.Send(new LabDisciplineListQuery(search));
        return Ok(new JSendOk(response));
    }

    [HttpPost("disciplines")]
    public async Task<IActionResult> SaveDiscipline([FromBody] LabDisciplineSaveCmd cmd)
    {
        var response = await _mediator.Send(cmd);
        return Ok(new JSendOk(response));
    }

    [HttpGet("test-groups")]
    public async Task<IActionResult> ListTestGroups([FromQuery] string? search = null)
    {
        var response = await _mediator.Send(new LabTestGroupListQuery(search));
        return Ok(new JSendOk(response));
    }

    [HttpPost("test-groups")]
    public async Task<IActionResult> SaveTestGroup([FromBody] LabTestGroupSaveCmd cmd)
    {
        var response = await _mediator.Send(cmd);
        return Ok(new JSendOk(response));
    }

    [HttpGet("antibiotics")]
    public async Task<IActionResult> ListAntibiotics([FromQuery] string? search = null)
    {
        var response = await _mediator.Send(new LabAntibioticListQuery(search));
        return Ok(new JSendOk(response));
    }

    [HttpGet("specimens")]
    public async Task<IActionResult> ListSpecimens(
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null)
    {
        var response = await _mediator.Send(new LabSpecimenMasterListQuery(search, isActive));
        return Ok(new JSendOk(response));
    }

    [HttpGet("specimens/{specimenId}")]
    public async Task<IActionResult> GetSpecimen(string specimenId)
    {
        var response = await _mediator.Send(new LabSpecimenMasterGetQuery(specimenId));
        return Ok(new JSendOk(response));
    }

    [HttpPost("specimens")]
    public async Task<IActionResult> CreateSpecimen([FromBody] LabSpecimenMasterCreateCmd cmd)
    {
        var response = await _mediator.Send(cmd);
        return Ok(new JSendOk(response));
    }

    [HttpPut("specimens/{specimenId}")]
    public async Task<IActionResult> UpdateSpecimen(string specimenId, [FromBody] LabSpecimenMasterUpdateCmd cmd)
    {
        var effectiveCmd = cmd with { SpecimenId = specimenId };
        var response = await _mediator.Send(effectiveCmd);
        return Ok(new JSendOk(response));
    }

    [HttpDelete("specimens/{specimenId}")]
    public async Task<IActionResult> DeleteSpecimen(string specimenId)
    {
        await _mediator.Send(new LabSpecimenMasterDeleteCmd(specimenId));
        return Ok(new JSendOk("Done"));
    }
}
