using System.Net;
using Bilreg.Api.Configurations;
using Bilreg.Api.Controllers.BrmContext.RencanaKontrolFeature;
using Bilreg.Application.BrmContext.BrmMasterFeature;
using Bilreg.Application.BrmContext.RencanaKontrolFeature;
using Bilreg.Infrastructure.BrmContext.RencanaKontrolFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Nuna.Lib.ActionResultHelper;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using Xunit;

namespace Bilreg.Test.BrmContext.RencanaKontrolFeature;

public class RencanaKontrolEmrGatewayTest : IDisposable
{
    private readonly WireMockServer _server;
    private readonly RencanaKontrolEmrGateway _sut;

    public RencanaKontrolEmrGatewayTest()
    {
        _server = WireMockServer.Start();

        var emrOptions = Options.Create(new EmrOptions
        {
            BaseApiUrl = _server.Urls[0]
        });

        _sut = new RencanaKontrolEmrGateway(emrOptions, new RestClientFactory());
    }

    public void Dispose()
    {
        _server.Stop();
        _server.Dispose();
    }

    [Fact]
    public void AddInfrastructure_RegistersIRencanaKontrolEmrGatewayWithEmrOptions()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Emr:BaseApiUrl"] = "http://localhost:5055"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddInfrastructure(config);

        var descriptor = services.FirstOrDefault(s => s.ServiceType == typeof(IRencanaKontrolEmrGateway));
        descriptor.Should().NotBeNull();
        descriptor!.ImplementationType.Should().Be(typeof(RencanaKontrolEmrGateway));
        descriptor.Lifetime.Should().Be(ServiceLifetime.Scoped);
    }

    [Fact]
    public async Task ListByPasienId_WhenSuccessful_GetsUpstreamAndUnwrapsJSendOk()
    {
        var body = """
        {
            "status": "success",
            "code": "200",
            "data": [
                {
                    "rencanaKontrolId": "RK001",
                    "regId": "RG001",
                    "pasienId": "PS001",
                    "tglKontrol": "2026-12-10",
                    "layananId": "LY01",
                    "layananName": "Poli Penyakit Dalam",
                    "dokterId": "DR01",
                    "dokterName": "dr. Budi",
                    "eocTypeId": "EOC01",
                    "eocTypeName": "Kontrol Rutin",
                    "keterangan": "Kontrol lab"
                }
            ]
        }
        """;

        _server
            .Given(Request.Create()
                .WithPath("/api/RencanaKontrols/PS001/List")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(body));

        var result = await _sut.ListByPasienId("PS001");

        result.Success.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        var items = result.Data!.ToList();
        items.Should().HaveCount(1);
        items[0].RencanaKontrolId.Should().Be("RK001");
        items[0].PasienId.Should().Be("PS001");
        items[0].EocTypeId.Should().Be("EOC01");
    }

    [Fact]
    public async Task ListByPasienId_WhenUpstreamUsesEmr25FieldNames_MapsToBrmRencanaKontrolItemDto()
    {
        var body = """
        {
            "status": "success",
            "code": "200",
            "data": [
                {
                    "rencanaKontrolId": "01KMQ1M9PRY7EY728TV6C1ZWDY",
                    "regId": "RG01743668",
                    "pasienId": "337502200208594",
                    "pasienName": "NAUFALYN ALESHA RABBANI, AN",
                    "tglTerbit": "2026-03-27T15:16:26.567",
                    "dokterPerujukId": "DR00144",
                    "dokterPerujukName": "dr. ASMAUL KHOLIFIA, M. Sc, Sp. A",
                    "reffId": "CH-2603-00DA39",
                    "tglRencanaKontrol": "2026-04-13T00:00:00",
                    "layananTujuanId": "2RJ05",
                    "layananTujuanName": "POLI ANAK",
                    "dokterTujuanName": "dr. ASMAUL KHOLIFIA, M. Sc, Sp. A",
                    "dokterTujuanId": "DR00144",
                    "alasanKontrol": "Kontrol tumbuh kembang",
                    "eocTypeId": "-",
                    "eocTypeName": "-"
                }
            ]
        }
        """;

        _server
            .Given(Request.Create()
                .WithPath("/api/RencanaKontrols/337502200208594/List")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(body));

        var result = await _sut.ListByPasienId("337502200208594");

        result.Success.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        var items = result.Data!.ToList();
        items.Should().HaveCount(1);
        items[0].RencanaKontrolId.Should().Be("01KMQ1M9PRY7EY728TV6C1ZWDY");
        items[0].RegId.Should().Be("RG01743668");
        items[0].PasienId.Should().Be("337502200208594");
        items[0].TglKontrol.Should().Be("2026-04-13T00:00:00");
        items[0].LayananId.Should().Be("2RJ05");
        items[0].LayananName.Should().Be("POLI ANAK");
        items[0].DokterId.Should().Be("DR00144");
        items[0].DokterName.Should().Be("dr. ASMAUL KHOLIFIA, M. Sc, Sp. A");
        items[0].Keterangan.Should().Be("Kontrol tumbuh kembang");
        items[0].EocTypeId.Should().Be("-");
        items[0].EocTypeName.Should().Be("-");
    }

    [Fact]
    public async Task ListByPasienId_WhenPasienIdIsEmpty_ReturnsBadRequestWithoutCallingUpstream()
    {
        var result = await _sut.ListByPasienId("   ");

        result.Success.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        _server.LogEntries.Should().BeEmpty();
    }

    [Fact]
    public async Task PatchEocType_WhenUpstreamReturnsEmpty200Ok_ReturnsSuccessDone()
    {
        _server
            .Given(Request.Create()
                .WithPath("/api/RencanaKontrols/EocType")
                .UsingPatch()
                .WithBody(b => b != null
                    && b.Contains("\"rencanaKontrolId\":\"RK001\"", StringComparison.Ordinal)
                    && b.Contains("\"eocTypeId\":\"EOC02\"", StringComparison.Ordinal)
                    && b.Contains("\"userId\":\"USR01\"", StringComparison.Ordinal)))
            .RespondWith(Response.Create()
                .WithStatusCode(200));

        var result = await _sut.PatchEocType(new PatchRencanaKontrolEocRequest("RK001", "EOC02", "USR01"));

        result.Success.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        result.Data.Should().Be("Done");
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, 400, "Data rencana kontrol tidak valid.")]
    [InlineData(HttpStatusCode.NotFound, 404, "Rencana kontrol tidak ditemukan.")]
    [InlineData(HttpStatusCode.InternalServerError, 502, "Layanan EMR25 API tidak dapat dihubungi atau mengalami timeout.")]
    public async Task Gateway_MapsUpstreamErrorStatusCodes(
        HttpStatusCode upstreamCode,
        int expectedCode,
        string upstreamMessage)
    {
        _server
            .Given(Request.Create()
                .WithPath("/api/RencanaKontrols/PS999/List")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(upstreamCode)
                .WithHeader("Content-Type", "application/json")
                .WithBody($$"""{"status":"fail","code":"{{(int)upstreamCode}}","data":"{{upstreamMessage}}"}"""));

        var result = await _sut.ListByPasienId("PS999");

        result.Success.Should().BeFalse();
        result.StatusCode.Should().Be(expectedCode);
        result.ErrorMessage.Should().Be(upstreamMessage);
    }

    [Fact]
    public async Task Controller_AllEndpoints_ForwardToMediatorAndWrapJSendOk()
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(It.IsAny<ListRencanaKontrolQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BrmGatewayResult<IEnumerable<BrmRencanaKontrolItemDto>>.Ok([
                new BrmRencanaKontrolItemDto { RencanaKontrolId = "RK001", PasienId = "PS001" }
            ]));
        mediator.Setup(m => m.Send(It.IsAny<PatchRencanaKontrolEocCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BrmGatewayResult<string>.Ok("Done"));

        var controller = new RencanaKontrolController(mediator.Object);

        var listRes = await controller.ListRencanaKontrol("PS001");
        listRes.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeOfType<JSendOk>();

        var patchRes = await controller.PatchEocType(new PatchRencanaKontrolEocCommand("RK001", "EOC02", "USR01"));
        patchRes.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeOfType<JSendOk>();
    }

    [Fact]
    public async Task Controller_WhenGatewayFails_ReturnsUpstreamStatusCodeInJSend()
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(It.IsAny<ListRencanaKontrolQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BrmGatewayResult<IEnumerable<BrmRencanaKontrolItemDto>>.Fail(404, "Not found"));

        var controller = new RencanaKontrolController(mediator.Object);

        var result = await controller.ListRencanaKontrol("PS999");

        var objectResult = result.Should().BeOfType<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(404);
        var jsend = objectResult.Value.Should().BeOfType<JSend>().Subject;
        jsend.status.Should().Be("fail");
        jsend.code.Should().Be("404");
    }
}
