using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature.UseCases;

public class NotifyEmrOnPreOpOverrideEvHandlerTest
{
    private readonly Mock<IEmrPreOpSignOffTaskService> _emrServiceMock = new();
    private readonly Mock<ILogger<NotifyEmrOnPreOpOverrideEvHandler>> _loggerMock = new();

    private NotifyEmrOnPreOpOverrideEvHandler CreateSut()
        => new(_emrServiceMock.Object, _loggerMock.Object);

    private static PreOpClearanceModel CreateOverriddenClearance(DateTime overriddenAt)
    {
        var clearance = PreOpClearanceModel.Create(
            "SCH-OP-01",
            "ORD-OP-01",
            "REG-01",
            1,
            "VER-01",
            "DOK-PJ-01",
            "USR-NURSE-01",
            overriddenAt.AddMinutes(-10));

        clearance.EmergencyOverride(
            "DOK-OVR-01",
            "CITO perdarahan aktif memerlukan tindakan segera",
            "USR-OK-01",
            overriddenAt,
            UrgencyLevelEnum.Cito,
            isAuthorizedDokterPpa: true);

        return clearance;
    }

    [Fact]
    public async Task Handle_WhenOverriddenClearance_MapsAllFieldsAndCallsService()
    {
        // Arrange
        var occurredAt = new DateTime(2026, 12, 8, 10, 30, 0);
        var clearance = CreateOverriddenClearance(occurredAt);
        var notification = new OkPreOpEmergencyOverriddenEvent(clearance, occurredAt);

        EmrPreOpSignOffTaskCmd? capturedCmd = null;
        _emrServiceMock
            .Setup(s => s.Execute(It.IsAny<EmrPreOpSignOffTaskCmd>()))
            .Callback<EmrPreOpSignOffTaskCmd>(cmd => capturedCmd = cmd);

        var sut = CreateSut();

        // Act
        await sut.Handle(notification, CancellationToken.None);

        // Assert
        _emrServiceMock.Verify(s => s.Execute(It.IsAny<EmrPreOpSignOffTaskCmd>()), Times.Once);
        capturedCmd.Should().NotBeNull();
        capturedCmd!.ClearanceId.Should().Be(clearance.ClearanceId);
        capturedCmd.ScheduleOpId.Should().Be("SCH-OP-01");
        capturedCmd.OrderOpId.Should().Be("ORD-OP-01");
        capturedCmd.RegId.Should().Be("REG-01");
        capturedCmd.DokterOverrideId.Should().Be("DOK-OVR-01");
        capturedCmd.OverrideRecordedByUserId.Should().Be("USR-OK-01");
        capturedCmd.AlasanOverride.Should().Be("CITO perdarahan aktif memerlukan tindakan segera");
        capturedCmd.OverriddenAt.Should().Be(occurredAt);
    }

    [Fact]
    public async Task Handle_WhenServiceThrowsException_AbsorbsExceptionSafely()
    {
        // Arrange
        var occurredAt = new DateTime(2026, 12, 8, 10, 30, 0);
        var clearance = CreateOverriddenClearance(occurredAt);
        var notification = new OkPreOpEmergencyOverriddenEvent(clearance, occurredAt);

        _emrServiceMock
            .Setup(s => s.Execute(It.IsAny<EmrPreOpSignOffTaskCmd>()))
            .Throws(new HttpRequestException("EMR service unavailable"));

        var sut = CreateSut();

        // Act
        var act = async () => await sut.Handle(notification, CancellationToken.None);

        // Assert
        await act.Should().NotThrowAsync();
        _emrServiceMock.Verify(s => s.Execute(It.IsAny<EmrPreOpSignOffTaskCmd>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenClearanceIsNull_SkipsServiceSafely()
    {
        // Arrange
        var notification = new OkPreOpEmergencyOverriddenEvent(null!, new DateTime(2026, 12, 8, 10, 30, 0));
        var sut = CreateSut();

        // Act
        var act = async () => await sut.Handle(notification, CancellationToken.None);

        // Assert
        await act.Should().NotThrowAsync();
        _emrServiceMock.Verify(s => s.Execute(It.IsAny<EmrPreOpSignOffTaskCmd>()), Times.Never);
    }
}
