using System.Net;
using Bilreg.Api.Configurations;
using Bilreg.Api.Controllers.BrmContext.MorbiditasFeature;
using Bilreg.Application.BrmContext.BrmMasterFeature;
using Bilreg.Application.BrmContext.MorbiditasFeature;
using Bilreg.Infrastructure.BrmContext.MorbiditasFeature;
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

namespace Bilreg.Test.BrmContext.MorbiditasFeature;

public class MorbiditasEmrGatewayTest : IDisposable
{
    private readonly WireMockServer _server;
    private readonly MorbiditasEmrGateway _sut;

    public MorbiditasEmrGatewayTest()
    {
        _server = WireMockServer.Start();

        var emrOptions = Options.Create(new EmrOptions
        {
            BaseApiUrl = _server.Urls[0]
        });

        _sut = new MorbiditasEmrGateway(emrOptions, new RestClientFactory());
    }

    public void Dispose()
    {
        _server.Stop();
        _server.Dispose();
    }

    [Fact]
    public void AddInfrastructure_RegistersIMorbiditasEmrGatewayWithEmrOptions()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Emr:BaseApiUrl"] = "http://localhost:5055"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddInfrastructure(config);

        var descriptor = services.FirstOrDefault(s => s.ServiceType == typeof(IMorbiditasEmrGateway));
        descriptor.Should().NotBeNull();
        descriptor!.ImplementationType.Should().Be(typeof(MorbiditasEmrGateway));
        descriptor.Lifetime.Should().Be(ServiceLifetime.Scoped);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<EmrOptions>>();
        options.Value.BaseApiUrl.Should().Be("http://localhost:5055");
    }

    [Fact]
    public async Task GetByRegId_DeserializesDemographicsVerificationAndAllDiagVariants()
    {
        var body = """
        {
            "status": "success",
            "code": "200",
            "data": {
                "regId": "RG001",
                "pasienId": "PS001",
                "pasienName": "Siti Aminah",
                "tglLahir": "1990-05-12",
                "gender": "P",
                "address": "Jl. Merdeka No. 10",
                "kota": "Pekalongan",
                "tglMasuk": "2026-11-28",
                "tglKeluar": "2026-11-30",
                "regJenis": "Rawat Inap",
                "tipeJaminanId": "JKN",
                "tipeJaminan": "BPJS Kesehatan",
                "dokterId": "DR01",
                "dokterName": "dr. Ahmad",
                "layananId": "LY01",
                "layananName": "Bangsal Melati",
                "userCreateId": "KODER01",
                "tglJamCreate": "2026-11-30 08:00:00",
                "userModifyId": "KODER02",
                "tglJamModify": "2026-11-30 09:00:00",
                "isVerified": true,
                "userVerifyId": "VERIF01",
                "tglJamVerify": "2026-11-30 10:00:00",
                "unlockReason": "Koreksi kode",
                "discharge": {
                    "keadaanKeluarDkId": "1",
                    "keadaanKeluarDkName": "Sembuh",
                    "caraKeluarDkId": "1",
                    "caraKeluarDkName": "Pulang Biasa",
                    "alasanPulangPaksaId": "-",
                    "alasanPulangPaksaName": "-",
                    "diagSebabMatiId": "-",
                    "diagSebabMatiName": "-",
                    "rujukanId": "-",
                    "rujukanName": "-",
                    "alasanDirujuk": "-"
                },
                "diagList": [
                    { "noUrut": 1, "isUtama": true, "icdCode": "A09", "icdName": "Diarrhoea", "icdTypeId": 1, "icdTypeName": "REGULER" },
                    { "noUrut": 2, "isUtama": false, "icdCode": "S52.5", "icdName": "Fracture", "icdTypeId": 1, "icdTypeName": "REGULER", "detailSite": "Left forearm" },
                    { "noUrut": 3, "isUtama": false, "icdCode": "S06.0", "icdName": "Concussion", "icdTypeId": 2, "icdTypeName": "KECELAKAAN", "detailSite": "Head", "sebabCelakaIcdCode": "V03.1", "sebabCelakaIcdName": "Pedestrian", "sebabCelakaDetailSite": "Highway" },
                    { "noUrut": 4, "isUtama": false, "icdCode": "C50.9", "icdName": "Breast neoplasm", "icdTypeId": 3, "icdTypeName": "NEOPLASMA", "neoplasmaCode": "M8500/3", "neoplasmaName": "Infiltrating duct carcinoma", "neoplasmaGroup": "Malignant" },
                    { "noUrut": 5, "isUtama": false, "icdCode": "A18.0", "icdName": "TB of bones", "icdTypeId": 4, "icdTypeName": "DAGGER", "asterixIcdCode": "M90.0", "asterixIcdName": "Tuberculous arthritis" },
                    { "noUrut": 6, "isUtama": false, "icdCode": "H54.0", "icdName": "Blindness", "icdTypeId": 5, "icdTypeName": "KETUNAAN" },
                    { "noUrut": 7, "isUtama": false, "icdCode": "B20.0", "icdName": "HIV", "icdTypeId": 6, "icdTypeName": "DAGGER-OPTIONAL", "daggerOptionalIcdCode": "J17.2", "daggerOptionalIcdName": "Pneumonia" }
                ]
            }
        }
        """;

        _server
            .Given(Request.Create()
                .WithPath("/api/Morbiditas/RG001")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(body));

        var result = await _sut.GetByRegId("RG001");

        result.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.RegId.Should().Be("RG001");
        result.Data.TglLahir.Should().Be("1990-05-12");
        result.Data.Gender.Should().Be("P");
        result.Data.Address.Should().Be("Jl. Merdeka No. 10");
        result.Data.Kota.Should().Be("Pekalongan");
        result.Data.IsVerified.Should().BeTrue();
        result.Data.UserVerifyId.Should().Be("VERIF01");
        result.Data.TglJamVerify.Should().Be("2026-11-30 10:00:00");
        result.Data.UnlockReason.Should().Be("Koreksi kode");
        result.Data.Discharge!.KeadaanKeluarDkName.Should().Be("Sembuh");

        var diags = result.Data.DiagList.ToList();
        diags.Should().HaveCount(7);
        diags[0].NoUrut.Should().Be(1);
        diags[0].IsUtama.Should().BeTrue();
        diags[1].DetailSite.Should().Be("Left forearm");
        diags[2].SebabCelakaIcdCode.Should().Be("V03.1");
        diags[3].NeoplasmaCode.Should().Be("M8500/3");
        diags[4].AsterixIcdCode.Should().Be("M90.0");
        diags[5].IcdTypeName.Should().Be("KETUNAAN");
        diags[6].DaggerOptionalIcdCode.Should().Be("J17.2");
    }

    [Fact]
    public async Task GetByRegId_WithEmptyRegId_ReturnsBadRequest()
    {
        var result = await _sut.GetByRegId("   ");

        result.Success.Should().BeFalse();
        result.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task ListPasien_SendsQueryParametersAndDeserializesWorklist()
    {
        var body = """
        {
            "status": "success",
            "code": "200",
            "data": [
                {
                    "regId": "RG001",
                    "regDate": "2026-11-30 08:00:00",
                    "regOutDate": "2026-11-30 12:00:00",
                    "pasienId": "PS001",
                    "pasienName": "Budi",
                    "tipeJaminanId": "JKN",
                    "tipeJaminanName": "BPJS",
                    "layananId": "LY01",
                    "layananName": "Poli Umum",
                    "dokterId": "DR01",
                    "dokterName": "dr. Andi",
                    "keterangan": "Morbid-Draft"
                }
            ]
        }
        """;

        _server
            .Given(Request.Create()
                .WithPath("/api/Morbiditas/ListPasien")
                .WithParam("tglYmd", "2026-11-30")
                .WithParam("layananId", "LY01")
                .WithParam("dokterId", "DR01")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(body));

        var result = await _sut.ListPasien("2026-11-30", "LY01", "DR01");

        result.Success.Should().BeTrue();
        result.Data.Should().ContainSingle(x => x.RegId == "RG001" && x.Keterangan == "Morbid-Draft");
    }

    [Fact]
    public async Task ListByPeriode_CallsUpstreamPeriodeRoute()
    {
        var body = """
        {
            "status": "success",
            "code": "200",
            "data": [
                {
                    "regId": "RG002",
                    "regDate": "2026-11-29 07:00:00",
                    "regOutDate": "2026-11-30 10:00:00",
                    "regJenis": "Rawat Inap",
                    "pasienId": "PS002",
                    "pasienName": "Ani",
                    "tglLahir": "1985-01-01",
                    "gender": "P",
                    "address": "Jl. Sudirman",
                    "kota": "Semarang",
                    "tipeJaminanId": "UMUM",
                    "tipeJaminanName": "Umum",
                    "layananId": "LY02",
                    "layananName": "Anggrek",
                    "dokterId": "DR02",
                    "dokterName": "dr. Budi"
                }
            ]
        }
        """;

        _server
            .Given(Request.Create()
                .WithPath("/api/Morbiditas/2026-11-01/2026-11-30")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(body));

        var result = await _sut.ListByPeriode("2026-11-01", "2026-11-30");

        result.Success.Should().BeTrue();
        result.Data.Should().ContainSingle(x => x.RegId == "RG002" && x.Kota == "Semarang");
    }

    [Theory]
    [InlineData("create", "POST", "/api/Morbiditas")]
    [InlineData("discharge", "PATCH", "/api/Morbiditas/discharge")]
    [InlineData("procedure", "PATCH", "/api/Morbiditas/procedure")]
    [InlineData("additionalCare", "PATCH", "/api/Morbiditas/additionalCare")]
    [InlineData("maternal", "PATCH", "/api/Morbiditas/maternal")]
    [InlineData("neonatal", "PATCH", "/api/Morbiditas/neonatal")]
    [InlineData("layanan", "PUT", "/api/Morbiditas/layanan")]
    [InlineData("diagReguler", "PATCH", "/api/Morbiditas/diagReguler")]
    [InlineData("diagRegulerDetailSite", "PATCH", "/api/Morbiditas/diagRegulerDetailSite")]
    [InlineData("diagKecelakaan", "PATCH", "/api/Morbiditas/diagKecelakaan")]
    [InlineData("diagNeoplasma", "PATCH", "/api/Morbiditas/diagNeoplasma")]
    [InlineData("diagDagger", "PATCH", "/api/Morbiditas/diagDagger")]
    [InlineData("diagDaggerOptional", "PATCH", "/api/Morbiditas/diagDaggerOptional")]
    [InlineData("diagKetunaan", "PATCH", "/api/Morbiditas/diagKetunaan")]
    [InlineData("deleteDiag", "DELETE", "/api/Morbiditas/Diag")]
    [InlineData("setUrut", "PUT", "/api/Morbiditas/Diag/SetUrut")]
    [InlineData("verify", "PUT", "/api/Morbiditas/verify")]
    [InlineData("unlock", "PUT", "/api/Morbiditas/unlock")]
    public async Task MutationMethods_ForwardToExpectedUpstreamRouteAndMethod(
        string op,
        string httpMethod,
        string upstreamPath)
    {
        var reqBuilder = Request.Create().WithPath(upstreamPath);
        reqBuilder = httpMethod switch
        {
            "POST" => reqBuilder.UsingPost(),
            "PATCH" => reqBuilder.UsingPatch(),
            "PUT" => reqBuilder.UsingPut(),
            "DELETE" => reqBuilder.UsingDelete(),
            _ => throw new ArgumentOutOfRangeException(nameof(httpMethod))
        };

        _server
            .Given(reqBuilder)
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{ "status": "success", "code": "200", "data": "Done" }"""));

        var result = op switch
        {
            "create" => await _sut.Create(new BrmMorbiditasCreateRequest("RG001", "USR01")),
            "discharge" => await _sut.AddDischarge(new BrmMorbiditasDischargeRequest("RG001", "1", "1", "-", "-", "-", "-", "USR01")),
            "procedure" => await _sut.AddProcedure(new BrmMorbiditasProcedureRequest("RG001", "SMF1", "DR1", "DR2", "2026-11-30 10:00:00", "Note", "INF1", "USR01")),
            "additionalCare" => await _sut.AddAdditionalCare(new BrmMorbiditasAdditionalCareRequest("RG001", 2m, "LY1", "JLD1", "3", false, false, false, 0, "3000-01-01", 0, false, false, false, false, false, "-", false, "USR01")),
            "maternal" => await _sut.AddMaternal(new BrmMorbiditasMaternalRequest("RG001", "1", "1", "1", "-", 38, 1, 4, "Budi", "3000-01-01", "2026-11-30", 1, 1, 0, 0, "USR01")),
            "neonatal" => await _sut.AddNeonatal(new BrmMorbiditasNeonatalRequest("RG001", 38, 1, 3200m, 50m, 34m, "2026-11-30 08:00:00", "1", "1", "1", "-", "-", true, true, true, false, false, "USR01")),
            "layanan" => await _sut.SetLayanan(new BrmMorbiditasSetLayananRequest("RG001", "LY01")),
            "diagReguler" => await _sut.AddDiagReguler(new BrmMorbiditasAddDiagRegulerRequest("RG001", "A09")),
            "diagRegulerDetailSite" => await _sut.AddDiagRegulerDetailSite(new BrmMorbiditasAddDiagRegulerDetailSiteRequest("RG001", "S52.5", 1)),
            "diagKecelakaan" => await _sut.AddDiagKecelakaan(new BrmMorbiditasAddDiagKecelakaanRequest("RG001", "S06.0", 1, "V03.1", 1)),
            "diagNeoplasma" => await _sut.AddDiagNeoplasma(new BrmMorbiditasAddDiagNeoplasmaRequest("RG001", "C50.9", "M8500/3")),
            "diagDagger" => await _sut.AddDiagDagger(new BrmMorbiditasAddDiagDaggerRequest("RG001", "A18.0", "M90.0")),
            "diagDaggerOptional" => await _sut.AddDiagDaggerOptional(new BrmMorbiditasAddDiagDaggerOptionalRequest("RG001", "B20.0", "J17.2")),
            "diagKetunaan" => await _sut.AddDiagKetunaan(new BrmMorbiditasAddDiagKetunaanRequest("RG001", "H54.0")),
            "deleteDiag" => await _sut.DeleteDiag(new BrmMorbiditasDeleteDiagRequest("RG001", "A09")),
            "setUrut" => await _sut.SetDiagUrut(new BrmMorbiditasDiagSetUrutRequest("RG001", "A09", 1)),
            "verify" => await _sut.Verify(new BrmMorbiditasVerifyRequest("RG001", "USR01")),
            "unlock" => await _sut.Unlock(new BrmMorbiditasUnlockRequest("RG001", "USR01", "Revisi kode")),
            _ => throw new ArgumentOutOfRangeException(nameof(op))
        };

        result.Success.Should().BeTrue();
        result.Data.Should().Be("Done");
    }

    [Fact]
    public async Task UpstreamErrors_Map400_404_And502Correctly()
    {
        _server
            .Given(Request.Create().WithPath("/api/Morbiditas/verify").UsingPut())
            .RespondWith(Response.Create()
                .WithStatusCode(400)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{ "status": "fail", "code": "400", "data": "Morbiditas harus memiliki tepat satu diagnosa utama." }"""));

        var badRequestResult = await _sut.Verify(new BrmMorbiditasVerifyRequest("RG001", "USR01"));
        badRequestResult.Success.Should().BeFalse();
        badRequestResult.StatusCode.Should().Be(400);
        badRequestResult.ErrorMessage.Should().Contain("diagnosa utama");

        _server
            .Given(Request.Create().WithPath("/api/Morbiditas/RG999").UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(404)
                .WithBody("Morbiditas RG999 not found"));

        var notFoundResult = await _sut.GetByRegId("RG999");
        notFoundResult.Success.Should().BeFalse();
        notFoundResult.StatusCode.Should().Be(404);

        var unreachableSut = new MorbiditasEmrGateway(
            Options.Create(new EmrOptions { BaseApiUrl = "http://127.0.0.1:1" }),
            new RestClientFactory());

        var badGatewayResult = await unreachableSut.GetByRegId("RG001");
        badGatewayResult.Success.Should().BeFalse();
        badGatewayResult.StatusCode.Should().Be((int)HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task MorbiditasController_ReturnsJSendOkOnSuccessAndErrorOnFailure()
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(It.IsAny<VerifyMorbiditasCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BrmGatewayResult<string>.Ok("Done"));
        mediator.Setup(m => m.Send(It.IsAny<GetMorbiditasByRegIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BrmGatewayResult<BrmMorbiditasGetDto>.Fail(404, "Not found"));

        var controller = new MorbiditasController(mediator.Object);

        var okResponse = await controller.Verify(new VerifyMorbiditasCommand("RG001", "USR01"));
        var okResult = okResponse.Should().BeOfType<OkObjectResult>().Subject;
        okResult.Value.Should().BeOfType<JSendOk>();

        var errResponse = await controller.GetByRegId("RG999");
        var errResult = errResponse.Should().BeOfType<ObjectResult>().Subject;
        errResult.StatusCode.Should().Be(404);
    }
}
