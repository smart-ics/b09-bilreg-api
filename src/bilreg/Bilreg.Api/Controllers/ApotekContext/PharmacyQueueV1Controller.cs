using System.Text.Json;
using Bilreg.Api.Authorization;
using Bilreg.Application.ApotekContext.QueueFeature;
using Bilreg.Application.ApotekContext.QueueFeature.UseCases;
using Bilreg.Application.Shared;
using Bilreg.Domain.ApotekContext.QueueFeature;
using Bilreg.Domain.ApotekContext.Shared;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nuna.Lib.ActionResultHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Api.Controllers.ApotekContext;

#region Request DTOs

public record PharmacyQueueIntakeRequest(
    string? ServicePointId = null,
    string? LayananId = null,
    string? UserId = null,
    string? RegId = null,
    string? WorkstationId = null);

public record CreateServicePointRequest(
    string ServicePointId,
    string LayananId,
    string DisplayName,
    string QueuePrefix = "",
    ServiceStageEnum ServiceStage = ServiceStageEnum.Intake,
    IntakeScopeEnum IntakeScope = IntakeScopeEnum.All);

public record UpdateServicePointRequest(
    string DisplayName,
    string QueuePrefix = "",
    ServiceStageEnum ServiceStage = ServiceStageEnum.Intake,
    IntakeScopeEnum IntakeScope = IntakeScopeEnum.All,
    bool Active = true);

public record CreateWorkstationRequest(
    string WorkstationId,
    string LayananId,
    WorkstationTypeEnum WorkstationType,
    string DisplayName);

public record UpdateWorkstationRequest(
    string LayananId,
    WorkstationTypeEnum WorkstationType,
    string DisplayName,
    bool Active = true);

public record UpdateWorkstationServicePointsRequest(
    IReadOnlyList<string>? ServicePointIds = null);

public record PharmacyQueueCallRequest(
    string WorkstationId,
    string? AntrianId = null,
    int? NoUrut = null,
    object? ExpectedRowVersion = null);

public record PharmacyQueueRecallRequest(
    string WorkstationId,
    object? RowVersion = null);

public record PharmacyQueueSkipRequest(
    string WorkstationId,
    string Reason,
    object? RowVersion = null);

public record PharmacyQueueStartServiceRequest(
    string WorkstationId,
    object? RowVersion = null);

public record PharmacyQueueReleaseRequest(
    string WorkstationId,
    object? RowVersion = null);

public record PharmacyQueueMapDemandRequest(
    string AntrianId,
    int NoUrut,
    QueueDemandKindEnum DemandKind = QueueDemandKindEnum.Resep,
    string DemandId = "",
    IReadOnlyList<string>? DemandIds = null,
    string PasienTrackerId = "",
    QueueMappingMethodEnum MappingMethod = QueueMappingMethodEnum.Manual);

public record PharmacyQueueFlagPasienHadirRequest(
    string AntrianId,
    int NoUrut,
    QueueDemandKindEnum DemandKind = QueueDemandKindEnum.Resep,
    string DemandId = "");

public record PharmacyQueueCompleteHandoverRequest(
    string AntrianId,
    int NoUrut,
    string PenjualanId = "",
    string NoSep = "",
    bool IsPaymentOverridden = false,
    string PaymentOverrideReason = "",
    string PaymentOverridePharmacistId = "",
    string? WorkstationId = null,
    object? ExpectedRowVersion = null);

#endregion

[Route("api/v1/pharmacy-queue")]
[ApiController]
[Authorize]
[ServiceFilter(typeof(ApotekExceptionFilter))]
public class PharmacyQueueV1Controller : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ICurrentUserContext _user;
    private readonly ITglJamProvider _tglJamProvider;

    public PharmacyQueueV1Controller(
        IMediator mediator,
        ICurrentUserContext user,
        ITglJamProvider tglJamProvider)
    {
        _mediator = mediator;
        _user = user;
        _tglJamProvider = tglJamProvider;
    }

    #region Public Kiosk & Display Endpoints

    [HttpPost("intake")]
    [AllowAnonymous]
    public async Task<IActionResult> Intake([FromBody] PharmacyQueueIntakeRequest request)
    {
        if (request == null)
            throw new ApotekDomainException("Request body intake wajib diisi.");

        if (string.IsNullOrWhiteSpace(request.WorkstationId) &&
            string.IsNullOrWhiteSpace(request.ServicePointId) &&
            string.IsNullOrWhiteSpace(request.RegId))
        {
            throw new ApotekDomainException("Workstation ID, Service point ID, atau Reg ID wajib diisi.");
        }

        var actor = !string.IsNullOrWhiteSpace(request.UserId) && request.UserId != "KIOSK"
            ? request.UserId
            : (User?.Identity?.IsAuthenticated == true ? AptActor.Require(_user) : "KIOSK");

        var cmd = new PharmacyQueueIntakeCmd(
            ServicePointId: request.ServicePointId ?? string.Empty,
            LayananId: request.LayananId ?? string.Empty,
            RegId: request.RegId ?? string.Empty,
            UserId: actor,
            WorkstationId: request.WorkstationId ?? string.Empty);

        var result = await _mediator.Send(cmd);
        return Ok(new JSendOk(result));
    }

    [HttpGet("service-points")]
    [AllowAnonymous]
    public async Task<IActionResult> ListServicePoints(
        [FromQuery] string? layananId,
        [FromQuery] string? depoId,
        [FromQuery] ServiceStageEnum? serviceStage = null,
        [FromQuery] bool activeOnly = true)
    {
        var targetLayanan = !string.IsNullOrWhiteSpace(layananId) ? layananId : depoId;
        var result = await _mediator.Send(new PharmacyQueueServicePointsQry(targetLayanan, activeOnly, serviceStage));
        return Ok(new JSendOk(result));
    }

    [HttpGet("workstations/{workstationId}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetWorkstation([FromRoute] string workstationId)
    {
        if (string.IsNullOrWhiteSpace(workstationId))
            throw new ApotekDomainException("Workstation ID wajib diisi.");

        var result = await _mediator.Send(new GetWorkstationQry(workstationId));
        return Ok(new JSendOk(result));
    }

    [HttpGet("displays/{workstationId}/snapshot")]
    [AllowAnonymous]
    public async Task<IActionResult> GetDisplaySnapshot([FromRoute] string workstationId)
    {
        if (string.IsNullOrWhiteSpace(workstationId))
            throw new ApotekDomainException("Workstation ID wajib diisi.");

        var result = await _mediator.Send(new GetPharmacyDisplaySnapshotQry(workstationId));
        return Ok(new JSendOk(result));
    }

    #endregion

    #region Authenticated Officer Endpoints

    [HttpGet("workstations")]
    public async Task<IActionResult> ListWorkstations(
        [FromQuery] string? layananId = null,
        [FromQuery] WorkstationTypeEnum? type = null,
        [FromQuery] bool activeOnly = false)
    {
        var result = await _mediator.Send(new ListWorkstationsQry(layananId, type, activeOnly));
        return Ok(new JSendOk(result));
    }

    [HttpGet("workstations/{workstationId}/service-points")]
    public async Task<IActionResult> GetWorkstationServicePoints([FromRoute] string workstationId)
    {
        if (string.IsNullOrWhiteSpace(workstationId))
            throw new ApotekDomainException("Workstation ID wajib diisi.");

        var result = await _mediator.Send(new GetWorkstationServicePointsQry(workstationId));
        return Ok(new JSendOk(result));
    }

    [HttpGet("worklist")]
    public async Task<IActionResult> Worklist(
        [FromQuery] string? layananId,
        [FromQuery] string? depoId,
        [FromQuery] string? filterTab,
        [FromQuery] ApotekPhaseEnum? phase,
        [FromQuery] string[]? servicePointIds = null)
    {
        var targetDepo = !string.IsNullOrWhiteSpace(layananId) ? layananId : depoId;
        if (string.IsNullOrWhiteSpace(targetDepo))
            throw new ApotekDomainException("Depo Farmasi ID wajib diisi.");

        var filterIds = servicePointIds;
        if ((filterIds == null || filterIds.Length == 0) && Request.Query.TryGetValue("servicePointIds[]", out var bracketValues))
        {
            filterIds = bracketValues.ToArray()!;
        }

        if (filterIds != null && filterIds.Length > 0)
        {
            filterIds = filterIds
                .SelectMany(s => s.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        var result = await _mediator.Send(new PharmacyQueueWorklistQry(
            targetDepo,
            filterTab,
            phase,
            filterIds));
        return Ok(new JSendOk(result));
    }

    [HttpPost("call-next")]
    public async Task<IActionResult> CallNext([FromBody] PharmacyQueueCallRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.WorkstationId))
            throw new ApotekDomainException("Workstation ID wajib diisi.");

        var expectedVersion = ParseRowVersion(request.ExpectedRowVersion);
        var cmd = new PharmacyQueueCallNextCmd(
            WorkstationId: request.WorkstationId,
            AntrianId: request.AntrianId,
            NoUrut: request.NoUrut,
            ExpectedRowVersion: expectedVersion,
            UserId: AptActor.Require(_user));

        var result = await _mediator.Send(cmd);
        return Ok(new JSendOk(result));
    }

    [HttpPost("call-serah")]
    public async Task<IActionResult> CallSerah([FromBody] PharmacyQueueCallRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.WorkstationId))
            throw new ApotekDomainException("Workstation ID wajib diisi.");

        var expectedVersion = ParseRowVersion(request.ExpectedRowVersion);
        var cmd = new PharmacyQueueCallSerahWorkstationCmd(
            WorkstationId: request.WorkstationId,
            AntrianId: request.AntrianId,
            NoUrut: request.NoUrut,
            ExpectedRowVersion: expectedVersion,
            UserId: AptActor.Require(_user));

        var result = await _mediator.Send(cmd);
        return Ok(new JSendOk(result));
    }

    [HttpPost("recall")]
    public async Task<IActionResult> Recall([FromBody] PharmacyQueueRecallRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.WorkstationId))
            throw new ApotekDomainException("Workstation ID wajib diisi.");

        var rowVersion = ParseRowVersion(request.RowVersion)
            ?? throw new ApotekDomainException("RowVersion token wajib diisi.");

        var cmd = new PharmacyQueueRecallWorkstationCmd(
            WorkstationId: request.WorkstationId,
            RowVersion: rowVersion,
            UserId: AptActor.Require(_user));

        var result = await _mediator.Send(cmd);
        return Ok(new JSendOk(result));
    }

    [HttpPost("skip")]
    public async Task<IActionResult> Skip([FromBody] PharmacyQueueSkipRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.WorkstationId))
            throw new ApotekDomainException("Workstation ID wajib diisi.");
        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new ApotekDomainException("Alasan lewati antrean (Reason) wajib diisi.");

        var rowVersion = ParseRowVersion(request.RowVersion)
            ?? throw new ApotekDomainException("RowVersion token wajib diisi.");

        var cmd = new PharmacyQueueSkipWorkstationCmd(
            WorkstationId: request.WorkstationId,
            Reason: request.Reason,
            RowVersion: rowVersion,
            UserId: AptActor.Require(_user));

        var result = await _mediator.Send(cmd);
        return Ok(new JSendOk(result));
    }

    [HttpPost("start-service")]
    public async Task<IActionResult> StartService([FromBody] PharmacyQueueStartServiceRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.WorkstationId))
            throw new ApotekDomainException("Workstation ID wajib diisi.");

        var rowVersion = ParseRowVersion(request.RowVersion)
            ?? throw new ApotekDomainException("RowVersion token wajib diisi.");

        var cmd = new PharmacyQueueStartServiceWorkstationCmd(
            WorkstationId: request.WorkstationId,
            RowVersion: rowVersion,
            UserId: AptActor.Require(_user));

        var result = await _mediator.Send(cmd);
        return Ok(new JSendOk(result));
    }

    [HttpPost("release")]
    public async Task<IActionResult> Release([FromBody] PharmacyQueueReleaseRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.WorkstationId))
            throw new ApotekDomainException("Workstation ID wajib diisi.");

        var rowVersion = ParseRowVersion(request.RowVersion);
        if (rowVersion == null || rowVersion.Length == 0)
        {
            try
            {
                var detail = await _mediator.Send(new GetWorkstationQry(request.WorkstationId));
                rowVersion = detail?.ActiveCall?.RowVersion;
            }
            catch
            {
                // ignore
            }
        }

        if (rowVersion == null || rowVersion.Length == 0)
            throw new ApotekDomainException("RowVersion token wajib diisi.");

        var cmd = new PharmacyQueueReleaseWorkstationCmd(
            WorkstationId: request.WorkstationId,
            RowVersion: rowVersion,
            UserId: AptActor.Require(_user));

        var result = await _mediator.Send(cmd);
        return Ok(new JSendOk(result));
    }

    [HttpPost("map-demand")]
    public async Task<IActionResult> MapDemand([FromBody] PharmacyQueueMapDemandRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.AntrianId))
            throw new ApotekDomainException("Antrian ID wajib diisi.");
        if (request.NoUrut <= 0)
            throw new ApotekDomainException("Nomor urut antrean harus lebih besar dari 0.");

        var cmd = new PharmacyQueueMapDemandCmd(
            AntrianId: request.AntrianId,
            NoUrut: request.NoUrut,
            DemandKind: request.DemandKind,
            DemandId: request.DemandId ?? string.Empty,
            DemandIds: request.DemandIds,
            PasienTrackerId: request.PasienTrackerId ?? string.Empty,
            MappingMethod: request.MappingMethod,
            UserId: AptActor.Require(_user));

        var result = await _mediator.Send(cmd);
        return Ok(new JSendOk(result));
    }

    [HttpPost("flag-pasien-hadir")]
    public async Task<IActionResult> FlagPasienHadir([FromBody] PharmacyQueueFlagPasienHadirRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.AntrianId))
            throw new ApotekDomainException("Antrian ID wajib diisi.");
        if (request.NoUrut <= 0)
            throw new ApotekDomainException("Nomor urut antrean harus lebih besar dari 0.");

        var cmd = new PharmacyQueueFlagPasienHadirCmd(
            DemandKind: request.DemandKind,
            DemandId: request.DemandId ?? string.Empty,
            AntrianId: request.AntrianId,
            NoUrut: request.NoUrut,
            UserId: AptActor.Require(_user));

        var result = await _mediator.Send(cmd);
        return Ok(new JSendOk(result));
    }

    [HttpPost("complete-handover")]
    public async Task<IActionResult> CompleteHandover([FromBody] PharmacyQueueCompleteHandoverRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.AntrianId))
            throw new ApotekDomainException("Antrian ID wajib diisi.");
        if (request.NoUrut <= 0)
            throw new ApotekDomainException("Nomor urut antrean harus lebih besar dari 0.");

        var expectedVersion = ParseRowVersion(request.ExpectedRowVersion);
        var cmd = new PharmacyQueueCompleteHandoverCmd(
            AntrianId: request.AntrianId,
            NoUrut: request.NoUrut,
            PenjualanId: request.PenjualanId ?? string.Empty,
            NoSep: request.NoSep ?? string.Empty,
            IsPaymentOverridden: request.IsPaymentOverridden,
            PaymentOverrideReason: request.PaymentOverrideReason ?? string.Empty,
            PaymentOverridePharmacistId: request.PaymentOverridePharmacistId ?? string.Empty,
            UserId: AptActor.Require(_user),
            WorkstationId: request.WorkstationId,
            ExpectedWorkstationRowVersion: expectedVersion);

        var result = await _mediator.Send(cmd);
        return Ok(new JSendOk(result));
    }

    #endregion

    #region Admin / Supervisor Configuration Endpoints

    [HttpPost("service-points")]
    [Authorize(Policy = ApotekConfigPolicies.PolicyName)]
    public async Task<IActionResult> CreateServicePoint([FromBody] CreateServicePointRequest request)
    {
        if (request == null)
            throw new ApotekDomainException("Request body wajib diisi.");

        var result = await _mediator.Send(new CreateServicePointCmd(
            request.ServicePointId,
            request.LayananId,
            request.DisplayName,
            request.QueuePrefix,
            request.ServiceStage,
            request.IntakeScope));
        return Ok(new JSendOk(result));
    }

    [HttpPut("service-points/{servicePointId}")]
    [Authorize(Policy = ApotekConfigPolicies.PolicyName)]
    public async Task<IActionResult> UpdateServicePoint(
        [FromRoute] string servicePointId,
        [FromBody] UpdateServicePointRequest request)
    {
        if (request == null)
            throw new ApotekDomainException("Request body wajib diisi.");

        var result = await _mediator.Send(new UpdateServicePointCmd(
            servicePointId,
            request.DisplayName,
            request.QueuePrefix,
            request.ServiceStage,
            request.IntakeScope,
            request.Active));
        return Ok(new JSendOk(result));
    }

    [HttpDelete("service-points/{servicePointId}")]
    [Authorize(Policy = ApotekConfigPolicies.PolicyName)]
    public async Task<IActionResult> DeleteServicePoint([FromRoute] string servicePointId)
    {
        await _mediator.Send(new DeleteServicePointCmd(servicePointId));
        return Ok(new JSendOk(new { servicePointId, deleted = true }));
    }

    [HttpPost("workstations")]
    [Authorize(Policy = ApotekConfigPolicies.PolicyName)]
    public async Task<IActionResult> CreateWorkstation([FromBody] CreateWorkstationRequest request)
    {
        if (request == null)
            throw new ApotekDomainException("Request body wajib diisi.");

        var result = await _mediator.Send(new CreateWorkstationCmd(
            request.WorkstationId,
            request.LayananId,
            request.WorkstationType,
            request.DisplayName));
        return Ok(new JSendOk(result));
    }

    [HttpPut("workstations/{workstationId}")]
    [Authorize(Policy = ApotekConfigPolicies.PolicyName)]
    public async Task<IActionResult> UpdateWorkstation(
        [FromRoute] string workstationId,
        [FromBody] UpdateWorkstationRequest request)
    {
        if (request == null)
            throw new ApotekDomainException("Request body wajib diisi.");

        var result = await _mediator.Send(new UpdateWorkstationCmd(
            workstationId,
            request.LayananId,
            request.WorkstationType,
            request.DisplayName,
            request.Active));
        return Ok(new JSendOk(result));
    }

    [HttpDelete("workstations/{workstationId}")]
    [Authorize(Policy = ApotekConfigPolicies.PolicyName)]
    public async Task<IActionResult> DeleteWorkstation([FromRoute] string workstationId)
    {
        await _mediator.Send(new DeleteWorkstationCmd(workstationId));
        return Ok(new JSendOk(new { workstationId, deleted = true }));
    }

    [HttpPut("workstations/{workstationId}/service-points")]
    [Authorize(Policy = ApotekConfigPolicies.PolicyName)]
    public async Task<IActionResult> UpdateWorkstationServicePoints(
        [FromRoute] string workstationId,
        [FromBody] UpdateWorkstationServicePointsRequest request)
    {
        if (string.IsNullOrWhiteSpace(workstationId))
            throw new ApotekDomainException("Workstation ID wajib diisi.");
        if (request == null)
            throw new ApotekDomainException("Request body wajib diisi.");

        var result = await _mediator.Send(new UpdateWorkstationServicePointsCmd(
            workstationId,
            request.ServicePointIds ?? [],
            AptActor.Require(_user)));
        return Ok(new JSendOk(result));
    }

    #endregion

    #region Helper Methods

    private static byte[]? ParseRowVersion(object? raw)
    {
        if (raw is null) return null;
        if (raw is byte[] bytes) return bytes;
        if (raw is string str)
        {
            if (string.IsNullOrWhiteSpace(str)) return null;
            try { return Convert.FromBase64String(str); }
            catch { throw new ApotekDomainException("RowVersion token harus dalam format Base64."); }
        }
        if (raw is JsonElement element)
        {
            if (element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
                return null;
            if (element.ValueKind == JsonValueKind.String)
            {
                var s = element.GetString();
                if (string.IsNullOrWhiteSpace(s)) return null;
                try { return Convert.FromBase64String(s); }
                catch { throw new ApotekDomainException("RowVersion token harus dalam format Base64."); }
            }
            if (element.ValueKind == JsonValueKind.Array)
            {
                return element.EnumerateArray().Select(x => x.GetByte()).ToArray();
            }
        }
        return null;
    }

    #endregion
}
