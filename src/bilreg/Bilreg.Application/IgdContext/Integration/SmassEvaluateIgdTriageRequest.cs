namespace Bilreg.Application.IgdContext.Integration;

/// <summary>
/// Gateway request DTO for <c>POST {Smass:BaseApiUrl}/api/Assesment/evaluateIgdTriage</c>
/// (architecture §4 TD-02/TD-04). <see cref="PaperId"/> is supplied by configuration
/// inside the gateway (<c>IgdVisit:SmassTriagePaperId</c>).
/// </summary>
public record SmassEvaluateIgdTriageRequest
{
    /// <summary>Dedicated IGD Triage Paper id (from <c>IgdVisit:SmassTriagePaperId</c>).</summary>
    public string PaperId { get; init; } = string.Empty;

    public int AirwaysScore { get; init; }
    public int BreathingScore { get; init; }
    public int BloodCirculationScore { get; init; }
    public int GcsEyeScore { get; init; }
    public int GcsMotorScore { get; init; }
    public int GcsVoiceScore { get; init; }

    public int? Sistole { get; init; }
    public int? Diastole { get; init; }
    public int? HeartRate { get; init; }
    public int? RespiratoryRate { get; init; }
    public int? Spo2 { get; init; }
    public decimal? BodyTemp { get; init; }
}
