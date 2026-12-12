using Bilreg.Domain.IgdContext.IgdVisitFeature;

namespace Bilreg.Application.IgdContext.IgdVisitFeature.TriageEngine;

public record TriageEngineResult(
    TriageMethodEnum Method,
    TriageLevelEnum Level,
    TriageColorEnum Color,
    DateTime LastTriageAt,
    DateTime? NextReTriageAt);

public interface ITriageMethodEngine
{
    TriageMethodEnum Method { get; }
    TriageEngineResult Calculate(AtsAssessmentType assessment, DateTime assessedAt);
}

public interface ITriageMethodEngineResolver
{
    ITriageMethodEngine Resolve(TriageMethodEnum method);
}

public class TriageMethodEngineResolver : ITriageMethodEngineResolver
{
    private readonly IReadOnlyDictionary<TriageMethodEnum, ITriageMethodEngine> _engines;

    public TriageMethodEngineResolver(IEnumerable<ITriageMethodEngine> engines)
    {
        _engines = engines.ToDictionary(x => x.Method, x => x);
    }

    public ITriageMethodEngine Resolve(TriageMethodEnum method)
    {
        if (!_engines.TryGetValue(method, out var engine))
            throw new ArgumentException($"Triage method '{method.ToCode()}' is not registered.");
        return engine;
    }
}

public record TriageComponentEvaluation(
    TriageMethodEnum Method,
    TriageLevelEnum Level,
    TriageColorEnum Color,
    int Score,
    int AirwaysComponentScore,
    int BreathingComponentScore,
    int CirculationComponentScore,
    int GcsComponentScore,
    DateTime LastTriageAt,
    DateTime? NextReTriageAt);

public class AtsTriageEngine : ITriageMethodEngine
{
    public TriageMethodEnum Method => TriageMethodEnum.Ats;

    public TriageEngineResult Calculate(AtsAssessmentType assessment, DateTime assessedAt)
    {
        var eval = EvaluateDetailed(assessment, assessedAt);
        return new TriageEngineResult(
            Method: eval.Method,
            Level: eval.Level,
            Color: eval.Color,
            LastTriageAt: eval.LastTriageAt,
            NextReTriageAt: eval.NextReTriageAt);
    }

    public TriageComponentEvaluation EvaluateDetailed(AtsAssessmentType assessment, DateTime assessedAt)
    {
        var airwaysComponent = DetermineAirwaysScore(assessment.AirwaysScore);
        var breathingComponent = DetermineBreathingOrCirculationScore(assessment.BreathingScore);
        var circulationComponent = DetermineBreathingOrCirculationScore(assessment.BloodCirculationScore);
        var gcsTotal = assessment.GcsEyeScore + assessment.GcsMotorScore + assessment.GcsVoiceScore;
        var gcsComponent = DetermineGcsSeverity(gcsTotal);

        var maxScore = Math.Max(
            Math.Max(airwaysComponent, breathingComponent),
            Math.Max(circulationComponent, gcsComponent));

        var level = maxScore switch
        {
            >= 4 => TriageLevelEnum.Ats1,
            3 => TriageLevelEnum.Ats2,
            2 => TriageLevelEnum.Ats3,
            _ => TriageLevelEnum.Ats4
        };

        var color = level switch
        {
            TriageLevelEnum.Ats1 => TriageColorEnum.Red,
            TriageLevelEnum.Ats2 or TriageLevelEnum.Ats3 => TriageColorEnum.Yellow,
            TriageLevelEnum.Ats4 or TriageLevelEnum.Ats5 => TriageColorEnum.Green,
            _ => TriageColorEnum.Unknown,
        };

        var interval = level.ToReAssessmentInterval();
        return new TriageComponentEvaluation(
            Method: Method,
            Level: level,
            Color: color,
            Score: maxScore,
            AirwaysComponentScore: airwaysComponent,
            BreathingComponentScore: breathingComponent,
            CirculationComponentScore: circulationComponent,
            GcsComponentScore: gcsComponent,
            LastTriageAt: assessedAt,
            NextReTriageAt: interval.HasValue ? assessedAt.Add(interval.Value) : null);
    }

    private static int DetermineAirwaysScore(int airways) => airways == 0 ? 1 : 4;

    private static int DetermineBreathingOrCirculationScore(int score) => score switch
    {
        <= 0 => 1,
        1 => 2,
        2 => 3,
        _ => 4
    };

    private static int DetermineGcsSeverity(int gcs) => gcs switch
    {
        > 14 => 1,
        >= 13 => 2,
        >= 9 => 3,
        _ => 4
    };
}
