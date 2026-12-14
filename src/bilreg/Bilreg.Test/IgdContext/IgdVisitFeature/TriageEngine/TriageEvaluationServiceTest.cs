using Bilreg.Application.IgdContext;
using Bilreg.Application.IgdContext.IgdVisitFeature.TriageEngine;
using Bilreg.Application.IgdContext.Integration;
using Bilreg.Domain.IgdContext.IgdVisitFeature;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace Bilreg.Test.IgdContext.IgdVisitFeature.TriageEngine;

public class TriageEvaluationServiceTest
{
    private readonly Mock<ISmassAssessmentGateway> _smassGateway = new();
    private readonly ITriageMethodEngineResolver _engineResolver =
        new TriageMethodEngineResolver(new[] { new AtsTriageEngine() });
    private static readonly DateTime AssessedAt = new(2026, 12, 10, 10, 0, 0);

    private TriageEvaluationService CreateSut(bool enableSmassIntegration)
    {
        var options = Options.Create(new IgdVisitOptions
        {
            EnableSmassIntegration = enableSmassIntegration,
            SmassTriagePaperId = "PP-ICS-TRGE"
        });
        return new TriageEvaluationService(_smassGateway.Object, _engineResolver, options);
    }

    [Fact]
    public async Task Evaluate_WhenSmassIntegrationEnabledAndSucceeds_ReturnsSmassResultWithIsFallbackFalse()
    {
        var assessment = new AtsAssessmentType(0, 2, 0, 4, 6, 5);
        var vitalSign = new IgdVisitVitalSignType(Sistole: 120, Diastole: 80, HeartRate: 88);

        _smassGateway
            .Setup(x => x.EvaluateIgdTriage(It.IsAny<SmassEvaluateIgdTriageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SmassEvaluateIgdTriageResult(
                Success: true,
                TriageScore: 3,
                AtsLevel: "ATS2",
                TriageColor: "YELLOW",
                AirwaysComponentScore: 1,
                BreathingComponentScore: 3,
                CirculationComponentScore: 1,
                GcsComponentScore: 1,
                ErrorMessage: null));

        var sut = CreateSut(enableSmassIntegration: true);

        var result = await sut.Evaluate(assessment, vitalSign, AssessedAt);

        result.IsFallback.Should().BeFalse();
        result.FallbackReason.Should().BeNull();
        result.Method.Should().Be(TriageMethodEnum.Ats);
        result.Level.Should().Be(TriageLevelEnum.Ats2);
        result.Color.Should().Be(TriageColorEnum.Yellow);
        result.Score.Should().Be(3);
        result.AirwaysComponentScore.Should().Be(1);
        result.BreathingComponentScore.Should().Be(3);
        result.CirculationComponentScore.Should().Be(1);
        result.GcsComponentScore.Should().Be(1);
        result.LastTriageAt.Should().Be(AssessedAt);
        result.NextReTriageAt.Should().Be(AssessedAt.AddMinutes(15));

        _smassGateway.Verify(x => x.EvaluateIgdTriage(
            It.Is<SmassEvaluateIgdTriageRequest>(r =>
                r.AirwaysScore == 0 &&
                r.BreathingScore == 2 &&
                r.Sistole == 120 &&
                r.Diastole == 80 &&
                r.HeartRate == 88),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Evaluate_WhenSmassGatewayFails_FallsBackToAtsTriageEngine()
    {
        var assessment = new AtsAssessmentType(0, 0, 0, 4, 5, 5); // GCS 14 -> ATS3 Yellow
        _smassGateway
            .Setup(x => x.EvaluateIgdTriage(It.IsAny<SmassEvaluateIgdTriageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SmassEvaluateIgdTriageResult(
                Success: false,
                TriageScore: 0,
                AtsLevel: null,
                TriageColor: null,
                AirwaysComponentScore: 0,
                BreathingComponentScore: 0,
                CirculationComponentScore: 0,
                GcsComponentScore: 0,
                ErrorMessage: "SMASS timeout"));

        var sut = CreateSut(enableSmassIntegration: true);

        var result = await sut.Evaluate(assessment, null, AssessedAt);

        result.IsFallback.Should().BeTrue();
        result.FallbackReason.Should().Be("SMASS timeout");
        result.Level.Should().Be(TriageLevelEnum.Ats3);
        result.Color.Should().Be(TriageColorEnum.Yellow);
        result.Score.Should().Be(2);
        result.GcsComponentScore.Should().Be(2);
        result.NextReTriageAt.Should().Be(AssessedAt.AddMinutes(30));
    }

    [Fact]
    public async Task Evaluate_WhenSmassReturnsUnknownLevelOrColor_FallsBackToAtsTriageEngine()
    {
        var assessment = new AtsAssessmentType(1, 0, 0, 4, 6, 5); // Airways 1 -> ATS1 Red
        _smassGateway
            .Setup(x => x.EvaluateIgdTriage(It.IsAny<SmassEvaluateIgdTriageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SmassEvaluateIgdTriageResult(
                Success: true,
                TriageScore: 4,
                AtsLevel: "INVALID",
                TriageColor: "RED",
                AirwaysComponentScore: 4,
                BreathingComponentScore: 1,
                CirculationComponentScore: 1,
                GcsComponentScore: 1,
                ErrorMessage: null));

        var sut = CreateSut(enableSmassIntegration: true);

        var result = await sut.Evaluate(assessment, null, AssessedAt);

        result.IsFallback.Should().BeTrue();
        result.FallbackReason.Should().Contain("tidak valid");
        result.Level.Should().Be(TriageLevelEnum.Ats1);
        result.Color.Should().Be(TriageColorEnum.Red);
        result.Score.Should().Be(4);
        result.NextReTriageAt.Should().BeNull();
    }

    [Fact]
    public async Task Evaluate_WhenSmassIntegrationDisabled_UsesLocalFallbackWithoutCallingGateway()
    {
        var assessment = new AtsAssessmentType(0, 0, 0, 4, 6, 5); // ATS4 Green
        var sut = CreateSut(enableSmassIntegration: false);

        var result = await sut.Evaluate(assessment, null, AssessedAt);

        result.IsFallback.Should().BeTrue();
        result.FallbackReason.Should().Contain("tidak aktif");
        result.Level.Should().Be(TriageLevelEnum.Ats4);
        result.Color.Should().Be(TriageColorEnum.Green);
        result.Score.Should().Be(1);
        result.NextReTriageAt.Should().Be(AssessedAt.AddMinutes(60));
        _smassGateway.Verify(
            x => x.EvaluateIgdTriage(It.IsAny<SmassEvaluateIgdTriageRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
