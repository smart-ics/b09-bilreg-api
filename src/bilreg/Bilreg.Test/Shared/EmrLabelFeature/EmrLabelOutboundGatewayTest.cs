using Bilreg.Domain.Shared.EmrLabelFeature;
using Bilreg.Infrastructure.Shared.EmrLabelFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using Xunit;

namespace Bilreg.Test.Shared.EmrLabelFeature;

public class EmrLabelOutboundGatewayTest : IDisposable
{
    private readonly WireMockServer _server;
    private readonly EmrLabelOutboundGateway _sut;
    private const string GenLabelEndpoint = "api/Label/genLabelFromBilreg";
    private const string GenLabelPath = "/api/Label/genLabelFromBilreg";

    public EmrLabelOutboundGatewayTest()
    {
        _server = WireMockServer.Start();

        var emrOptions = Options.Create(new EmrOptions
        {
            BaseApiUrl = _server.Urls[0]
        });

        _sut = new EmrLabelOutboundGateway(emrOptions, new RestClientFactory());
    }

    public void Dispose()
    {
        _server.Stop();
        _server.Dispose();
    }

    [Fact]
    public async Task Send_WhenJSendOkContainsDataLabelId_ReturnsSuccessWithParsedEmrLabelId()
    {
        _server
            .Given(Request.Create()
                .WithPath(GenLabelPath)
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("{\"status\":\"success\",\"code\":200,\"data\":{\"labelId\":\"01JEMRLABEL1234567890\"}}"));

        const string payloadJson = "{\"regId\":\"REG001\",\"reffId\":\"TDK001\",\"labelTypeId\":\"09\"}";

        var result = await _sut.Send(GenLabelEndpoint, payloadJson);

        result.Success.Should().BeTrue();
        result.ErrorMessage.Should().BeNull();
        result.EmrLabelId.Should().Be("01JEMRLABEL1234567890");

        _server.LogEntries.Should().ContainSingle();
        _server.LogEntries.First().RequestMessage.Body.Should().Be(payloadJson);
    }

    [Theory]
    [InlineData("{\"status\":\"success\",\"data\":{}}")]
    [InlineData("{\"status\":\"success\",\"data\":{\"labelId\":\"\"}}")]
    [InlineData("{\"status\":\"success\"}")]
    [InlineData("")]
    [InlineData("OK")]
    public async Task Send_WhenResponseHasNoLabelIdOrInvalidJson_ReturnsSuccessWithNullEmrLabelId(string responseBody)
    {
        _server
            .Given(Request.Create()
                .WithPath(GenLabelPath)
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(responseBody));

        var result = await _sut.Send(GenLabelEndpoint, "{\"reffId\":\"TDK001\"}");

        result.Success.Should().BeTrue();
        result.ErrorMessage.Should().BeNull();
        result.EmrLabelId.Should().BeNull();
    }

    [Fact]
    public async Task Send_WhenBaseApiUrlHasSubPath_PreservesSubPath()
    {
        _server
            .Given(Request.Create()
                .WithPath("/emr25api/api/Label/genLabelFromBilreg")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithBody("{\"status\":\"success\",\"data\":{\"labelId\":\"01JSUBPATH\"}}"));

        var sut = new EmrLabelOutboundGateway(
            Options.Create(new EmrOptions { BaseApiUrl = $"{_server.Urls[0]}/emr25api" }),
            new RestClientFactory());

        var result = await sut.Send(GenLabelEndpoint, "{\"reffId\":\"TDK001\"}");

        result.Success.Should().BeTrue();
        result.EmrLabelId.Should().Be("01JSUBPATH");
        _server.LogEntries.Should().ContainSingle();
    }

    [Fact]
    public async Task Send_WhenTargetEndpointEmpty_UsesDefaultTargetEndpoint()
    {
        _server
            .Given(Request.Create()
                .WithPath($"/{EmrLabelOutboundQueueModel.DefaultTargetEndpoint}")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithBody("{\"status\":\"success\",\"data\":{\"labelId\":\"01JDEFAULT\"}}"));

        var result = await _sut.Send("   ", "{\"reffId\":\"TDK001\"}");

        result.Success.Should().BeTrue();
        result.EmrLabelId.Should().Be("01JDEFAULT");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Send_WhenBaseApiUrlEmptyOrWhitespace_FailsClosedWithoutHttpCall(string? baseApiUrl)
    {
        var mockFactory = new Mock<IRestClientFactory>();
        var sut = new EmrLabelOutboundGateway(
            Options.Create(new EmrOptions { BaseApiUrl = baseApiUrl! }),
            mockFactory.Object);

        var result = await sut.Send(GenLabelEndpoint, "{\"reffId\":\"TDK001\"}");

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("Konfigurasi Emr:BaseApiUrl belum diisi.");
        result.EmrLabelId.Should().BeNull();
        mockFactory.Verify(f => f.Create(It.IsAny<string>()), Times.Never);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Send_WhenPayloadJsonEmptyOrWhitespace_FailsClosedWithoutHttpCall(string? payloadJson)
    {
        var mockFactory = new Mock<IRestClientFactory>();
        var sut = new EmrLabelOutboundGateway(
            Options.Create(new EmrOptions { BaseApiUrl = "http://example.com" }),
            mockFactory.Object);

        var result = await sut.Send(GenLabelEndpoint, payloadJson!);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("Payload EMR label kosong.");
        result.EmrLabelId.Should().BeNull();
        mockFactory.Verify(f => f.Create(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Send_WhenHttpReturnsNonSuccess_ReturnsStructuredFailure()
    {
        _server
            .Given(Request.Create()
                .WithPath(GenLabelPath)
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(500)
                .WithBody("Internal Server Error"));

        var result = await _sut.Send(GenLabelEndpoint, "{\"reffId\":\"TDK001\"}");

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("500");
        result.EmrLabelId.Should().BeNull();
    }

    [Fact]
    public async Task Send_WhenTransportExceptionThrown_CatchesExceptionAndReturnsStructuredFailure()
    {
        var mockFactory = new Mock<IRestClientFactory>();
        mockFactory
            .Setup(f => f.Create(It.IsAny<string>()))
            .Throws(new InvalidOperationException("Socket exhausted"));

        var sut = new EmrLabelOutboundGateway(
            Options.Create(new EmrOptions { BaseApiUrl = "http://example.com" }),
            mockFactory.Object);

        var result = await sut.Send(GenLabelEndpoint, "{\"reffId\":\"TDK001\"}");

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("Socket exhausted");
        result.EmrLabelId.Should().BeNull();
    }

    [Fact]
    public async Task Send_WhenCancellationOccurs_DoesNotThrowAndReturnsFailure()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var result = await _sut.Send(GenLabelEndpoint, "{\"reffId\":\"TDK001\"}", cts.Token);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().NotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData(200)]
    [InlineData(204)]
    [InlineData(404)]
    public async Task Delete_WhenHttpReturns200Or204Or404_ReturnsSuccess(int statusCode)
    {
        _server
            .Given(Request.Create()
                .WithPath("/api/Label/LBL001")
                .UsingDelete())
            .RespondWith(Response.Create()
                .WithStatusCode(statusCode));

        var result = await _sut.Delete("api/Label/LBL001");

        result.Success.Should().BeTrue();
        result.ErrorMessage.Should().BeNull();
        result.EmrLabelId.Should().BeNull();
        _server.LogEntries.Should().ContainSingle();
    }

    [Fact]
    public async Task Delete_WhenHttpReturns500_ReturnsFailure()
    {
        _server
            .Given(Request.Create()
                .WithPath("/api/Label/RG001/TU001")
                .UsingDelete())
            .RespondWith(Response.Create()
                .WithStatusCode(500)
                .WithBody("Server error"));

        var result = await _sut.Delete("api/Label/RG001/TU001");

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("500");
    }

    [Fact]
    public async Task Delete_WhenBaseApiUrlOrTargetEndpointEmpty_FailsClosedWithoutHttpCall()
    {
        var mockFactory = new Mock<IRestClientFactory>();
        var sutNoBaseUrl = new EmrLabelOutboundGateway(
            Options.Create(new EmrOptions { BaseApiUrl = "" }),
            mockFactory.Object);

        var r1 = await sutNoBaseUrl.Delete("api/Label/LBL001");
        r1.Success.Should().BeFalse();
        r1.ErrorMessage.Should().Contain("BaseApiUrl");

        var r2 = await _sut.Delete("   ");
        r2.Success.Should().BeFalse();
        r2.ErrorMessage.Should().Contain("Target endpoint DELETE");

        mockFactory.Verify(f => f.Create(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Delete_WhenTransportExceptionThrown_ReturnsStructuredFailure()
    {
        var mockFactory = new Mock<IRestClientFactory>();
        mockFactory
            .Setup(f => f.Create(It.IsAny<string>()))
            .Throws(new InvalidOperationException("Connection reset"));

        var sut = new EmrLabelOutboundGateway(
            Options.Create(new EmrOptions { BaseApiUrl = "http://example.com" }),
            mockFactory.Object);

        var result = await sut.Delete("api/Label/LBL001");

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("Connection reset");
    }
}
