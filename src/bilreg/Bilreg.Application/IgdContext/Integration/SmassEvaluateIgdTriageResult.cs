namespace Bilreg.Application.IgdContext.Integration;

/// <summary>
/// Outcome of stateless IGD triage evaluation via SMASS (<c>POST /api/Assesment/evaluateIgdTriage</c>).
/// Never throws; failures are represented via <see cref="Success"/> = <c>false</c> and <see cref="ErrorMessage"/>.
/// </summary>
public record SmassEvaluateIgdTriageResult(
    bool Success,
    int TriageScore,
    string? AtsLevel,
    string? TriageColor,
    int AirwaysComponentScore,
    int BreathingComponentScore,
    int CirculationComponentScore,
    int GcsComponentScore,
    string? ErrorMessage);
