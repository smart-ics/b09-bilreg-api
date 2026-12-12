using Bilreg.Application.IgdContext.Integration;
using Bilreg.Domain.IgdContext.IgdVisitFeature;
using Microsoft.Extensions.Options;

namespace Bilreg.Application.IgdContext.IgdVisitFeature.TriageEngine;

public record TriageEvaluationResult(
    TriageMethodEnum Method,
    TriageLevelEnum Level,
    TriageColorEnum Color,
    int Score,
    int AirwaysComponentScore,
    int BreathingComponentScore,
    int CirculationComponentScore,
    int GcsComponentScore,
    DateTime LastTriageAt,
    DateTime? NextReTriageAt,
    bool IsFallback,
    string? FallbackReason);

/// <summary>
/// Evaluates IGD triage using SMASS as the primary rule source with automatic
/// fallback to the aligned local <see cref="AtsTriageEngine"/> when SMASS is
/// disabled, unreachable, or returns an invalid result (architecture TD-04).
/// </summary>
public interface ITriageEvaluationService
{
    Task<TriageEvaluationResult> Evaluate(
        AtsAssessmentType assessment,
        IgdVisitVitalSignType? vitalSign,
        DateTime assessedAt,
        CancellationToken cancellationToken = default);
}

public class TriageEvaluationService : ITriageEvaluationService
{
    private readonly ISmassAssessmentGateway _smassGateway;
    private readonly ITriageMethodEngineResolver _engineResolver;
    private readonly IgdVisitOptions _igdVisitOptions;

    public TriageEvaluationService(
        ISmassAssessmentGateway smassGateway,
        ITriageMethodEngineResolver engineResolver,
        IOptions<IgdVisitOptions> igdVisitOptions)
    {
        _smassGateway = smassGateway;
        _engineResolver = engineResolver;
        _igdVisitOptions = igdVisitOptions.Value;
    }

    public async Task<TriageEvaluationResult> Evaluate(
        AtsAssessmentType assessment,
        IgdVisitVitalSignType? vitalSign,
        DateTime assessedAt,
        CancellationToken cancellationToken = default)
    {
        if (!_igdVisitOptions.EnableSmassIntegration)
            return EvaluateLocalFallback(assessment, assessedAt, "Integrasi SMASS tidak aktif.");

        var request = new SmassEvaluateIgdTriageRequest
        {
            AirwaysScore = assessment.AirwaysScore,
            BreathingScore = assessment.BreathingScore,
            BloodCirculationScore = assessment.BloodCirculationScore,
            GcsEyeScore = assessment.GcsEyeScore,
            GcsMotorScore = assessment.GcsMotorScore,
            GcsVoiceScore = assessment.GcsVoiceScore,
            Sistole = vitalSign?.Sistole,
            Diastole = vitalSign?.Diastole,
            HeartRate = vitalSign?.HeartRate,
            RespiratoryRate = vitalSign?.RespiratoryRate,
            Spo2 = vitalSign?.Spo2,
            BodyTemp = vitalSign?.BodyTemp
        };

        var smassResult = await _smassGateway.EvaluateIgdTriage(request, cancellationToken);
        if (!smassResult.Success)
        {
            var reason = string.IsNullOrWhiteSpace(smassResult.ErrorMessage)
                ? "Evaluasi SMASS gagal."
                : smassResult.ErrorMessage;
            return EvaluateLocalFallback(assessment, assessedAt, reason);
        }

        var level = (smassResult.AtsLevel ?? string.Empty).Trim().ToUpperInvariant().ToTriageLevelEnum();
        var color = (smassResult.TriageColor ?? string.Empty).Trim().ToUpperInvariant().ToTriageColorEnum();

        if (level == TriageLevelEnum.Unknown || color == TriageColorEnum.Unknown)
        {
            return EvaluateLocalFallback(
                assessment,
                assessedAt,
                $"Hasil evaluasi SMASS tidak valid (Level: '{smassResult.AtsLevel}', Color: '{smassResult.TriageColor}').");
        }

        var interval = level.ToReAssessmentInterval();
        return new TriageEvaluationResult(
            Method: TriageMethodEnum.Ats,
            Level: level,
            Color: color,
            Score: smassResult.TriageScore,
            AirwaysComponentScore: smassResult.AirwaysComponentScore,
            BreathingComponentScore: smassResult.BreathingComponentScore,
            CirculationComponentScore: smassResult.CirculationComponentScore,
            GcsComponentScore: smassResult.GcsComponentScore,
            LastTriageAt: assessedAt,
            NextReTriageAt: interval.HasValue ? assessedAt.Add(interval.Value) : null,
            IsFallback: false,
            FallbackReason: null);
    }

    private TriageEvaluationResult EvaluateLocalFallback(
        AtsAssessmentType assessment,
        DateTime assessedAt,
        string fallbackReason)
    {
        var engine = _engineResolver.Resolve(TriageMethodEnum.Ats);
        if (engine is AtsTriageEngine atsEngine)
        {
            var detailed = atsEngine.EvaluateDetailed(assessment, assessedAt);
            return new TriageEvaluationResult(
                Method: detailed.Method,
                Level: detailed.Level,
                Color: detailed.Color,
                Score: detailed.Score,
                AirwaysComponentScore: detailed.AirwaysComponentScore,
                BreathingComponentScore: detailed.BreathingComponentScore,
                CirculationComponentScore: detailed.CirculationComponentScore,
                GcsComponentScore: detailed.GcsComponentScore,
                LastTriageAt: detailed.LastTriageAt,
                NextReTriageAt: detailed.NextReTriageAt,
                IsFallback: true,
                FallbackReason: fallbackReason);
        }

        var fallback = engine.Calculate(assessment, assessedAt);
        return new TriageEvaluationResult(
            Method: fallback.Method,
            Level: fallback.Level,
            Color: fallback.Color,
            Score: 0,
            AirwaysComponentScore: 0,
            BreathingComponentScore: 0,
            CirculationComponentScore: 0,
            GcsComponentScore: 0,
            LastTriageAt: fallback.LastTriageAt,
            NextReTriageAt: fallback.NextReTriageAt,
            IsFallback: true,
            FallbackReason: fallbackReason);
    }
}
