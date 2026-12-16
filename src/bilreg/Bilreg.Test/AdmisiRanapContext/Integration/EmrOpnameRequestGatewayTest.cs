using System.Text.Json;
using Bilreg.Infrastructure.AdmisiRanapContext.Integration;
using Bilreg.Infrastructure.Shared.Helpers;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using Xunit;

namespace Bilreg.Test.AdmisiRanapContext.Integration;

public class EmrOpnameRequestGatewayTest : IDisposable
{
    private const string EndpointPath = "/api/Chart/OpnameRequest/Realize";

    private readonly WireMockServer _server;
    private readonly Mock<ILogger<EmrOpnameRequestGateway>> _loggerMock;
    private readonly EmrOpnameRequestGateway _sut;

    public EmrOpnameRequestGatewayTest()
    {
        _server = WireMockServer.Start();
        _loggerMock = new Mock<ILogger<EmrOpnameRequestGateway>>();

        var options = Options.Create(new EmrOptions
        {
            BaseApiUrl = _server.Urls[0]
        });

        _sut = new EmrOpnameRequestGateway(options, _loggerMock.Object);
    }

    public void Dispose()
    {
        _server.Stop();
        _server.Dispose();
    }

    [Fact]
    public async Task RealizeAsync_WhenValidConfigAndSuccessResponse_SendsPatchWithExpectedPayload()
    {
        _server
            .Given(Request.Create()
                .WithPath(EndpointPath)
                .UsingPatch())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{"status":"Success","code":"200"}"""));

        await _sut.RealizeAsync("OPN-001", "REG-001");

        var logEntries = _server.FindLogEntries(
            Request.Create().WithPath(EndpointPath).UsingAnyMethod()).ToList();

        logEntries.Should().HaveCount(1);
        logEntries[0].RequestMessage.Method.Should().BeEquivalentTo("PATCH");
        logEntries[0].RequestMessage.Path.Should().Be(EndpointPath);

        var rawBody = logEntries[0].RequestMessage.Body;
        rawBody.Should().NotBeNullOrEmpty();

        using var doc = JsonDocument.Parse(rawBody!);
        doc.RootElement.GetProperty("reffId").GetString().Should().Be("OPN-001");
        doc.RootElement.GetProperty("fulfilledRegId").GetString().Should().Be("REG-001");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RealizeAsync_WhenBaseApiUrlIsEmptyOrWhitespace_LogsWarningAndSkipsHttpCall(string baseApiUrl)
    {
        var options = Options.Create(new EmrOptions { BaseApiUrl = baseApiUrl });
        var sut = new EmrOpnameRequestGateway(options, _loggerMock.Object);

        await sut.RealizeAsync("OPN-001", "REG-001");

        var logEntries = _server.FindLogEntries(
            Request.Create().WithPath(EndpointPath).UsingAnyMethod()).ToList();
        logEntries.Should().BeEmpty();

        _loggerMock.Verify(
            x => x.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task RealizeAsync_WhenEmrReturns400DataNotFound_LogsWarningWithoutThrowing()
    {
        _server
            .Given(Request.Create()
                .WithPath(EndpointPath)
                .UsingPatch())
            .RespondWith(Response.Create()
                .WithStatusCode(400)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{"status":"Error","code":"400","message":"Data Not Found"}"""));

        var act = async () => await _sut.RealizeAsync("OPN-404", "REG-002");

        await act.Should().NotThrowAsync();

        var logEntries = _server.FindLogEntries(
            Request.Create().WithPath(EndpointPath).UsingAnyMethod()).ToList();
        logEntries.Should().HaveCount(1);

        _loggerMock.Verify(
            x => x.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task RealizeAsync_WhenClientThrowsException_LogsErrorWithoutThrowing()
    {
        var options = Options.Create(new EmrOptions { BaseApiUrl = "not-a-valid-uri" });
        var sut = new EmrOpnameRequestGateway(options, _loggerMock.Object);

        var act = async () => await sut.RealizeAsync("OPN-001", "REG-001");

        await act.Should().NotThrowAsync();

        _loggerMock.Verify(
            x => x.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }
}
