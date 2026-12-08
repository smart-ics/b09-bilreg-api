using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Infrastructure.BedUsageContext.KamarOperasiFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using Xunit;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature;

public class EmrPreOpSignOffTaskServiceTest : IDisposable
{
    private const string SignOffTaskPath = "/api/PreOpClearance/SignOffTask";

    private readonly WireMockServer _server;
    private readonly Mock<ILogger<EmrPreOpSignOffTaskService>> _loggerMock = new();
    private readonly EmrPreOpSignOffTaskService _sut;

    public EmrPreOpSignOffTaskServiceTest()
    {
        _server = WireMockServer.Start();
        var options = Options.Create(new EmrOptions
        {
            BaseApiUrl = _server.Urls[0]
        });
        _sut = new EmrPreOpSignOffTaskService(options, new RestClientFactory(), _loggerMock.Object);
    }

    public void Dispose()
    {
        _server.Stop();
        _server.Dispose();
    }

    private static EmrPreOpSignOffTaskCmd CreateSampleCmd() => new(
        ClearanceId: "CLR-001",
        ScheduleOpId: "SCH-001",
        OrderOpId: "ORD-001",
        RegId: "REG-001",
        DokterOverrideId: "DOK-OVR-01",
        OverrideRecordedByUserId: "USR-OK-01",
        AlasanOverride: "CITO kondisi pasien kritis",
        OverriddenAt: new DateTime(2026, 12, 8, 10, 30, 0));

    [Fact]
    public void Execute_WhenSuccessful_SendsPostJsonPayloadToSignOffTaskEndpoint()
    {
        // Arrange
        _server
            .Given(Request.Create()
                .WithPath(SignOffTaskPath)
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("{\"status\":\"ok\"}"));

        var cmd = CreateSampleCmd();

        // Act
        var act = () => _sut.Execute(cmd);

        // Assert
        act.Should().NotThrow();
        var logEntries = _server.LogEntries;
        logEntries.Should().HaveCount(1);
        var body = logEntries.First().RequestMessage.Body;
        body.Should().Contain("\"ClearanceId\":\"CLR-001\"");
        body.Should().Contain("\"ScheduleOpId\":\"SCH-001\"");
        body.Should().Contain("\"OrderOpId\":\"ORD-001\"");
        body.Should().Contain("\"RegId\":\"REG-001\"");
        body.Should().Contain("\"DokterOverrideId\":\"DOK-OVR-01\"");
        body.Should().Contain("\"OverrideRecordedByUserId\":\"USR-OK-01\"");
        body.Should().Contain("\"AlasanOverride\":\"CITO kondisi pasien kritis\"");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Execute_WhenBaseApiUrlEmptyOrWhitespace_NoOpWithoutCallingRestClientFactory(string? baseApiUrl)
    {
        // Arrange
        var mockFactory = new Mock<IRestClientFactory>();
        var sut = new EmrPreOpSignOffTaskService(
            Options.Create(new EmrOptions { BaseApiUrl = baseApiUrl! }),
            mockFactory.Object,
            _loggerMock.Object);

        // Act
        var act = () => sut.Execute(CreateSampleCmd());

        // Assert
        act.Should().NotThrow();
        mockFactory.Verify(f => f.Create(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void Execute_WhenHttpReturns500_AbsorbsFailureWithoutThrowing()
    {
        // Arrange
        _server
            .Given(Request.Create()
                .WithPath(SignOffTaskPath)
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(500)
                .WithBody("Internal Server Error"));

        // Act
        var act = () => _sut.Execute(CreateSampleCmd());

        // Assert
        act.Should().NotThrow();
        _server.LogEntries.Should().HaveCount(1);
    }

    [Fact]
    public void Execute_WhenRestClientFactoryThrowsNetworkException_AbsorbsExceptionWithoutThrowing()
    {
        // Arrange
        var mockFactory = new Mock<IRestClientFactory>();
        mockFactory
            .Setup(f => f.Create(It.IsAny<string>()))
            .Throws(new HttpRequestException("Network connection refused"));

        var sut = new EmrPreOpSignOffTaskService(
            Options.Create(new EmrOptions { BaseApiUrl = "http://localhost:9999" }),
            mockFactory.Object,
            _loggerMock.Object);

        // Act
        var act = () => sut.Execute(CreateSampleCmd());

        // Assert
        act.Should().NotThrow();
        mockFactory.Verify(f => f.Create("http://localhost:9999"), Times.Once);
    }
}
