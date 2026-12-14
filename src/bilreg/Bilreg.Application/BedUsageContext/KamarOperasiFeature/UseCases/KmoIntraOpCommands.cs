using System.Text.Json;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using MediatR;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;

internal static class KmoCommandGuards
{
    public static (OrderOpModel OrderOp, OpCaseModel OpCase, KmoOperationResponse? IdempotentResponse) Prepare(
        IOpCaseRepo opCaseRepo,
        IOrderOpRepo orderOpRepo,
        IOperativeProcedureAuditRepo auditRepo,
        string orderOpId,
        string action,
        KmoCommandContext context)
    {
        if (context is null)
            throw new KmoBusinessException("KMO_INVALID_CONTEXT", "Context command wajib diisi.", 400);
        if (string.IsNullOrWhiteSpace(context.ActorId))
            throw new KmoBusinessException("KMO_INVALID_ACTOR", "ActorId wajib diisi.", 400);
        if (string.IsNullOrWhiteSpace(context.IdempotencyKey))
            throw new KmoBusinessException("KMO_INVALID_IDEMPOTENCY", "IdempotencyKey wajib diisi.", 400);
        if (context.Audit is null || string.IsNullOrWhiteSpace(context.Audit.Source))
            throw new KmoBusinessException("KMO_INVALID_AUDIT", "Audit source wajib diisi.", 400);
        if (context.AggregateVersion < 0)
            throw new KmoBusinessException("KMO_CONCURRENCY_CONFLICT", "AggregateVersion tidak valid.", 409);

        var existingAudit = auditRepo.FindByIdempotencyKey(context.IdempotencyKey);
        if (existingAudit is not null)
        {
            if (!string.Equals(existingAudit.OrderOpId, orderOpId, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(existingAudit.Action, action, StringComparison.OrdinalIgnoreCase))
            {
                throw new KmoBusinessException(
                    "KMO_IDEMPOTENCY_CONFLICT",
                    "IdempotencyKey sudah digunakan untuk operasi atau aksi berbeda.",
                    409);
            }

            if (!string.IsNullOrWhiteSpace(existingAudit.Payload))
            {
                var cached = JsonSerializer.Deserialize<KmoOperationResponse>(existingAudit.Payload);
                if (cached is not null)
                    return (OrderOpModel.Default, OpCaseModel.Default, cached with { FromIdempotency = true });
            }
        }

        var orderOp = orderOpRepo.LoadEntity(OrderOpModel.Key(orderOpId))
            .GetValueOrThrow($"Order operasi {orderOpId} tidak ditemukan.");
        var opCase = opCaseRepo.LoadEntity(orderOp)
            .GetValueOrThrow($"OpCase untuk order {orderOpId} tidak ditemukan.");

        var currentVersion = Math.Max(opCase.AggregateVersion, auditRepo.GetLatestVersion(orderOpId));
        if (context.AggregateVersion != currentVersion)
        {
            throw new KmoBusinessException(
                "KMO_CONCURRENCY_CONFLICT",
                $"Versi agregat tidak cocok. Versi saat ini {currentVersion}, diterima {context.AggregateVersion}.",
                409,
                new { expectedVersion = currentVersion, actualVersion = context.AggregateVersion });
        }

        if (context.StateGuard is not null)
        {
            var currentState = (KmoOperationState)opCase.OrderOpState;
            if (context.StateGuard.ExpectedState.HasValue && currentState != context.StateGuard.ExpectedState.Value)
            {
                throw new KmoBusinessException(
                    "KMO_INVALID_STATE",
                    $"Status operasi tidak sesuai. Diharapkan {context.StateGuard.ExpectedState.Value}, saat ini {currentState}.",
                    409);
            }

            if (context.StateGuard.AllowedStates is { Count: > 0 } && !context.StateGuard.AllowedStates.Contains(currentState))
            {
                throw new KmoBusinessException(
                    "KMO_INVALID_STATE",
                    $"Status operasi {currentState} tidak diizinkan untuk aksi {action}.",
                    409);
            }
        }

        return (orderOp, opCase, null);
    }

    public static ScheduleOpModel? ResolveSchedule(
        IScheduleOpRepo scheduleOpRepo,
        OrderOpModel orderOp,
        OpCaseModel opCase)
    {
        if (!string.IsNullOrWhiteSpace(opCase.ScheduleOp?.ScheduleOpId) && opCase.ScheduleOp.ScheduleOpId != "-")
        {
            var byId = scheduleOpRepo.LoadEntity(ScheduleOpModel.Key(opCase.ScheduleOp.ScheduleOpId)).GetValueOrDefault();
            if (byId is not null)
                return byId;
        }

        var list = scheduleOpRepo.ListData(PasienModel.Key(orderOp.Pasien.PasienId))?.ToList() ?? [];
        var match = list.Where(x => !x.IsVoid).FirstOrDefault(x => x.OrderOp.OrderOpId == orderOp.OrderOpId);
        return match is null
            ? null
            : scheduleOpRepo.LoadEntity(ScheduleOpModel.Key(match.ScheduleOpId)).GetValueOrDefault();
    }

    public static KmoOperationResponse BuildResponse(
        OpCaseModel opCase,
        long version,
        IReadOnlyList<string>? plannedTariffIds = null,
        IReadOnlyList<string>? postedBillingIds = null)
    {
        return new KmoOperationResponse(
            OrderOpId: opCase.OrderOpId,
            State: (KmoOperationState)opCase.OrderOpState,
            RoomIn: opCase.RoomInDate,
            RoomOut: opCase.RoomOutDate,
            AggregateVersion: version,
            StatusEmr: opCase.StatusEmr,
            StatusBilling: opCase.StatusBilling,
            StatusMaterialUsage: opCase.StatusMaterialUsage,
            PlannedTariffIds: plannedTariffIds,
            PostedBillingIds: postedBillingIds,
            FromIdempotency: false);
    }

    public static void AppendAudit(
        IOperativeProcedureAuditRepo auditRepo,
        ITglJamProvider tglJamProvider,
        string orderOpId,
        string action,
        KmoCommandContext context,
        long version,
        KmoOperationResponse response,
        string? reasonOverride = null,
        string? postingReference = null)
    {
        auditRepo.Append(new OperativeProcedureAuditEntry(
            AuditId: Ulid.NewUlid().ToString(),
            OrderOpId: orderOpId,
            MaterialId: string.Empty,
            Action: action,
            ActorId: context.ActorId,
            OccurredAt: tglJamProvider.Now,
            Reason: reasonOverride ?? context.Audit.Reason ?? string.Empty,
            IdempotencyKey: context.IdempotencyKey,
            AggregateVersion: version,
            PostingReference: postingReference ?? string.Empty,
            Payload: JsonSerializer.Serialize(response)));
    }
}

public sealed class KmoStartHandler : IRequestHandler<KmoStartCommand, KmoOperationResponse>
{
    private const string ActionName = "START";
    private readonly IOpCaseRepo _opCaseRepo;
    private readonly IOrderOpRepo _orderOpRepo;
    private readonly IScheduleOpRepo _scheduleOpRepo;
    private readonly IPreOpClearanceRepo _preOpClearanceRepo;
    private readonly IOperativeProcedureAuditRepo _auditRepo;
    private readonly ITglJamProvider _tglJamProvider;

    public KmoStartHandler(
        IOpCaseRepo opCaseRepo,
        IOrderOpRepo orderOpRepo,
        IScheduleOpRepo scheduleOpRepo,
        IPreOpClearanceRepo preOpClearanceRepo,
        IOperativeProcedureAuditRepo auditRepo,
        ITglJamProvider tglJamProvider)
    {
        _opCaseRepo = opCaseRepo;
        _orderOpRepo = orderOpRepo;
        _scheduleOpRepo = scheduleOpRepo;
        _preOpClearanceRepo = preOpClearanceRepo;
        _auditRepo = auditRepo;
        _tglJamProvider = tglJamProvider;
    }

    public Task<KmoOperationResponse> Handle(KmoStartCommand request, CancellationToken cancellationToken)
    {
        var (orderOp, opCase, cached) = KmoCommandGuards.Prepare(
            _opCaseRepo, _orderOpRepo, _auditRepo, request.OrderOpId, ActionName, request.Context);
        if (cached is not null)
            return Task.FromResult(cached);

        var scheduleOp = KmoCommandGuards.ResolveSchedule(_scheduleOpRepo, orderOp, opCase)
            ?? throw new KeyNotFoundException($"Schedule operasi untuk order {request.OrderOpId} tidak ditemukan.");

        if (scheduleOp.AuditTrail.IsVoided || !scheduleOp.AuditTrail.Voided.IsEmpty)
            throw new KmoBusinessException("KMO_INVALID_SCHEDULE", "Jadwal operasi telah dibatalkan.", 422);
        if (scheduleOp.IsDraft)
            throw new KmoBusinessException("KMO_INVALID_SCHEDULE", "Jadwal operasi masih berstatus DRAFT.", 422);

        var clearanceOpt = _preOpClearanceRepo.GetLatestByScheduleOpId(scheduleOp.ScheduleOpId);
        if (!clearanceOpt.HasValue)
            clearanceOpt = _preOpClearanceRepo.GetLatestByOrderOpId(opCase.OrderOpId);

        if (clearanceOpt.HasValue && clearanceOpt.Value.ClearanceStatus == PreOpClearanceStatusEnum.NotCleared)
            throw new KmoBusinessException("KMO_PREOP_NOT_CLEARED", "Pre-Operative Clearance berstatus NOT_CLEARED.", 422);

        var hasValidClearance = clearanceOpt.HasValue &&
            clearanceOpt.Value.ClearanceStatus is PreOpClearanceStatusEnum.Cleared or PreOpClearanceStatusEnum.EmergencyOverridden;
        var hasValidCitoOverride = request.CitoOverride
            && orderOp.UrgencyLevel == UrgencyLevelEnum.Cito
            && !string.IsNullOrWhiteSpace(request.CitoOverrideReason)
            && request.CitoOverrideReason.Trim().Length >= 10;

        if (!hasValidClearance && !hasValidCitoOverride)
            throw new KmoBusinessException(
                "KMO_PREOP_NOT_CLEARED",
                "Operasi hanya dapat dimulai dengan Pre-Operative Clearance valid atau CITO override yang sah.",
                422);

        if (request.CitoOverride && orderOp.UrgencyLevel != UrgencyLevelEnum.Cito)
            throw new KmoBusinessException("KMO_CITO_OVERRIDE_INVALID", "CITO override hanya diperbolehkan untuk kasus CITO.", 422);

        var kamarId = scheduleOp.KamarOp?.KamarId ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(kamarId) && kamarId != "-")
        {
            var activeInRoom = _scheduleOpRepo.ListActiveSchedulesInRoom(kamarId, request.RoomIn)?.ToList() ?? [];
            var occupied = activeInRoom.FirstOrDefault(x =>
                x.OrderOp.OrderOpId != opCase.OrderOpId &&
                !x.IsVoid &&
                !x.IsDraft &&
                x.Status == OpCaseStateEnum.OpStarted);
            if (occupied is not null)
            {
                throw new KmoBusinessException(
                    KmoErrorCodes.RoomOccupied,
                    $"Kamar operasi sedang digunakan oleh order {occupied.OrderOp.OrderOpId}.",
                    409,
                    new { roomId = kamarId, conflictingOrderOpId = occupied.OrderOp.OrderOpId });
            }
        }

        var seededTeam = scheduleOp.ListPpa.Select(x => (
            ActorId: x.Ppa.PpaId,
            Role: string.IsNullOrWhiteSpace(x.Profesi.ProfesiName) ? "TIM_OP" : x.Profesi.ProfesiName,
            CoreTeam: x.NoUrut <= 3 || x.Profesi == ProfesiType.Dokter || x.Profesi == ProfesiType.Perawat));

        var plannedTariffs = !string.IsNullOrWhiteSpace(orderOp.TarifOperasi?.TarifId) && orderOp.TarifOperasi.TarifId != "-"
            ? new[] { orderOp.TarifOperasi.TarifId }
            : Array.Empty<string>();

        var pendingEmr = (clearanceOpt.HasValue &&
            clearanceOpt.Value.ClearanceStatus == PreOpClearanceStatusEnum.EmergencyOverridden &&
            clearanceOpt.Value.StatusSignOffOverrideEmr == PreOpOverrideEmrSignOffStatusEnum.PendingEmrSignOff)
            || hasValidCitoOverride;

        opCase.StartIntraOp(
            request.RoomIn,
            seededTeam,
            request.CitoOverride,
            request.CitoOverrideReason,
            pendingEmr);

        var nextVersion = Math.Max(opCase.AggregateVersion, request.Context.AggregateVersion + 1);
        var response = KmoCommandGuards.BuildResponse(opCase, nextVersion, plannedTariffIds: plannedTariffs);

        using var tx = TransHelper.NewScope();
        _opCaseRepo.SaveChanges(opCase);
        KmoCommandGuards.AppendAudit(
            _auditRepo, _tglJamProvider, opCase.OrderOpId, ActionName,
            request.Context, nextVersion, response, request.CitoOverrideReason);
        tx.Complete();

        return Task.FromResult(response);
    }
}

public sealed class KmoSaveProgressHandler : IRequestHandler<KmoSaveProgressCommand, KmoOperationResponse>
{
    private const string ActionName = "SAVE_PROGRESS";
    private readonly IOpCaseRepo _opCaseRepo;
    private readonly IOrderOpRepo _orderOpRepo;
    private readonly IOperativeProcedureAuditRepo _auditRepo;
    private readonly ITglJamProvider _tglJamProvider;

    public KmoSaveProgressHandler(
        IOpCaseRepo opCaseRepo,
        IOrderOpRepo orderOpRepo,
        IOperativeProcedureAuditRepo auditRepo,
        ITglJamProvider tglJamProvider)
    {
        _opCaseRepo = opCaseRepo;
        _orderOpRepo = orderOpRepo;
        _auditRepo = auditRepo;
        _tglJamProvider = tglJamProvider;
    }

    public Task<KmoOperationResponse> Handle(KmoSaveProgressCommand request, CancellationToken cancellationToken)
    {
        var (_, opCase, cached) = KmoCommandGuards.Prepare(
            _opCaseRepo, _orderOpRepo, _auditRepo, request.OrderOpId, ActionName, request.Context);
        if (cached is not null)
            return Task.FromResult(cached);

        opCase.SaveProgress(request.RoomIn, request.Values);
        var nextVersion = Math.Max(opCase.AggregateVersion, request.Context.AggregateVersion + 1);
        var response = KmoCommandGuards.BuildResponse(opCase, nextVersion);

        using var tx = TransHelper.NewScope();
        _opCaseRepo.SaveChanges(opCase);
        KmoCommandGuards.AppendAudit(_auditRepo, _tglJamProvider, opCase.OrderOpId, ActionName, request.Context, nextVersion, response);
        tx.Complete();

        return Task.FromResult(response);
    }
}

public sealed class KmoWhoChecklistHandler : IRequestHandler<KmoWhoChecklistCommand, KmoOperationResponse>
{
    private const string ActionName = "WHO_CHECKLIST";
    private readonly IOpCaseRepo _opCaseRepo;
    private readonly IOrderOpRepo _orderOpRepo;
    private readonly IOperativeProcedureAuditRepo _auditRepo;
    private readonly ITglJamProvider _tglJamProvider;

    public KmoWhoChecklistHandler(
        IOpCaseRepo opCaseRepo,
        IOrderOpRepo orderOpRepo,
        IOperativeProcedureAuditRepo auditRepo,
        ITglJamProvider tglJamProvider)
    {
        _opCaseRepo = opCaseRepo;
        _orderOpRepo = orderOpRepo;
        _auditRepo = auditRepo;
        _tglJamProvider = tglJamProvider;
    }

    public Task<KmoOperationResponse> Handle(KmoWhoChecklistCommand request, CancellationToken cancellationToken)
    {
        var (_, opCase, cached) = KmoCommandGuards.Prepare(
            _opCaseRepo, _orderOpRepo, _auditRepo, request.OrderOpId, ActionName, request.Context);
        if (cached is not null)
            return Task.FromResult(cached);

        var checklist = new WhoChecklistModel(
            request.TimeOutComplete,
            request.SignOutComplete,
            request.GauzeAndInstrumentCountMatch,
            request.SpecimenReference);
        var now = _tglJamProvider.Now;
        if (checklist.IsComplete && now != default && now.Year < 3000)
            checklist.Complete(now);
        opCase.SetWhoChecklist(checklist);
        var nextVersion = Math.Max(opCase.AggregateVersion, request.Context.AggregateVersion + 1);
        var response = KmoCommandGuards.BuildResponse(opCase, nextVersion);

        using var tx = TransHelper.NewScope();
        _opCaseRepo.SaveChanges(opCase);
        KmoCommandGuards.AppendAudit(_auditRepo, _tglJamProvider, opCase.OrderOpId, ActionName, request.Context, nextVersion, response);
        tx.Complete();

        return Task.FromResult(response);
    }
}

public sealed class KmoActualTeamHandler : IRequestHandler<KmoActualTeamCommand, KmoOperationResponse>
{
    private const string ActionName = "ACTUAL_TEAM";
    private readonly IOpCaseRepo _opCaseRepo;
    private readonly IOrderOpRepo _orderOpRepo;
    private readonly IOperativeProcedureAuditRepo _auditRepo;
    private readonly ITglJamProvider _tglJamProvider;

    public KmoActualTeamHandler(
        IOpCaseRepo opCaseRepo,
        IOrderOpRepo orderOpRepo,
        IOperativeProcedureAuditRepo auditRepo,
        ITglJamProvider tglJamProvider)
    {
        _opCaseRepo = opCaseRepo;
        _orderOpRepo = orderOpRepo;
        _auditRepo = auditRepo;
        _tglJamProvider = tglJamProvider;
    }

    public Task<KmoOperationResponse> Handle(KmoActualTeamCommand request, CancellationToken cancellationToken)
    {
        var (_, opCase, cached) = KmoCommandGuards.Prepare(
            _opCaseRepo, _orderOpRepo, _auditRepo, request.OrderOpId, ActionName, request.Context);
        if (cached is not null)
            return Task.FromResult(cached);

        var members = request.Members ?? [];
        opCase.SetActualTeam(members.Select(x => (x.ActorId, x.Role, x.CoreTeam)));
        var nextVersion = Math.Max(opCase.AggregateVersion, request.Context.AggregateVersion + 1);
        var response = KmoCommandGuards.BuildResponse(opCase, nextVersion);

        using var tx = TransHelper.NewScope();
        _opCaseRepo.SaveChanges(opCase);
        KmoCommandGuards.AppendAudit(_auditRepo, _tglJamProvider, opCase.OrderOpId, ActionName, request.Context, nextVersion, response);
        tx.Complete();

        return Task.FromResult(response);
    }
}

public sealed class KmoFinishHandler : IRequestHandler<KmoFinishCommand, KmoOperationResponse>
{
    private const string ActionName = "FINISH";
    private readonly IOpCaseRepo _opCaseRepo;
    private readonly IOrderOpRepo _orderOpRepo;
    private readonly IScheduleOpRepo _scheduleOpRepo;
    private readonly IOperativeProcedureAuditRepo _auditRepo;
    private readonly IKmoServiceBillingService _billingService;
    private readonly ITglJamProvider _tglJamProvider;

    public KmoFinishHandler(
        IOpCaseRepo opCaseRepo,
        IOrderOpRepo orderOpRepo,
        IScheduleOpRepo scheduleOpRepo,
        IOperativeProcedureAuditRepo auditRepo,
        IKmoServiceBillingService billingService,
        ITglJamProvider tglJamProvider)
    {
        _opCaseRepo = opCaseRepo;
        _orderOpRepo = orderOpRepo;
        _scheduleOpRepo = scheduleOpRepo;
        _auditRepo = auditRepo;
        _billingService = billingService;
        _tglJamProvider = tglJamProvider;
    }

    public async Task<KmoOperationResponse> Handle(KmoFinishCommand request, CancellationToken cancellationToken)
    {
        var (orderOp, opCase, cached) = KmoCommandGuards.Prepare(
            _opCaseRepo, _orderOpRepo, _auditRepo, request.OrderOpId, ActionName, request.Context);
        if (cached is not null)
            return cached;

        var scheduleOp = KmoCommandGuards.ResolveSchedule(_scheduleOpRepo, orderOp, opCase);
        var kamarId = scheduleOp?.KamarOp?.KamarId ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(kamarId) && kamarId != "-")
        {
            var activeInRoom = _scheduleOpRepo.ListActiveSchedulesInRoom(kamarId, request.RoomOut)?.ToList() ?? [];
            foreach (var other in activeInRoom.Where(x => x.OrderOp.OrderOpId != opCase.OrderOpId && !x.IsVoid && !x.IsDraft))
            {
                var otherOrder = _orderOpRepo.LoadEntity(OrderOpModel.Key(other.OrderOp.OrderOpId)).GetValueOrDefault();
                if (otherOrder is null) continue;
                var otherCase = _opCaseRepo.LoadEntity(otherOrder).GetValueOrDefault();
                if (otherCase is null || otherCase.RoomInDate.Year >= 3000) continue;

                var otherEnd = otherCase.RoomOutDate.Year < 3000 ? otherCase.RoomOutDate : DateTime.MaxValue;
                if (otherCase.RoomInDate < request.RoomOut && otherEnd > opCase.RoomInDate)
                {
                    throw new KmoBusinessException(
                        KmoErrorCodes.RoomOccupied,
                        $"Rentang waktu kamar operasi tumpang tindih dengan order {other.OrderOp.OrderOpId}.",
                        409,
                        new { roomId = kamarId, conflictingOrderOpId = other.OrderOp.OrderOpId });
                }
            }
        }

        opCase.FinishIntraOp(request.RoomOut);

        var tariffIds = !string.IsNullOrWhiteSpace(orderOp.TarifOperasi?.TarifId) && orderOp.TarifOperasi.TarifId != "-"
            ? new[] { orderOp.TarifOperasi.TarifId }
            : Array.Empty<string>();

        using var tx = TransHelper.NewScope();
        var postedBillingIds = await _billingService.PostServiceBillingAsync(
            opCase, orderOp, scheduleOp, tariffIds, request.Context.ActorId, cancellationToken);

        var nextVersion = Math.Max(opCase.AggregateVersion, request.Context.AggregateVersion + 1);
        var response = KmoCommandGuards.BuildResponse(
            opCase, nextVersion, plannedTariffIds: tariffIds, postedBillingIds: postedBillingIds);

        _opCaseRepo.SaveChanges(opCase);
        KmoCommandGuards.AppendAudit(
            _auditRepo, _tglJamProvider, opCase.OrderOpId, ActionName,
            request.Context, nextVersion, response,
            postingReference: string.Join(",", postedBillingIds));
        tx.Complete();

        return response;
    }
}

public sealed class KmoEarlyExitHandler : IRequestHandler<KmoEarlyExitCommand, KmoOperationResponse>
{
    private const string ActionName = "EARLY_EXIT";
    private readonly IOpCaseRepo _opCaseRepo;
    private readonly IOrderOpRepo _orderOpRepo;
    private readonly IScheduleOpRepo _scheduleOpRepo;
    private readonly IOperativeProcedureAuditRepo _auditRepo;
    private readonly IKmoServiceBillingService _billingService;
    private readonly IKmoEarlyExitMaterialRouter _materialRouter;
    private readonly ITglJamProvider _tglJamProvider;

    public KmoEarlyExitHandler(
        IOpCaseRepo opCaseRepo,
        IOrderOpRepo orderOpRepo,
        IScheduleOpRepo scheduleOpRepo,
        IOperativeProcedureAuditRepo auditRepo,
        IKmoServiceBillingService billingService,
        IKmoEarlyExitMaterialRouter materialRouter,
        ITglJamProvider tglJamProvider)
    {
        _opCaseRepo = opCaseRepo;
        _orderOpRepo = orderOpRepo;
        _scheduleOpRepo = scheduleOpRepo;
        _auditRepo = auditRepo;
        _billingService = billingService;
        _materialRouter = materialRouter;
        _tglJamProvider = tglJamProvider;
    }

    public async Task<KmoOperationResponse> Handle(KmoEarlyExitCommand request, CancellationToken cancellationToken)
    {
        var (orderOp, opCase, cached) = KmoCommandGuards.Prepare(
            _opCaseRepo, _orderOpRepo, _auditRepo, request.OrderOpId, ActionName, request.Context);
        if (cached is not null)
            return cached;

        var confirmedTariffIds = (request.ConfirmedTariffIds ?? [])
            .Where(x => !string.IsNullOrWhiteSpace(x) && x != "-")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        opCase.EarlyExit(
            request.RoomOut,
            request.InstructingDoctorId,
            request.Reason,
            hasConfirmedTariffs: confirmedTariffIds.Count > 0);

        var scheduleOp = KmoCommandGuards.ResolveSchedule(_scheduleOpRepo, orderOp, opCase);

        using var tx = TransHelper.NewScope();
        var postedBillingIds = confirmedTariffIds.Count > 0
            ? await _billingService.PostServiceBillingAsync(
                opCase, orderOp, scheduleOp, confirmedTariffIds, request.Context.ActorId, cancellationToken)
            : Array.Empty<string>();

        if (request.OpenedSterileMaterials is { Count: > 0 })
        {
            _materialRouter.RouteOpenedSterileMaterialToRsCost(
                opCase, request.OpenedSterileMaterials, request.Context.ActorId);
        }

        var nextVersion = Math.Max(opCase.AggregateVersion, request.Context.AggregateVersion + 1);
        var response = KmoCommandGuards.BuildResponse(
            opCase, nextVersion, plannedTariffIds: confirmedTariffIds, postedBillingIds: postedBillingIds);

        _opCaseRepo.SaveChanges(opCase);
        KmoCommandGuards.AppendAudit(
            _auditRepo, _tglJamProvider, opCase.OrderOpId, ActionName,
            request.Context, nextVersion, response,
            reasonOverride: request.Reason,
            postingReference: string.Join(",", postedBillingIds));
        tx.Complete();

        return response;
    }
}
