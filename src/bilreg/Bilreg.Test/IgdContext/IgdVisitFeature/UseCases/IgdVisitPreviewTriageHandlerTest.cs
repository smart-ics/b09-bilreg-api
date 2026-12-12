using Bilreg.Application.IgdContext;
using Bilreg.Application.IgdContext.IgdVisitFeature.TriageEngine;
using Bilreg.Application.IgdContext.IgdVisitFeature.UseCases;
using Bilreg.Application.IgdContext.Integration;
using Bilreg.Test.Shared;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.IgdContext.IgdVisitFeature.UseCases;

public class IgdVisitPreviewTriageHandlerTest
{
    private readonly Mock<ISmassAssessmentGateway> _smassGateway = new();
    private readonly ITriageMethodEngineResolver _engineResolver =
        new TriageMethodEngineResolver(new[] { new AtsTriageEngine() });
    private readonly ITglJamProvider _tglJamProvider = new TestTglJamProvider(new DateTime(2026, 1, 1, 9, 0, 0));

    private IgdVisitPreviewTriageHandler CreateSut(bool enableSmass)
    {
        var evaluationService = new TriageEvaluationService(
            _smassGateway.Object,
            _engineResolver,
            Options.Create(new IgdVisitOptions { EnableSmassIntegration = enableSmass }));

        return new IgdVisitPreviewTriageHandler(evaluationService, _tglJamProvider);
    }

    [Fact]
    public async Task Handle_WhenSmassSucceeds_ReturnsSmassResultWithIsFallbackFalse()
    {
        // Arrange
        _smassGateway
            .Setup(g => g.EvaluateIgdTriage(It.IsAny<SmassEvaluateIgdTriageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SmassEvaluateIgdTriageResult(
                Success: true,
                TriageScore: 3,
                AtsLevel: "ATS2",
                TriageColor: "YELLOW",
                AirwaysComponentScore: 1,
                BreathingComponentScore: 3,
                CirculationComponentScore: 2,
                GcsComponentScore: 1,
                ErrorMessage: null));

        var query = new IgdVisitPreviewTriageQuery(
            AirwaysScore: 0,
            BreathingScore: 2,
            BloodCirculationScore: 1,
            GcsEyeScore: 4,
            GcsMotorScore: 6,
            GcsVoiceScore: 5,
            IsManualOverrideBlack: false,
            Sistole: 120,
            Diastole: 80);

        var sut = CreateSut(enableSmass: true);

        // Act
        var result = await sut.Handle(query, CancellationToken.None);

        // Assert
        result.TriageMethod.Should().Be("ATS");
        result.TriageLevel.Should().Be("ATS2");
        result.TriageColor.Should().Be("YELLOW");
        result.TriageScore.Should().Be(3);
        result.AirwaysComponentScore.Should().Be(1);
        result.BreathingComponentScore.Should().Be(3);
        result.CirculationComponentScore.Should().Be(2);
        result.GcsComponentScore.Should().Be(1);
        result.IsFallback.Should().BeFalse();
        result.FallbackReason.Should().BeNull();
    }

    [Fact]
    public async Task Handle_WhenSmassDown_ReturnsLocalFallbackWithIsFallbackTrue()
    {
        // Arrange
        _smassGateway
            .Setup(g => g.EvaluateIgdTriage(It.IsAny<SmassEvaluateIgdTriageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SmassEvaluateIgdTriageResult(
                Success: false,
                TriageScore: 0,
                AtsLevel: null,
                TriageColor: null,
                AirwaysComponentScore: 0,
                BreathingComponentScore: 0,
                CirculationComponentScore: 0,
                GcsComponentScore: 0,
                ErrorMessage: "SMASS unreachable"));

        var query = new IgdVisitPreviewTriageQuery(
            AirwaysScore: 1,
            BreathingScore: 0,
            BloodCirculationScore: 0,
            GcsEyeScore: 4,
            GcsMotorScore: 6,
            GcsVoiceScore: 5);

        var sut = CreateSut(enableSmass: true);

        // Act
        var result = await sut.Handle(query, CancellationToken.None);

        // Assert
        result.TriageMethod.Should().Be("ATS");
        result.TriageLevel.Should().Be("ATS1");
        result.TriageColor.Should().Be("RED");
        result.TriageScore.Should().Be(4);
        result.AirwaysComponentScore.Should().Be(4);
        result.BreathingComponentScore.Should().Be(1);
        result.CirculationComponentScore.Should().Be(1);
        result.GcsComponentScore.Should().Be(1);
        result.IsFallback.Should().BeTrue();
        result.FallbackReason.Should().Be("SMASS unreachable");
    }

    [Fact]
    public async Task Handle_WhenManualOverrideBlackIsTrue_ReturnsHitamAndBlack()
    {
        // Arrange
        _smassGateway
            .Setup(g => g.EvaluateIgdTriage(It.IsAny<SmassEvaluateIgdTriageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SmassEvaluateIgdTriageResult(
                Success: true,
                TriageScore: 4,
                AtsLevel: "ATS1",
                TriageColor: "RED",
                AirwaysComponentScore: 4,
                BreathingComponentScore: 4,
                CirculationComponentScore: 4,
                GcsComponentScore: 4,
                ErrorMessage: null));

        var query = new IgdVisitPreviewTriageQuery(
            AirwaysScore: 2,
            BreathingScore: 4,
            BloodCirculationScore: 4,
            GcsEyeScore: 1,
            GcsMotorScore: 1,
            GcsVoiceScore: 1,
            IsManualOverrideBlack: true);

        var sut = CreateSut(enableSmass: true);

        // Act
        var result = await sut.Handle(query, CancellationToken.None);

        // Assert
        result.TriageLevel.Should().Be("HITAM");
        result.TriageColor.Should().Be("BLACK");
        result.IsFallback.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_WhenDiastoleGreaterOrEqualSistole_ThrowsArgumentException()
    {
        // Arrange
        var query = new IgdVisitPreviewTriageQuery(
            AirwaysScore: 0,
            BreathingScore: 0,
            BloodCirculationScore: 0,
            GcsEyeScore: 4,
            GcsMotorScore: 6,
            GcsVoiceScore: 5,
            Sistole: 100,
            Diastole: 110);

        var sut = CreateSut(enableSmass: false);

        // Act
        var act = () => sut.Handle(query, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*Diastole*Sistole*");
    }
}
