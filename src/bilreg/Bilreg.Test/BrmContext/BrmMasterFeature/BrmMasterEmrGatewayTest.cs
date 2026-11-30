using System.Net;
using Bilreg.Api.Configurations;
using Bilreg.Api.Controllers.BrmContext.BrmMasterFeature;
using Bilreg.Application.BrmContext.BrmMasterFeature;
using Bilreg.Infrastructure.BrmContext.BrmMasterFeature;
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

namespace Bilreg.Test.BrmContext.BrmMasterFeature;

public class BrmMasterEmrGatewayTest : IDisposable
{
    private readonly WireMockServer _server;
    private readonly BrmMasterEmrGateway _sut;

    public BrmMasterEmrGatewayTest()
    {
        _server = WireMockServer.Start();

        var emrOptions = Options.Create(new EmrOptions
        {
            BaseApiUrl = _server.Urls[0]
        });

        _sut = new BrmMasterEmrGateway(emrOptions, new RestClientFactory());
    }

    public void Dispose()
    {
        _server.Stop();
        _server.Dispose();
    }

    [Fact]
    public void AddInfrastructure_RegistersIBrmMasterEmrGatewayWithEmrOptions()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Emr:BaseApiUrl"] = "http://localhost:5055"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddInfrastructure(config);

        var descriptor = services.FirstOrDefault(s => s.ServiceType == typeof(IBrmMasterEmrGateway));
        descriptor.Should().NotBeNull();
        descriptor!.ImplementationType.Should().Be(typeof(BrmMasterEmrGateway));
        descriptor.Lifetime.Should().Be(ServiceLifetime.Scoped);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<EmrOptions>>();
        options.Value.BaseApiUrl.Should().Be("http://localhost:5055");
    }

    [Fact]
    public async Task SearchIcd10_WhenSuccessful_PostsKeywordAndUnwrapsJSendOk()
    {
        var body = """
        {
            "status": "success",
            "code": "200",
            "data": [
                {
                    "icdXId": "A00.0",
                    "dtdId": "001",
                    "keteranganIcd": "Cholera due to Vibrio cholerae 01",
                    "keteranganDtd": "Cholera",
                    "icdType": 1,
                    "icdTypeName": "Reguler"
                }
            ]
        }
        """;

        _server
            .Given(Request.Create()
                .WithPath("/api/IcdX/search")
                .UsingPost()
                .WithBody(b => b != null && b.Contains("\"keyword\":\"A00\"", StringComparison.Ordinal)))
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(body));

        var result = await _sut.SearchIcd10("A00");

        result.Success.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        var items = result.Data!.ToList();
        items.Should().HaveCount(1);
        items[0].IcdXId.Should().Be("A00.0");
        items[0].KeteranganIcd.Should().Be("Cholera due to Vibrio cholerae 01");
    }

    [Fact]
    public async Task GetIcd10_WhenSuccessful_GetsByIdAndUnwrapsJSendOk()
    {
        var body = """
        {
            "status": "success",
            "code": "200",
            "data": {
                "icdXId": "J18.9",
                "dtdId": "155",
                "keteranganIcd": "Pneumonia, unspecified",
                "keteranganDtd": "Pneumonia",
                "icdTypeId": 1,
                "icdTypeName": "Reguler"
            }
        }
        """;

        _server
            .Given(Request.Create()
                .WithPath("/api/IcdX/J18.9")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(body));

        var result = await _sut.GetIcd10("J18.9");

        result.Success.Should().BeTrue();
        result.Data!.IcdXId.Should().Be("J18.9");
        result.Data.IcdTypeId.Should().Be(1);
    }

    [Fact]
    public async Task SearchIcd9Cm_And_GetIcd9Cm_WhenSuccessful_ReturnsMappedData()
    {
        _server
            .Given(Request.Create()
                .WithPath("/api/Icd9Cm/search")
                .UsingPost()
                .WithBody(b => b != null && b.Contains("\"keyword\":\"99.04\"", StringComparison.Ordinal)))
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{"status":"success","data":[{"icd9CmId":"99.04","icd9CmName":"Transfusion of packed cells","icd9CmNote":"Blood"}]}"""));

        _server
            .Given(Request.Create()
                .WithPath("/api/Icd9Cm/99.04")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{"status":"success","data":{"icd9CmId":"99.04","icd9CmName":"Transfusion of packed cells","icd9CmNote":"Blood"}}"""));

        var searchResult = await _sut.SearchIcd9Cm("99.04");
        var getResult = await _sut.GetIcd9Cm("99.04");

        searchResult.Success.Should().BeTrue();
        searchResult.Data!.Single().Icd9CmId.Should().Be("99.04");
        getResult.Success.Should().BeTrue();
        getResult.Data!.Icd9CmName.Should().Be("Transfusion of packed cells");
    }

    [Fact]
    public async Task ListMasterMorbiditasEndpoints_WhenSuccessful_CallExactUpstreamRoutes()
    {
        StubGet("/api/Morbiditas/KeadaanKeluarDk", """[{"keadaanKeluarDkId":"1","keadaanKeluarDkName":"Sembuh"}]""");
        StubGet("/api/Morbiditas/CaraKeluarDk", """[{"caraKeluarDkId":"1","caraKeluarDkName":"Pulang Biasa"}]""");
        StubGet("/api/Morbiditas/TempatLahirDk", """[{"tempatLahirDkId":"1","tempatLahirDkName":"Rumah Sakit"}]""");
        StubGet("/api/Morbiditas/SebabMati", """[{"sebabMatiId":"SM1","sebabMatiName":"Gagal Napas"}]""");
        StubGet("/api/Morbiditas/AlasanPulangPaksa", """[{"alasanPulangPaksaId":"AP1","alasanPulangPaksaName":"Biaya"}]""");
        StubGet("/api/Morbiditas/CaraLahirDk", """[{"caraLahirDkId":"CL1","caraLahirDkName":"Spontan"}]""");
        StubGet("/api/Morbiditas/PembantuPersalinanDk", """[{"pembantuPersalinanDkId":"PP1","pembantuPersalinanDkName":"Dokter"}]""");
        StubGet("/api/Morbiditas/SebabAbortusDk", """[{"sebabAbortusDkId":"SA1","sebabAbortusDkName":"Spontan"}]""");
        StubGet("/api/Morbiditas/KeadaanLahirDk", """[{"keadaanLahirDkId":"KL1","keadaanLahirDkName":"Lahir Hidup"}]""");
        StubGet("/api/Morbiditas/JenisLahirKembarDk", """[{"jenisLahirKembarDkId":"JK1","jenisLahirKembarDkName":"Tunggal"}]""");
        StubGet("/api/Morbiditas/PeriodeBayiMatiDk", """[{"periodeBayiMatiDkId":"PB1","periodeBayiMatiDkName":"0-7 Hari"}]""");
        StubGet("/api/Infectious/List", """[{"infectiousId":"INF1","infectiousName":"TB","colorCode":"#FF0000"}]""");
        StubGet("/api/Morbiditas/IcdDetailSite/C50", """[{"detailSiteId":"DS1","optionId":"OPT1","detailSiteNo":1,"description":"Nipple"}]""");
        StubGet("/api/Morbiditas/IcdDetailNeoplasma", """[{"neoplasmaId":"NP1","neoplasmaName":"Malignant","neoplasmaGroup":"G1"}]""");

        (await _sut.ListKeadaanKeluarDk()).Data!.Single().KeadaanKeluarDkId.Should().Be("1");
        (await _sut.ListCaraKeluarDk()).Data!.Single().CaraKeluarDkId.Should().Be("1");
        (await _sut.ListTempatLahirDk()).Data!.Single().TempatLahirDkId.Should().Be("1");
        (await _sut.ListSebabMati()).Data!.Single().SebabMatiId.Should().Be("SM1");
        (await _sut.ListAlasanPulangPaksa()).Data!.Single().AlasanPulangPaksaId.Should().Be("AP1");
        (await _sut.ListCaraLahirDk()).Data!.Single().CaraLahirDkId.Should().Be("CL1");
        (await _sut.ListPembantuPersalinanDk()).Data!.Single().PembantuPersalinanDkId.Should().Be("PP1");
        (await _sut.ListSebabAbortusDk()).Data!.Single().SebabAbortusDkId.Should().Be("SA1");
        (await _sut.ListKeadaanLahirDk()).Data!.Single().KeadaanLahirDkId.Should().Be("KL1");
        (await _sut.ListJenisLahirKembarDk()).Data!.Single().JenisLahirKembarDkId.Should().Be("JK1");
        (await _sut.ListPeriodeBayiMatiDk()).Data!.Single().PeriodeBayiMatiDkId.Should().Be("PB1");
        (await _sut.ListInfectious()).Data!.Single().InfectiousId.Should().Be("INF1");
        (await _sut.ListIcdDetailSite("C50")).Data!.Single().DetailSiteId.Should().Be("DS1");
        (await _sut.ListIcdDetailNeoplasma()).Data!.Single().NeoplasmaId.Should().Be("NP1");
    }

    [Fact]
    public async Task Gateway_WhenUpstreamReturns400_MapsTo400WithMessage()
    {
        _server
            .Given(Request.Create().WithPath("/api/IcdX/search").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(400)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{"status":"fail","code":"400","data":"Keyword wajib diisi"}"""));

        var result = await _sut.SearchIcd10("");

        result.Success.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Be("Keyword wajib diisi");
    }

    [Fact]
    public async Task Gateway_WhenUpstreamReturns404_MapsTo404()
    {
        _server
            .Given(Request.Create().WithPath("/api/IcdX/ZZZ99").UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(404)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{"status":"fail","code":"404","data":"IcdX not found"}"""));

        var result = await _sut.GetIcd10("ZZZ99");

        result.Success.Should().BeFalse();
        result.StatusCode.Should().Be(404);
        result.ErrorMessage.Should().Be("IcdX not found");
    }

    [Fact]
    public async Task Gateway_WhenUpstreamReturns500OrUnreachable_MapsTo502()
    {
        _server
            .Given(Request.Create().WithPath("/api/Morbiditas/KeadaanKeluarDk").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(500));

        var result500 = await _sut.ListKeadaanKeluarDk();

        result500.Success.Should().BeFalse();
        result500.StatusCode.Should().Be(502);
        result500.ErrorMessage.Should().Contain("EMR25 API");

        var unreachableSut = new BrmMasterEmrGateway(
            Options.Create(new EmrOptions { BaseApiUrl = "http://127.0.0.1:59999" }),
            new RestClientFactory());

        var resultConn = await unreachableSut.ListCaraKeluarDk();
        resultConn.Success.Should().BeFalse();
        resultConn.StatusCode.Should().Be(502);
    }

    [Fact]
    public async Task Gateway_WhenUpstreamExceeds15SecondsTimeout_MapsTo502()
    {
        _server
            .Given(Request.Create().WithPath("/api/Morbiditas/SebabMati").UsingGet())
            .RespondWith(Response.Create()
                .WithDelay(TimeSpan.FromSeconds(17))
                .WithStatusCode(200)
                .WithBody("""{"status":"success","data":[]}"""));

        var result = await _sut.ListSebabMati();

        result.Success.Should().BeFalse();
        result.StatusCode.Should().Be(502);
        result.ErrorMessage.Should().Contain("timeout");
    }

    [Theory]
    [InlineData(400, "fail")]
    [InlineData(404, "fail")]
    [InlineData(502, "error")]
    public async Task BrmMasterController_WhenGatewayFails_ReturnsMatchingStatusCodeAndJSend(
        int statusCode,
        string expectedJsendStatus)
    {
        var mediatorMock = new Mock<IMediator>();
        mediatorMock
            .Setup(m => m.Send(It.IsAny<BrmListKeadaanKeluarDkQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BrmGatewayResult<IEnumerable<BrmKeadaanKeluarDkDto>>.Fail(statusCode, "Upstream error"));

        var controller = new BrmMasterController(mediatorMock.Object);
        var actionResult = await controller.ListKeadaanKeluarDk();

        var objectResult = actionResult.Should().BeOfType<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(statusCode);
        var jsend = objectResult.Value.Should().BeOfType<JSend>().Subject;
        jsend.status.Should().Be(expectedJsendStatus);
        jsend.code.Should().Be(statusCode.ToString());
    }

    private void StubGet(string path, string dataJson)
    {
        _server
            .Given(Request.Create().WithPath(path).UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody($$"""{"status":"success","code":"200","data":{{dataJson}}}"""));
    }
}
