using System.Text.Json;
using Bilreg.Application.BedUsageContext.WardFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using MediatR;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;

public sealed class KmoPacuProgressHandler : IRequestHandler<KmoPacuProgressCommand, KmoOperationResponse>
{
    private const string ActionName = "PACU_PROGRESS";
    private readonly IOpCaseRepo _opCaseRepo;
    private readonly IOrderOpRepo _orderOpRepo;
    private readonly IOperativeProcedureAuditRepo _auditRepo;
    private readonly ITglJamProvider _tglJamProvider;
    private readonly IKamarRepo? _kamarRepo;

    public KmoPacuProgressHandler(
        IOpCaseRepo opCaseRepo,
        IOrderOpRepo orderOpRepo,
        IOperativeProcedureAuditRepo auditRepo,
        ITglJamProvider tglJamProvider,
        IKamarRepo? kamarRepo = null)
    {
        _opCaseRepo = opCaseRepo;
        _orderOpRepo = orderOpRepo;
        _auditRepo = auditRepo;
        _tglJamProvider = tglJamProvider;
        _kamarRepo = kamarRepo;
    }

    public Task<KmoOperationResponse> Handle(KmoPacuProgressCommand request, CancellationToken cancellationToken)
    {
        var (_, opCase, idempotent) = KmoCommandGuards.Prepare(
            _opCaseRepo, _orderOpRepo, _auditRepo, request.OrderOpId, ActionName, request.Context);
        if (idempotent is not null)
            return Task.FromResult(idempotent);

        if (!string.IsNullOrWhiteSpace(request.KamarId) && _kamarRepo is not null)
        {
            _ = _kamarRepo.LoadEntity(KamarType.Key(request.KamarId.Trim()))
                .GetValueOrThrow($"Kamar ID {request.KamarId.Trim()} tidak ditemukan.");
        }

        opCase.SavePacuProgress(
            request.RecoveryNotes,
            request.TransferDestination.ToString(),
            request.KamarId);

        var response = KmoCommandGuards.BuildResponse(opCase, opCase.AggregateVersion);

        using var trans = TransHelper.NewScope();
        _opCaseRepo.SaveChanges(opCase);
        KmoCommandGuards.AppendAudit(
            _auditRepo, _tglJamProvider, opCase.OrderOpId, ActionName, request.Context, opCase.AggregateVersion, response);
        trans.Complete();

        return Task.FromResult(response);
    }
}

public sealed class KmoDischargeHandler : IRequestHandler<KmoDischargeCommand, KmoOperationResponse>
{
    private const string ActionName = "DISCHARGE";
    private readonly IOpCaseRepo _opCaseRepo;
    private readonly IOrderOpRepo _orderOpRepo;
    private readonly IDischargeOpRepo _dischargeOpRepo;
    private readonly IKamarRepo _kamarRepo;
    private readonly IOperationMaterialStagingRepo _materialStagingRepo;
    private readonly IOperativeProcedureAuditRepo _auditRepo;
    private readonly ITglJamProvider _tglJamProvider;

    public KmoDischargeHandler(
        IOpCaseRepo opCaseRepo,
        IOrderOpRepo orderOpRepo,
        IDischargeOpRepo dischargeOpRepo,
        IKamarRepo kamarRepo,
        IOperationMaterialStagingRepo materialStagingRepo,
        IOperativeProcedureAuditRepo auditRepo,
        ITglJamProvider tglJamProvider)
    {
        _opCaseRepo = opCaseRepo;
        _orderOpRepo = orderOpRepo;
        _dischargeOpRepo = dischargeOpRepo;
        _kamarRepo = kamarRepo;
        _materialStagingRepo = materialStagingRepo;
        _auditRepo = auditRepo;
        _tglJamProvider = tglJamProvider;
    }

    public Task<KmoOperationResponse> Handle(KmoDischargeCommand request, CancellationToken cancellationToken)
    {
        var (orderOp, opCase, idempotent) = KmoCommandGuards.Prepare(
            _opCaseRepo, _orderOpRepo, _auditRepo, request.OrderOpId, ActionName, request.Context);
        if (idempotent is not null)
            return Task.FromResult(idempotent);

        if (opCase.OrderOpState != OpCaseStateEnum.RecoveryStarted)
        {
            throw new KmoBusinessException(
                "KMO_INVALID_STATE",
                $"Discharge hanya dapat dilakukan saat berstatus RecoveryStarted. Status saat ini: {opCase.OrderOpState}.",
                409);
        }

        var staging = _materialStagingRepo.LoadByOrderOpId(request.OrderOpId).GetValueOrDefault();
        var isStagedUnfinalized =
            string.Equals(opCase.StatusMaterialUsage, KmoMaterialStatusDb.Staged, StringComparison.OrdinalIgnoreCase) ||
            (staging is not null && string.Equals(staging.MaterialStatus, KmoMaterialStatusDb.Staged, StringComparison.OrdinalIgnoreCase));

        if (isStagedUnfinalized)
        {
            throw new KmoBusinessException(
                KmoErrorCodes.MaterialNotFinalized,
                "Material operasi belum difinalisasi. Selesaikan finalisasi material atau ajukan Emergency Override.",
                422,
                new
                {
                    orderOpId = request.OrderOpId,
                    materialStatus = staging?.MaterialStatus ?? opCase.StatusMaterialUsage
                });
        }

        var pacuProgress = opCase.GetPacuProgress();
        var effectiveKamarId = !string.IsNullOrWhiteSpace(request.KamarId)
            ? request.KamarId.Trim()
            : pacuProgress.KamarId;

        var requiresKamar =
            string.Equals(pacuProgress.TransferDestination, nameof(KmoPacuDestination.InpatientWard), StringComparison.OrdinalIgnoreCase) ||
            string.Equals(pacuProgress.TransferDestination, nameof(KmoPacuDestination.Icu), StringComparison.OrdinalIgnoreCase);

        KamarType kamar;
        if (!string.IsNullOrWhiteSpace(effectiveKamarId))
        {
            kamar = _kamarRepo.LoadEntity(KamarType.Key(effectiveKamarId))
                .GetValueOrThrow($"Kamar ID {effectiveKamarId} tidak ditemukan.");
        }
        else if (!requiresKamar)
        {
            kamar = KamarType.Default;
        }
        else
        {
            throw new KmoBusinessException(
                "KMO_KAMAR_REQUIRED",
                "Kamar tujuan wajib diisi untuk discharge ke ruang rawat inap atau ICU.",
                422,
                new { orderOpId = request.OrderOpId, transferDestination = pacuProgress.TransferDestination });
        }

        var occurredAt = _tglJamProvider.Now;
        var postOpNote = !string.IsNullOrWhiteSpace(request.PostOpNote)
            ? request.PostOpNote.Trim()
            : (string.IsNullOrWhiteSpace(pacuProgress.RecoveryNotes) ? "-" : pacuProgress.RecoveryNotes);
        var condition = request.PatientCondition.HasValue
            ? (PatientConditionEnum)request.PatientCondition.Value
            : PatientConditionEnum.Stable;

        var discharge = DischargeOpModel.Create(
            orderOp,
            occurredAt,
            kamar,
            condition,
            postOpNote,
            request.Context.ActorId,
            occurredAt);

        opCase.DischargePacu(discharge, occurredAt);

        var response = KmoCommandGuards.BuildResponse(opCase, opCase.AggregateVersion) with
        {
            MaterialId = staging?.MaterialId,
            MaterialVersion = staging?.MaterialVersion ?? 0
        };

        using var trans = TransHelper.NewScope();
        _dischargeOpRepo.SaveChanges(discharge);
        _opCaseRepo.SaveChanges(opCase);
        KmoCommandGuards.AppendAudit(
            _auditRepo, _tglJamProvider, opCase.OrderOpId, ActionName, request.Context, opCase.AggregateVersion, response);
        trans.Complete();

        return Task.FromResult(response);
    }
}

public sealed class KmoEmergencyDischargeOverrideHandler : IRequestHandler<KmoEmergencyDischargeOverrideCommand, KmoOperationResponse>
{
    private const string ActionName = "EMERGENCY_DISCHARGE_OVERRIDE";
    private readonly IOpCaseRepo _opCaseRepo;
    private readonly IOrderOpRepo _orderOpRepo;
    private readonly IOperationMaterialStagingRepo _materialStagingRepo;
    private readonly IOperativeProcedureAuditRepo _auditRepo;
    private readonly ITglJamProvider _tglJamProvider;
    private readonly IKmoConfigResolver? _configResolver;

    public KmoEmergencyDischargeOverrideHandler(
        IOpCaseRepo opCaseRepo,
        IOrderOpRepo orderOpRepo,
        IOperationMaterialStagingRepo materialStagingRepo,
        IOperativeProcedureAuditRepo auditRepo,
        ITglJamProvider tglJamProvider,
        IKmoConfigResolver? configResolver = null)
    {
        _opCaseRepo = opCaseRepo;
        _orderOpRepo = orderOpRepo;
        _materialStagingRepo = materialStagingRepo;
        _auditRepo = auditRepo;
        _tglJamProvider = tglJamProvider;
        _configResolver = configResolver;
    }

    public Task<KmoOperationResponse> Handle(KmoEmergencyDischargeOverrideCommand request, CancellationToken cancellationToken)
    {
        var (_, opCase, idempotent) = KmoCommandGuards.Prepare(
            _opCaseRepo, _orderOpRepo, _auditRepo, request.OrderOpId, ActionName, request.Context);
        if (idempotent is not null)
            return Task.FromResult(idempotent);

        if (opCase.OrderOpState != OpCaseStateEnum.RecoveryStarted)
        {
            throw new KmoBusinessException(
                "KMO_INVALID_STATE",
                $"Emergency override hanya dapat dilakukan saat berstatus RecoveryStarted. Status saat ini: {opCase.OrderOpState}.",
                409);
        }

        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 10)
        {
            throw new KmoBusinessException(
                "KMO_INVALID_OVERRIDE_REASON",
                "Alasan emergency override minimal 10 karakter.",
                422);
        }

        var staging = _materialStagingRepo.LoadByOrderOpId(request.OrderOpId).GetValueOrDefault();
        if (staging is null ||
            staging.ActiveLines.Count == 0 ||
            string.Equals(staging.MaterialStatus, KmoMaterialStatusDb.NoMaterial, StringComparison.OrdinalIgnoreCase))
        {
            throw new KmoBusinessException(
                KmoErrorCodes.MaterialNotFinalized,
                "Daftar material staging wajib tersimpan sebelum Emergency Override.",
                422,
                new { orderOpId = request.OrderOpId });
        }

        var slaHours = _configResolver?.ResolvePendingMaterialSlaHours() ?? KmoConfigResolver.DefaultPendingMaterialSlaHours;
        var now = _tglJamProvider.Now;
        var dueAt = now.AddHours(slaHours);

        staging.MarkPendingMaterialFinalization(request.Context.ActorId, now, dueAt, request.Reason);
        opCase.UpdateMaterialStatus(KmoMaterialStatusDb.PendingMaterialFinalization);

        var response = KmoCommandGuards.BuildResponse(opCase, opCase.AggregateVersion) with
        {
            MaterialId = staging.MaterialId,
            MaterialVersion = staging.MaterialVersion
        };

        using var trans = TransHelper.NewScope();
        _materialStagingRepo.SaveChanges(staging);
        _opCaseRepo.SaveChanges(opCase);
        _auditRepo.Append(new OperativeProcedureAuditEntry(
            AuditId: Ulid.NewUlid().ToString(),
            OrderOpId: opCase.OrderOpId,
            MaterialId: staging.MaterialId,
            Action: ActionName,
            ActorId: request.Context.ActorId,
            OccurredAt: now,
            Reason: request.Reason.Trim(),
            IdempotencyKey: request.Context.IdempotencyKey,
            AggregateVersion: opCase.AggregateVersion,
            PostingReference: string.Empty,
            Payload: JsonSerializer.Serialize(response)));
        trans.Complete();

        return Task.FromResult(response);
    }
}

public sealed class KmoEmrCallbackHandler : IRequestHandler<KmoEmrCallbackCommand, KmoOperationResponse>
{
    private const string ActionName = "EMR_CALLBACK";
    private readonly IOpCaseRepo _opCaseRepo;
    private readonly IOrderOpRepo _orderOpRepo;
    private readonly IOperativeProcedureAuditRepo _auditRepo;
    private readonly ITglJamProvider _tglJamProvider;

    public KmoEmrCallbackHandler(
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

    public Task<KmoOperationResponse> Handle(KmoEmrCallbackCommand request, CancellationToken cancellationToken)
    {
        var (orderOp, opCase, idempotent) = KmoCommandGuards.Prepare(
            _opCaseRepo, _orderOpRepo, _auditRepo, request.OrderOpId, ActionName, request.Context);
        if (idempotent is not null)
            return Task.FromResult(idempotent);

        if (string.IsNullOrWhiteSpace(request.DoctorId))
        {
            throw new KmoBusinessException(
                "KMO_EMR_DOCTOR_MISMATCH",
                "DoctorId wajib diisi pada EMR callback.",
                422);
        }

        var knownDoctors = CollectKnownDoctorIds(orderOp, opCase);
        if (knownDoctors.Count > 0 && !knownDoctors.Contains(request.DoctorId.Trim()))
        {
            throw new KmoBusinessException(
                "KMO_EMR_DOCTOR_MISMATCH",
                $"Dokter '{request.DoctorId}' tidak cocok dengan dokter pada operasi '{request.OrderOpId}'.",
                422,
                new { orderOpId = request.OrderOpId, doctorId = request.DoctorId });
        }

        opCase.ApplyEmrCallback(request.EmrReference, request.SignOffStatus);

        var response = KmoCommandGuards.BuildResponse(opCase, opCase.AggregateVersion);

        using var trans = TransHelper.NewScope();
        _opCaseRepo.SaveChanges(opCase);
        KmoCommandGuards.AppendAudit(
            _auditRepo, _tglJamProvider, opCase.OrderOpId, ActionName, request.Context, opCase.AggregateVersion, response);
        trans.Complete();

        return Task.FromResult(response);
    }

    private static HashSet<string> CollectKnownDoctorIds(OrderOpModel orderOp, OpCaseModel opCase)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(orderOp.Dokter?.PpaId) && orderOp.Dokter.PpaId != "-")
            ids.Add(orderOp.Dokter.PpaId.Trim());

        foreach (var ppa in opCase.ListPpa)
        {
            if (!string.IsNullOrWhiteSpace(ppa.Ppa?.PpaId) && ppa.Ppa.PpaId != "-")
                ids.Add(ppa.Ppa.PpaId.Trim());
        }

        if (!string.IsNullOrWhiteSpace(opCase.ActualTeamJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(opCase.ActualTeamJson);
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in doc.RootElement.EnumerateArray())
                    {
                        if (item.TryGetProperty("ActorId", out var actorProp) && actorProp.ValueKind == JsonValueKind.String)
                        {
                            var actor = actorProp.GetString();
                            if (!string.IsNullOrWhiteSpace(actor))
                                ids.Add(actor.Trim());
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // Ignore malformed legacy JSON
            }
        }

        return ids;
    }
}
