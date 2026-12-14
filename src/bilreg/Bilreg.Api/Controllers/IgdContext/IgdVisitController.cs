using Bilreg.Api.Helpers;
using Bilreg.Application.IgdContext.BedIgdFeature.UseCases;
using Bilreg.Application.IgdContext.IgdVisitFeature.UseCases;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nuna.Lib.ActionResultHelper;

namespace Bilreg.Api.Controllers.IgdContext;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class IgdVisitController : Controller
{
    private readonly IMediator _mediator;

    public IgdVisitController(IMediator mediator)
    {
        _mediator = mediator;
    }
     
    [HttpPost]
    public async Task<IActionResult> Daftar(IgdVisitDaftarCmd cmd)
    {
        var result = await _mediator.Send(cmd);
        return Ok(new JSendOk(result));
    }

    [HttpPost("previewTriage")]
    public async Task<IActionResult> PreviewTriage([FromBody] IgdVisitPreviewTriageQuery query)
    {
        var result = await _mediator.Send(query);
        return Ok(new JSendOk(result));
    }

    [HttpPatch("{id}/dokter")]
    public async Task<IActionResult> AssignDokter(string id, [FromBody] IgdVisitAssignDokterBody body)
    {
        var cmd = new IgdVisitAssignDokterCmd(id, body.DokterId, body.UserId);
        await _mediator.Send(cmd);
        return Ok(new JSendOk("Done"));
    }

    [HttpPost("{id}/triage")]
    public async Task<IActionResult> AssessTriage(string id, [FromBody] IgdVisitAssessTriageBody body)
    {
        var cmd = new IgdVisitAssessTriageCmd(
            id,
            body.AirwaysScore,
            body.BreathingScore,
            body.BloodCirculationScore,
            body.GcsEyeScore,
            body.GcsMotorScore,
            body.GcsVoiceScore,
            body.IsManualOverrideBlack,
            body.OverrideReason,
            body.Notes,
            body.UserId,
            body.Sistole,
            body.Diastole,
            body.HeartRate,
            body.RespiratoryRate,
            body.Spo2,
            body.BodyTemp);
        var result = await _mediator.Send(cmd);
        return Ok(new JSendOk(result));
    }

    [HttpPost("{id}/re-triage")]
    public async Task<IActionResult> ReAssessTriage(string id, [FromBody] IgdVisitAssessTriageBody body)
    {
        var cmd = new IgdVisitReAssessTriageCmd(
            id,
            body.AirwaysScore,
            body.BreathingScore,
            body.BloodCirculationScore,
            body.GcsEyeScore,
            body.GcsMotorScore,
            body.GcsVoiceScore,
            body.IsManualOverrideBlack,
            body.OverrideReason,
            body.Notes,
            body.UserId,
            body.Sistole,
            body.Diastole,
            body.HeartRate,
            body.RespiratoryRate,
            body.Spo2,
            body.BodyTemp);
        var result = await _mediator.Send(cmd);
        return Ok(new JSendOk(result));
    }

    [HttpPost("{id}/triage/{noTriage:int}/void")]
    public async Task<IActionResult> VoidTriage(string id, int noTriage, [FromBody] IgdVoidTriageBody body)
    {
        var cmd = new IgdVisitVoidTriageCmd(id, noTriage, body.UserId, body.VoidReason);
        var result = await _mediator.Send(cmd);
        return Ok(new JSendOk(result));
    }

    [HttpPost("{id}/assignBed")]
    public async Task<IActionResult> AssignBed(string id, [FromBody] IgdAssignBedBody body)
    {
        var cmd = new IgdAssignBedCmd(id, body.BedIgdId, body.UserId);
        var result = await _mediator.Send(cmd);
        return Ok(new JSendOk(result));
    }

    [HttpPost("{id}/transferBed")]
    public async Task<IActionResult> TransferBed(string id, [FromBody] IgdTransferBedBody body)
    {
        var cmd = new IgdTransferBedCmd(id, body.TargetBedIgdId, body.Reason, body.Notes ?? string.Empty, body.UserId);
        var result = await _mediator.Send(cmd);
        return Ok(new JSendOk(result));
    }

    [HttpPost("{id}/checkOut")]
    public async Task<IActionResult> CheckOut(string id, [FromBody] IgdCheckOutBedBody body)
    {
        var cmd = new IgdCheckOutBedCmd(id, body.UserId);
        await _mediator.Send(cmd);
        return Ok(new JSendOk("Done"));
    }

    [HttpPost("{id}/redirectRawatJalan")]
    public async Task<IActionResult> RedirectRawatJalan(string id, [FromBody] IgdRedirectRawatJalanBody body)
    {
        var cmd = new IgdVisitRedirectRawatJalanCmd(
            IgdVisitId: id,
            TglBerobat: body.TglBerobat,
            LayananId: body.LayananId,
            DokterId: body.DokterId,
            JamMulai: body.JamMulai,
            PasienName: body.PasienName,
            TglLahir: body.TglLahir,
            Gender: body.Gender,
            NoTelp: body.NoTelp ?? "-",
            Alamat: body.Alamat ?? "-",
            Reason: body.Reason,
            UserId: body.UserId);
        var result = await _mediator.Send(cmd);
        return Ok(new JSendOk(result));
    }

    [HttpPatch("{id}/register")]
    public async Task<IActionResult> AssignRegister(string id, [FromBody] IgdAssignRegisterBody body)
    {
        var cmd = new IgdVisitAssignRegisterCmd(id, body.RegId, body.UserId);
        await _mediator.Send(cmd);
        return Ok(new JSendOk("Done"));
    }

    [HttpPatch("{id}/replaceRegister")]
    public async Task<IActionResult> ReplaceRegister(string id, [FromBody] IgdReplaceRegisterBody body)
    {
        var cmd = new IgdVisitReplaceRegisterCmd(id, body.NewRegId, body.UserId);
        await _mediator.Send(cmd);
        return Ok(new JSendOk("Done"));
    }

    [HttpPost("{id}/discharge")]
    public async Task<IActionResult> Discharge(string id, [FromBody] IgdDischargeBody body)
    {
        var cmd = new IgdVisitDischargeCmd(id, body.UserId);
        var result = await _mediator.Send(cmd);
        return Ok(new JSendOk(result));
    }

    [HttpPost("{id}/retry-billing")]
    public async Task<IActionResult> RetryBilling(string id)
    {
        var cmd = new IgdVisitRetryBillingPostingCmd(id);
        var result = await _mediator.Send(cmd);
        return Ok(new JSendOk(result));
    }

    [HttpPost("{id}/void")]
    public async Task<IActionResult> Void(string id, [FromBody] IgdVoidBody body)
    {
        var userAgent = HttpHelper.GetUserAgent(Request);
        var remoteIpAddress = HttpHelper.GetIpAddress(Request, HttpContext);

        var cmd = new IgdVisitVoidCmd(id, body.UserId, body.VoidReason, remoteIpAddress, userAgent);
        var result = await _mediator.Send(cmd);
        return Ok(new JSendOk(result));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Get(string id)
    {
        var result = await _mediator.Send(new IgdVisitGetQuery(id));
        return Ok(new JSendOk(result));
    }

    [HttpGet("{id}/triage-history")]
    public async Task<IActionResult> GetTriageHistory(string id)
    {
        var result = await _mediator.Send(new IgdVisitGetTriageHistoryQuery(id));
        return Ok(new JSendOk(result));
    }

    [HttpGet("triage-monitoring")]
    public async Task<IActionResult> GetTriageMonitoring()
    {
        var result = await _mediator.Send(new IgdVisitGetTriageMonitoringQuery());
        return Ok(new JSendOk(result));
    }

    [HttpGet("aktif")]
    public async Task<IActionResult> ListAktif()
    {
        var result = await _mediator.Send(new IgdVisitListAktifQuery());
        return Ok(new JSendOk(result));
    }

    [HttpGet("default-tariff-context")]
    public async Task<IActionResult> GetDefaultTariffContext()
    {
        var result = await _mediator.Send(new IgdDefaultTariffContextQuery());
        return Ok(new JSendOk(result));
    }
}

public record IgdVisitAssignDokterBody(string DokterId, string UserId);
public record IgdVisitAssessTriageBody(
    int AirwaysScore,
    int BreathingScore,
    int BloodCirculationScore,
    int GcsEyeScore,
    int GcsMotorScore,
    int GcsVoiceScore,
    bool IsManualOverrideBlack,
    string OverrideReason,
    string Notes,
    string UserId,
    int? Sistole = null,
    int? Diastole = null,
    int? HeartRate = null,
    int? RespiratoryRate = null,
    int? Spo2 = null,
    decimal? BodyTemp = null);
public record IgdAssignBedBody(string BedIgdId, string UserId);
public record IgdTransferBedBody(string TargetBedIgdId, string Reason, string? Notes, string UserId);
public record IgdCheckOutBedBody(string UserId);
public record IgdRedirectRawatJalanBody(
    string TglBerobat,
    string LayananId,
    string DokterId,
    string JamMulai,
    string PasienName,
    string TglLahir,
    string Gender,
    string? NoTelp,
    string? Alamat,
    string Reason,
    string UserId);
public record IgdAssignRegisterBody(string RegId, string UserId);
public record IgdReplaceRegisterBody(string NewRegId, string UserId);
public record IgdDischargeBody(string UserId);
public record IgdVoidBody(string UserId, string VoidReason);
public record IgdVoidTriageBody(string UserId, string VoidReason);
