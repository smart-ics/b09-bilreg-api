using Ardalis.GuardClauses;
using Bilreg.Application.AdmisiContext.PpaFeature;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.IgdContext.Integration;
using Bilreg.Application.IgdContext.IgdVisitFeature.TriageEngine;
using Bilreg.Application.IgdContext.IgdVisitSmassTaskFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.IgdContext.IgdVisitFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using MediatR;
using Microsoft.Extensions.Options;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.IgdContext.IgdVisitFeature.UseCases;

public record IgdVisitAssessTriageCmd(
    string IgdVisitId,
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
    decimal? BodyTemp = null)
    : IRequest<IgdVisitAssessTriageResponse>, IIgdVisitKey;

public record IgdVisitAssessTriageResponse(
    string IgdVisitId,
    int NoTriage,
    string TriageMethod,
    string TriageLevel,
    string TriageColor,
    DateTime LastTriageAt,
    DateTime NextReTriageAt,
    string SmassAssessmentId,
    string SmassGenerationStatus);

public class IgdVisitAssessTriageHandler : IRequestHandler<IgdVisitAssessTriageCmd, IgdVisitAssessTriageResponse>
{
    private readonly IIgdVisitRepo _igdVisitRepo;
    private readonly IPpaRepo _ppaRepo;
    private readonly ITriageEvaluationService _triageEvaluationService;
    private readonly ITglJamProvider _tglJamProvider;
    private readonly IIgdVisitSmassTaskRepo _smassTaskRepo;
    private readonly ISmassAssessmentGateway _smassGateway;
    private readonly IEmrLabelGateway _emrLabelGateway;
    private readonly IRegRepo _regRepo;
    private readonly IgdVisitOptions _igdVisitOptions;

    public IgdVisitAssessTriageHandler(IIgdVisitRepo igdVisitRepo,
        IPpaRepo ppaRepo,
        ITriageEvaluationService triageEvaluationService,
        ITglJamProvider tglJamProvider,
        IIgdVisitSmassTaskRepo smassTaskRepo,
        ISmassAssessmentGateway smassGateway,
        IEmrLabelGateway emrLabelGateway,
        IRegRepo regRepo,
        IOptions<IgdVisitOptions> igdVisitOptions)
    {
        _igdVisitRepo = igdVisitRepo;
        _ppaRepo = ppaRepo;
        _triageEvaluationService = triageEvaluationService;
        _tglJamProvider = tglJamProvider;
        _smassTaskRepo = smassTaskRepo;
        _smassGateway = smassGateway;
        _emrLabelGateway = emrLabelGateway;
        _regRepo = regRepo;
        _igdVisitOptions = igdVisitOptions.Value;
    }

    public async Task<IgdVisitAssessTriageResponse> Handle(IgdVisitAssessTriageCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.IgdVisitId, nameof(request.IgdVisitId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));
        Guard.Against.OutOfRange(request.AirwaysScore, nameof(request.AirwaysScore), 0, 2);
        Guard.Against.OutOfRange(request.BreathingScore, nameof(request.BreathingScore), 0, 5);
        Guard.Against.OutOfRange(request.BloodCirculationScore, nameof(request.BloodCirculationScore), 0, 4);
        Guard.Against.OutOfRange(request.GcsEyeScore, nameof(request.GcsEyeScore), 1, 4);
        Guard.Against.OutOfRange(request.GcsMotorScore, nameof(request.GcsMotorScore), 1, 6);
        Guard.Against.OutOfRange(request.GcsVoiceScore, nameof(request.GcsVoiceScore), 1, 5);

        var vitalSign = IgdVisitVitalSignValidator.ValidateAndCreate(
            request.Sistole,
            request.Diastole,
            request.HeartRate,
            request.RespiratoryRate,
            request.Spo2,
            request.BodyTemp);

        if (request.IsManualOverrideBlack)
        {
            if (string.IsNullOrWhiteSpace(request.OverrideReason) || request.OverrideReason.Trim() == "-")
                throw new ArgumentException("Alasan klinis Manual Override Black wajib diisi.");

            var ppa = _ppaRepo.LoadEntity(PpaType.Key(request.UserId))
                .GetValueOrThrow($"Petugas '{request.UserId}' tidak ditemukan.");

            if (!ppa.IsDokter())
                throw new UnauthorizedAccessException($"Petugas '{request.UserId}' bukan dokter; tidak berwenang menetapkan status Black.");
        }

        var visit = _igdVisitRepo.LoadEntity(request).GetValueOrThrow($"IgdVisit '{request.IgdVisitId}' not found");

        var audit = new AuditInfoType(request.UserId, _tglJamProvider.Now);
        var assessment = new AtsAssessmentType(
            request.AirwaysScore,
            request.BreathingScore,
            request.BloodCirculationScore,
            request.GcsEyeScore,
            request.GcsMotorScore,
            request.GcsVoiceScore);

        var triageResult = await _triageEvaluationService.Evaluate(
            assessment,
            vitalSign,
            audit.Timestamp,
            cancellationToken);
        visit.AssessTriage(
            assessment: assessment,
            method: triageResult.Method,
            level: triageResult.Level,
            color: triageResult.Color,
            notes: request.Notes ?? "-",
            isManualOverrideBlack: request.IsManualOverrideBlack,
            overrideByUserId: request.UserId,
            overrideReason: request.OverrideReason?.Trim() ?? "-",
            nextReTriageAt: triageResult.NextReTriageAt,
            audit: audit,
            vitalSign: vitalSign);

        using (var trans = TransHelper.NewScope())
        {
            _igdVisitRepo.SaveChanges(visit);
            trans.Complete();
        }

        // §6.6 steps 6–9: post-commit SMASS hook (toggle → task upsert → gateway → task save).
        // The HTTP call happens after the TransHelper scope has been disposed and never
        // propagates an exception into this handler (BR-10).
        var smass = await IgdVisitSmassGenerationHook.RunAndLinkIfRegisteredAsync(
            _smassTaskRepo,
            _smassGateway,
            _emrLabelGateway,
            _regRepo,
            _igdVisitOptions,
            visit,
            request.UserId,
            cancellationToken);

        return new IgdVisitAssessTriageResponse(
            visit.IgdVisitId,
            visit.Triage.NoTriage,
            visit.Triage.Method.ToCode(),
            visit.Triage.Level.ToCode(),
            visit.Triage.Color.ToCode(),
            visit.LastTriageAt,
            visit.NextReTriageAt,
            smass.AssessmentId,
            smass.Status);
    }
}
