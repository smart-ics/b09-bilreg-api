using System.Text.Json;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Infrastructure.AdmisiContext.RegFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Bilreg.Test.AdmisiContext.RegFeature;

public sealed class AntrolJetliServiceTest : IDisposable
{
    private readonly WireMockServer _mockServer;

    public AntrolJetliServiceTest()
    {
        _mockServer = WireMockServer.Start();
    }

    public void Dispose()
    {
        _mockServer.Stop();
        _mockServer.Dispose();
    }

    private AntrolJetliService CreateSut(string? baseUrl = null, int timeoutSeconds = 10)
    {
        var options = Options.Create(new JetliOptions
        {
            BaseApiUrl = baseUrl ?? _mockServer.Url ?? string.Empty,
            TimeoutSeconds = timeoutSeconds
        });
        return new AntrolJetliService(
            options,
            new RestClientFactory(),
            NullLogger<AntrolJetliService>.Instance);
    }

    [Fact]
    public void JetliOptions_ShouldHaveDefaultTimeoutSecondsOf10()
    {
        var options = new JetliOptions();
        options.TimeoutSeconds.Should().Be(10);
    }

    [Fact]
    public async Task GivenEmptyBaseApiUrl_WhenCallingAnyEndpoint_ThenReturnsFallbackWithoutHttpCall()
    {
        var sut = CreateSut(baseUrl: "   ");
        _mockServer.ResetLogEntries();

        var status = await sut.GetStatusAsync("RG001");
        var added = await sut.AddAsync(CreateSampleAddRequest());
        var taskSent = await sut.SendTaskAsync(new AntrolTaskRequest("RG001", 3));
        var batal = await sut.BatalPasienAsync(new AntrolBatalPasienRequest("RG001", "Batal"));

        status.Should().BeNull();
        added.Should().BeFalse();
        taskSent.Should().BeFalse();
        batal.Should().BeFalse();
        _mockServer.LogEntries.Should().BeEmpty();
    }

    [Fact]
    public async Task GetStatusAsync_When200Success_ThenParsesJSendCamelCaseResponse()
    {
        var sut = CreateSut();
        _mockServer.ResetLogEntries();

        _mockServer
            .Given(Request.Create()
                .WithPath("/api/Antrol/Status/RG-TEST-001")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBodyAsJson(new
                {
                    status = "success",
                    code = "200",
                    data = new
                    {
                        generateId = "RG-TEST-001",
                        isSent = true,
                        isRecorded = true,
                        antrianId = "AN26C00001",
                        lastError = "",
                        updatedAt = "2026-12-09T08:00:05"
                    }
                }));

        var result = await sut.GetStatusAsync("RG-TEST-001");

        result.Should().NotBeNull();
        result!.GenerateId.Should().Be("RG-TEST-001");
        result.IsSent.Should().BeTrue();
        result.IsRecorded.Should().BeTrue();
        result.AntrianId.Should().Be("AN26C00001");
        result.UpdatedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task GetStatusAsync_When400OrInvalidJson_ThenReturnsNullWithoutThrowing()
    {
        var sut = CreateSut();
        _mockServer
            .Given(Request.Create()
                .WithPath("/api/Antrol/Status/RG-ERR-1")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(400)
                .WithHeader("Content-Type", "application/json")
                .WithBodyAsJson(new
                {
                    status = "Bad Request",
                    code = "400",
                    data = "Parameter tidak valid"
                }));

        _mockServer
            .Given(Request.Create()
                .WithPath("/api/Antrol/Status/RG-BAD-JSON")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithBody("{invalid-json"));

        var errResult = await sut.GetStatusAsync("RG-ERR-1");
        var badJsonResult = await sut.GetStatusAsync("RG-BAD-JSON");

        errResult.Should().BeNull();
        badJsonResult.Should().BeNull();
    }

    [Fact]
    public async Task AddAsync_When200Success_ThenSendsCamelCasePayloadAndReturnsTrue()
    {
        var sut = CreateSut();
        _mockServer.ResetLogEntries();

        _mockServer
            .Given(Request.Create()
                .WithPath("/api/Antrol/Add")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBodyAsJson(new
                {
                    status = "success",
                    code = "200",
                    data = new { antrianId = "AN26C00001", generateId = "RG-TEST-001" }
                }));

        var result = await sut.AddAsync(CreateSampleAddRequest());

        result.Should().BeTrue();
        _mockServer.LogEntries.Should().HaveCount(1);
        var body = _mockServer.LogEntries.First().RequestMessage.Body;
        using var doc = JsonDocument.Parse(body!);
        doc.RootElement.GetProperty("dokterId").GetString().Should().Be("11056");
        doc.RootElement.GetProperty("tglPeriksa").GetString().Should().Be("2026-12-09");
        doc.RootElement.GetProperty("jamMulai").GetString().Should().Be("08:00");
        doc.RootElement.GetProperty("noAntrian").GetString().Should().Be("A-001");
        doc.RootElement.GetProperty("generateId").GetString().Should().Be("RG-TEST-001");
        doc.RootElement.GetProperty("pasienId").GetString().Should().Be("337502200000001");
        doc.RootElement.GetProperty("jenisPasien").GetInt32().Should().Be(1);
        doc.RootElement.GetProperty("jenisKunjungan").GetInt32().Should().Be(1);
        doc.RootElement.GetProperty("isPasienBaru").GetBoolean().Should().BeFalse();
        doc.RootElement.GetProperty("noRujukanBpjs").GetString().Should().Be("0123R0011226P000001");
        doc.RootElement.GetProperty("noKartuBpjs").GetString().Should().Be("0001234567890");
    }

    [Fact]
    public async Task AddAsync_When400DataNotFound_ThenReturnsFalseWithoutThrowing()
    {
        var sut = CreateSut();
        _mockServer
            .Given(Request.Create()
                .WithPath("/api/Antrol/Add")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(400)
                .WithHeader("Content-Type", "application/json")
                .WithBodyAsJson(new
                {
                    status = "Data Not Found",
                    code = "400",
                    data = "Pasien tidak ditemukan"
                }));

        var result = await sut.AddAsync(CreateSampleAddRequest());

        result.Should().BeFalse();
    }

    [Fact]
    public async Task SendTaskAsync_When200Success_ThenSendsCamelCasePayloadAndReturnsTrue()
    {
        var sut = CreateSut();
        _mockServer.ResetLogEntries();

        _mockServer
            .Given(Request.Create()
                .WithPath("/api/Antrol/Task")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBodyAsJson(new
                {
                    status = "success",
                    code = "200",
                    data = new { generateId = "RG-TEST-001", taskId = 3 }
                }));

        var waktu = new DateTime(2026, 12, 9, 9, 15, 0, DateTimeKind.Unspecified);
        var result = await sut.SendTaskAsync(new AntrolTaskRequest("RG-TEST-001", 3, waktu));

        result.Should().BeTrue();
        _mockServer.LogEntries.Should().HaveCount(1);
        var body = _mockServer.LogEntries.First().RequestMessage.Body;
        using var doc = JsonDocument.Parse(body!);
        doc.RootElement.GetProperty("generateId").GetString().Should().Be("RG-TEST-001");
        doc.RootElement.GetProperty("taskId").GetInt32().Should().Be(3);
        doc.RootElement.TryGetProperty("waktu", out _).Should().BeTrue();
    }

    [Fact]
    public async Task BatalPasienAsync_When200Success_And500Error_ThenHandlesGracefully()
    {
        var sut = CreateSut();
        _mockServer.ResetLogEntries();

        _mockServer
            .Given(Request.Create()
                .WithPath("/api/Antrol/BatalPasien")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBodyAsJson(new
                {
                    status = "success",
                    code = "200",
                    data = new { generateId = "RG-TEST-001", keterangan = "Pasien batal" }
                }));

        var okResult = await sut.BatalPasienAsync(new AntrolBatalPasienRequest("RG-TEST-001", "Pasien batal"));
        okResult.Should().BeTrue();

        _mockServer.ResetMappings();
        _mockServer
            .Given(Request.Create()
                .WithPath("/api/Antrol/BatalPasien")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(500)
                .WithHeader("Content-Type", "application/json")
                .WithBodyAsJson(new
                {
                    status = "Internal Server Error",
                    code = "500",
                    data = "Database error"
                }));

        var failResult = await sut.BatalPasienAsync(new AntrolBatalPasienRequest("RG-TEST-001", "Pasien batal"));
        failResult.Should().BeFalse();
    }

    [Fact]
    public async Task GetStatusAsync_WhenServerExceedsTimeout_ThenReturnsNullWithoutThrowing()
    {
        var sut = CreateSut(timeoutSeconds: 1);

        _mockServer
            .Given(Request.Create()
                .WithPath("/api/Antrol/Status/RG-SLOW")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithDelay(TimeSpan.FromSeconds(3))
                .WithBodyAsJson(new
                {
                    status = "success",
                    code = "200",
                    data = new { generateId = "RG-SLOW", isSent = false, isRecorded = false }
                }));

        var result = await sut.GetStatusAsync("RG-SLOW");

        result.Should().BeNull();
    }

    private static AntrolAddRequest CreateSampleAddRequest() => new(
        DokterId: "11056",
        TglPeriksa: "2026-12-09",
        JamMulai: "08:00",
        NoAntrian: "A-001",
        GenerateId: "RG-TEST-001",
        PasienId: "337502200000001",
        JenisPasien: 1,
        JenisKunjungan: 1,
        IsPasienBaru: false,
        NoRujukanBpjs: "0123R0011226P000001",
        NoKartuBpjs: "0001234567890");
}
