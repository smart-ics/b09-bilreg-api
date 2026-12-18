using Bilreg.Application.RadContext.RadJadwalFeature;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nuna.Lib.ActionResultHelper;

namespace Bilreg.Api.Controllers.RadContext;

[Route("api/rad/equipment")]
[ApiController]
[Authorize]
public class RadEquipmentController : ControllerBase
{
    private readonly IMediator _mediator;

    public RadEquipmentController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<IActionResult> Lookup(
        [FromQuery] string? modality = null,
        [FromQuery] bool activeOnly = true,
        CancellationToken ct = default)
    {
        var response = await _mediator.Send(new RadEquipmentLookupQuery(modality, activeOnly), ct);
        return Ok(new JSendOk(response));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Get(string id, CancellationToken ct = default)
    {
        var response = await _mediator.Send(new RadEquipmentGetQuery(id), ct);
        if (response is null)
            return NotFound(new JSendFail($"Mesin radiologi '{id}' tidak ditemukan."));

        return Ok(new JSendOk(response));
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateRadEquipmentRequest req,
        CancellationToken ct = default)
    {
        try
        {
            var effectiveUserId = string.IsNullOrWhiteSpace(req.UserId)
                ? User?.Identity?.Name ?? string.Empty
                : req.UserId;

            var cmd = new RadEquipmentCreateCmd(
                req.EquipmentId,
                req.EquipmentName,
                req.Modality,
                req.RoomId,
                req.RoomName,
                req.IsActive,
                req.OperationalStatus,
                req.SupportsContrast,
                effectiveUserId);

            var response = await _mediator.Send(cmd, ct);
            return Ok(new JSendOk(response));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new JSendFail(new { message = ex.Message }));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new JSendFail(new
            {
                code = "RAD_EQUIPMENT_DUPLICATE",
                message = ex.Message
            }));
        }
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateRadEquipmentRequest req,
        CancellationToken ct = default)
    {
        try
        {
            var effectiveUserId = string.IsNullOrWhiteSpace(req.UserId)
                ? User?.Identity?.Name ?? string.Empty
                : req.UserId;

            var cmd = new RadEquipmentUpdateCmd(
                id,
                req.EquipmentName,
                req.Modality,
                req.RoomId,
                req.RoomName,
                req.IsActive,
                req.OperationalStatus,
                req.SupportsContrast,
                effectiveUserId);

            var response = await _mediator.Send(cmd, ct);
            return Ok(new JSendOk(response));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new JSendFail(new { message = ex.Message }));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new JSendFail(new { message = ex.Message }));
        }
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(
        string id,
        [FromQuery] string? userId = null,
        CancellationToken ct = default)
    {
        try
        {
            var effectiveUserId = string.IsNullOrWhiteSpace(userId)
                ? User?.Identity?.Name ?? string.Empty
                : userId;

            await _mediator.Send(new RadEquipmentDeleteCmd(id, effectiveUserId), ct);
            return Ok(new JSendOk(new { message = $"Mesin radiologi '{id}' berhasil dihapus." }));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new JSendFail(new { message = ex.Message }));
        }
        catch (RadEquipmentInUseException ex)
        {
            return Conflict(new JSendFail(new
            {
                code = RadEquipmentInUseException.Code,
                message = ex.Message
            }));
        }
    }
}

public record CreateRadEquipmentRequest(
    string EquipmentId,
    string EquipmentName,
    string Modality,
    string RoomId = "",
    string RoomName = "",
    bool IsActive = true,
    string OperationalStatus = "Active",
    bool SupportsContrast = false,
    string UserId = "");

public record UpdateRadEquipmentRequest(
    string EquipmentName,
    string Modality,
    string RoomId = "",
    string RoomName = "",
    bool IsActive = true,
    string OperationalStatus = "Active",
    bool SupportsContrast = false,
    string UserId = "");
