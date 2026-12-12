using Ardalis.GuardClauses;
using Bilreg.Application.IgdContext.IgdVisitFeature.TriageEngine;
using Bilreg.Domain.IgdContext.IgdVisitFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.IgdContext.IgdVisitFeature.UseCases;

public record IgdVisitPreviewTriageQuery(
    int AirwaysScore,
    int BreathingScore,
    int BloodCirculationScore,
    int GcsEyeScore,
    int GcsMotorScore,
    int GcsVoiceScore,
    bool IsManualOverrideBlack = false,
    int? Sistole = null,
    int? Diastole = null,
    int? HeartRate = null,
    int? RespiratoryRate = null,
    int? Spo2 = null,
    decimal? BodyTemp = null)
    : IRequest<IgdVisitPreviewTriageResponse>;

public record IgdVisitPreviewTriageResponse(
    string TriageMethod,
    string TriageLevel,
    string TriageColor,
    int TriageScore,
    int AirwaysComponentScore,
    int BreathingComponentScore,
    int CirculationComponentScore,
    int GcsComponentScore,
    bool IsFallback,
    string? FallbackReason);

public class IgdVisitPreviewTriageHandler : IRequestHandler<IgdVisitPreviewTriageQuery, IgdVisitPreviewTriageResponse>
{
    private readonly ITriageEvaluationService _triageEvaluationService;
    private readonly ITglJamProvider _tglJamProvider;

    public IgdVisitPreviewTriageHandler(
        ITriageEvaluationService triageEvaluationService,
        ITglJamProvider tglJamProvider)
    {
        _triageEvaluationService = triageEvaluationService;
        _tglJamProvider = tglJamProvider;
    }

    public async Task<IgdVisitPreviewTriageResponse> Handle(
        IgdVisitPreviewTriageQuery request,
        CancellationToken cancellationToken)
    {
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

        var assessment = new AtsAssessmentType(
            request.AirwaysScore,
            request.BreathingScore,
            request.BloodCirculationScore,
            request.GcsEyeScore,
            request.GcsMotorScore,
            request.GcsVoiceScore);

        var eval = await _triageEvaluationService.Evaluate(
            assessment,
            vitalSign,
            _tglJamProvider.Now,
            cancellationToken);

        var triageLevel = request.IsManualOverrideBlack ? "HITAM" : eval.Level.ToCode();
        var triageColor = request.IsManualOverrideBlack ? TriageColorEnum.Black.ToCode() : eval.Color.ToCode();

        return new IgdVisitPreviewTriageResponse(
            TriageMethod: eval.Method.ToCode(),
            TriageLevel: triageLevel,
            TriageColor: triageColor,
            TriageScore: eval.Score,
            AirwaysComponentScore: eval.AirwaysComponentScore,
            BreathingComponentScore: eval.BreathingComponentScore,
            CirculationComponentScore: eval.CirculationComponentScore,
            GcsComponentScore: eval.GcsComponentScore,
            IsFallback: eval.IsFallback,
            FallbackReason: eval.FallbackReason);
    }
}
