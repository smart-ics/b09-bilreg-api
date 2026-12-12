using Bilreg.Application.IgdContext.IgdVisitFeature.TriageEngine;
using Bilreg.Domain.IgdContext.IgdVisitFeature;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.IgdContext.IgdVisitFeature.TriageEngine;

public class AtsTriageEngineTest
{
    private readonly AtsTriageEngine _sut = new();
    private static readonly DateTime AssessedAt = new(2026, 12, 10, 10, 0, 0);

    [Theory]
    [InlineData(0, 0, 0, 4, 6, 5, 1, 1, 1, 1, 1, TriageLevelEnum.Ats4, TriageColorEnum.Green)]
    [InlineData(0, 1, 0, 4, 6, 5, 1, 2, 1, 1, 2, TriageLevelEnum.Ats3, TriageColorEnum.Yellow)]
    [InlineData(0, 0, 1, 4, 6, 5, 1, 1, 2, 1, 2, TriageLevelEnum.Ats3, TriageColorEnum.Yellow)]
    [InlineData(0, 0, 0, 4, 5, 5, 1, 1, 1, 2, 2, TriageLevelEnum.Ats3, TriageColorEnum.Yellow)] // GCS 14 -> 2 -> ATS3 Yellow
    [InlineData(0, 0, 0, 4, 5, 4, 1, 1, 1, 2, 2, TriageLevelEnum.Ats3, TriageColorEnum.Yellow)] // GCS 13 -> 2 -> ATS3 Yellow
    [InlineData(0, 2, 0, 4, 6, 5, 1, 3, 1, 1, 3, TriageLevelEnum.Ats2, TriageColorEnum.Yellow)] // Breathing 2 -> 3 -> ATS2 Yellow
    [InlineData(0, 0, 2, 4, 6, 5, 1, 1, 3, 1, 3, TriageLevelEnum.Ats2, TriageColorEnum.Yellow)] // Circulation 2 -> 3 -> ATS2 Yellow
    [InlineData(0, 0, 0, 3, 5, 4, 1, 1, 1, 3, 3, TriageLevelEnum.Ats2, TriageColorEnum.Yellow)] // GCS 12 -> 3 -> ATS2 Yellow
    [InlineData(0, 0, 0, 2, 4, 3, 1, 1, 1, 3, 3, TriageLevelEnum.Ats2, TriageColorEnum.Yellow)] // GCS 9 -> 3 -> ATS2 Yellow
    [InlineData(1, 0, 0, 4, 6, 5, 4, 1, 1, 1, 4, TriageLevelEnum.Ats1, TriageColorEnum.Red)]    // Airways != 0 -> 4 -> ATS1 Red
    [InlineData(2, 0, 0, 4, 6, 5, 4, 1, 1, 1, 4, TriageLevelEnum.Ats1, TriageColorEnum.Red)]    // Airways 2 -> 4 -> ATS1 Red
    [InlineData(0, 3, 0, 4, 6, 5, 1, 4, 1, 1, 4, TriageLevelEnum.Ats1, TriageColorEnum.Red)]    // Breathing >= 3 -> 4 -> ATS1 Red
    [InlineData(0, 0, 3, 4, 6, 5, 1, 1, 4, 1, 4, TriageLevelEnum.Ats1, TriageColorEnum.Red)]    // Circulation >= 3 -> 4 -> ATS1 Red
    [InlineData(0, 0, 0, 2, 3, 3, 1, 1, 1, 4, 4, TriageLevelEnum.Ats1, TriageColorEnum.Red)]    // GCS 8 -> 4 -> ATS1 Red
    [InlineData(0, 0, 0, 1, 1, 1, 1, 1, 1, 4, 4, TriageLevelEnum.Ats1, TriageColorEnum.Red)]    // GCS 3 -> 4 -> ATS1 Red
    public void EvaluateDetailed_FollowsSmassRules(
        int airways, int breathing, int circulation,
        int gcsEye, int gcsMotor, int gcsVoice,
        int expectedAirwaysComp, int expectedBreathingComp, int expectedCircComp, int expectedGcsComp,
        int expectedScore, TriageLevelEnum expectedLevel, TriageColorEnum expectedColor)
    {
        var assessment = new AtsAssessmentType(airways, breathing, circulation, gcsEye, gcsMotor, gcsVoice);

        var detailed = _sut.EvaluateDetailed(assessment, AssessedAt);
        var engineResult = _sut.Calculate(assessment, AssessedAt);

        detailed.AirwaysComponentScore.Should().Be(expectedAirwaysComp);
        detailed.BreathingComponentScore.Should().Be(expectedBreathingComp);
        detailed.CirculationComponentScore.Should().Be(expectedCircComp);
        detailed.GcsComponentScore.Should().Be(expectedGcsComp);
        detailed.Score.Should().Be(expectedScore);
        detailed.Level.Should().Be(expectedLevel);
        detailed.Color.Should().Be(expectedColor);

        engineResult.Level.Should().Be(expectedLevel);
        engineResult.Color.Should().Be(expectedColor);
        engineResult.LastTriageAt.Should().Be(AssessedAt);
    }
}
