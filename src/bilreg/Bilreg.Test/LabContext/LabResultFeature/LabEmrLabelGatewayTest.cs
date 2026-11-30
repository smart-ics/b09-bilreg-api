using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Infrastructure.LabContext.LabResultFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using Xunit;

namespace Bilreg.Test.LabContext.LabResultFeature;

public class LabEmrLabelGatewayTest : IDisposable
{
    private readonly WireMockServer _server;
    private readonly LabEmrLabelGateway _sut;
    private const string SyncHasilLabPath = "/api/Label/syncHasilLab";

    public LabEmrLabelGatewayTest()
    {
        _server = WireMockServer.Start();

        var emrOptions = Options.Create(new EmrOptions
        {
            BaseApiUrl = _server.Urls[0]
        });

        _sut = new LabEmrLabelGateway(emrOptions, new RestClientFactory());
    }

    public void Dispose()
    {
        _server.Stop();
        _server.Dispose();
    }

    [Fact]
    public async Task SyncHasilLab_WithTypedPayload_WhenSuccessful_ReturnsSuccessAndPostsExpectedJson()
    {
        _server
            .Given(Request.Create()
                .WithPath(SyncHasilLabPath)
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("{\"status\":\"success\"}"));

        var payload = new LabEmrLabelSyncPayload
        {
            ReffId = "TU2026110001",
            RegId = "REG-001",
            PasienId = "MR-001",
            PasienName = "Tn. Budi",
            OrderId = "LBO000001",
            OrderNo = "LAB-001",
            ResultDocumentId = "LRD000001",
            VersionNo = 1,
            Discipline = "PK",
            TglJamHasil = new DateTime(2026, 11, 30, 10, 0, 0),
            VerifiedUserId = "DR-SPPK",
            PkItems =
            [
                new LabEmrLabelPkItemPayload
                {
                    TestDepartement = "Hematologi",
                    TestId = "LTD-HB",
                    TestName = "Hemoglobin",
                    ResultValue = "14.2",
                    Unit = "g/dL",
                    ReferenceRange = "13-17"
                }
            ]
        };

        var result = await _sut.SyncHasilLab(payload);

        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.ErrorMessage.Should().BeNull();

        _server.LogEntries.Should().ContainSingle();
        var body = _server.LogEntries.First().RequestMessage.Body;
        body.Should().Contain("\"ReffId\":\"TU2026110001\"");
        body.Should().Contain("\"Discipline\":\"PK\"");
        body.Should().Contain("\"ResultDocumentId\":\"LRD000001\"");
        body.Should().Contain("\"TestName\":\"Hemoglobin\"");
    }

    [Fact]
    public async Task SyncHasilLab_WhenBaseApiUrlHasSubPath_PreservesSubPath()
    {
        _server
            .Given(Request.Create()
                .WithPath("/emr25api/api/Label/syncHasilLab")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithBody("{\"status\":\"success\"}"));

        var sut = new LabEmrLabelGateway(
            Options.Create(new EmrOptions { BaseApiUrl = $"{_server.Urls[0]}/emr25api" }),
            new RestClientFactory());

        var result = await sut.SyncHasilLab("{\"ReffId\":\"TU001\",\"Discipline\":\"PK\"}");

        result.Success.Should().BeTrue();
        result.ErrorMessage.Should().BeNull();
        _server.LogEntries.Should().ContainSingle();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task SyncHasilLab_WhenBaseApiUrlEmptyOrWhitespace_FailsClosedWithoutHttpCall(string? baseApiUrl)
    {
        var mockFactory = new Mock<IRestClientFactory>();
        var sut = new LabEmrLabelGateway(
            Options.Create(new EmrOptions { BaseApiUrl = baseApiUrl! }),
            mockFactory.Object);

        var result = await sut.SyncHasilLab(new LabEmrLabelSyncPayload { ReffId = "TU001" });

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("Konfigurasi Emr:BaseApiUrl belum diisi.");
        mockFactory.Verify(f => f.Create(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task SyncHasilLab_WhenPayloadNullOrEmptyJson_ReturnsFailureWithoutHttpCall()
    {
        var mockFactory = new Mock<IRestClientFactory>();
        var sut = new LabEmrLabelGateway(
            Options.Create(new EmrOptions { BaseApiUrl = "http://example.com" }),
            mockFactory.Object);

        var nullPayloadResult = await sut.SyncHasilLab((LabEmrLabelSyncPayload)null!);
        var emptyJsonResult = await sut.SyncHasilLab("   ");

        nullPayloadResult.Success.Should().BeFalse();
        nullPayloadResult.ErrorMessage.Should().Contain("Payload syncHasilLab kosong.");
        emptyJsonResult.Success.Should().BeFalse();
        emptyJsonResult.ErrorMessage.Should().Contain("Payload syncHasilLab kosong.");
        mockFactory.Verify(f => f.Create(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task SyncHasilLab_WhenHttpReturnsNonSuccess_ReturnsStructuredFailure()
    {
        _server
            .Given(Request.Create()
                .WithPath(SyncHasilLabPath)
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(500)
                .WithBody("Internal Server Error"));

        var result = await _sut.SyncHasilLab(new LabEmrLabelSyncPayload { ReffId = "TU001", Discipline = "PA" });

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("500");
    }

    [Fact]
    public async Task SyncHasilLab_WhenTransportExceptionThrown_CatchesExceptionAndReturnsStructuredFailure()
    {
        var mockFactory = new Mock<IRestClientFactory>();
        mockFactory
            .Setup(f => f.Create(It.IsAny<string>()))
            .Throws(new InvalidOperationException("Socket exhausted"));

        var sut = new LabEmrLabelGateway(
            Options.Create(new EmrOptions { BaseApiUrl = "http://example.com" }),
            mockFactory.Object);

        var result = await sut.SyncHasilLab(new LabEmrLabelSyncPayload { ReffId = "TU001", Discipline = "MICRO" });

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("Socket exhausted");
    }

    [Fact]
    public async Task SyncHasilLab_WhenCancellationOrNetworkFailureOccurs_DoesNotThrowAndReturnsFailure()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var result = await _sut.SyncHasilLab(
            new LabEmrLabelSyncPayload { ReffId = "TU001", Discipline = "PK" },
            cts.Token);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().NotBeNullOrWhiteSpace();
    }
}
