using System.Net;
using System.Text.Json;
using Bilreg.Api.Configurations;
using Bilreg.Api.Controllers.BrmContext.BrmMasterFeature;
using Bilreg.Api.Controllers.BrmContext.Diagnosis9CmFeature;
using Bilreg.Api.Controllers.BrmContext.MorbiditasFeature;
using Bilreg.Application.BrmContext.BrmMasterFeature;
using Bilreg.Application.BrmContext.Diagnosis9CmFeature;
using Bilreg.Application.BrmContext.MorbiditasFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Nuna.Lib.ActionResultHelper;
using RestSharp;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Bilreg.Test.BrmContext.MorbiditasFeature;

public class MorbiditasIntegrationFlowTest : IDisposable
{
    private readonly WireMockServer _server;

    public MorbiditasIntegrationFlowTest()
    {
        _server = WireMockServer.Start();
    }

    public void Dispose()
    {
        _server.Stop();
        _server.Dispose();
    }

    private ServiceProvider BuildServiceProvider(
        string baseApiUrl,
        IRestClientFactory? customRestClientFactory = null)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Emr:BaseApiUrl"] = baseApiUrl
            })
            .Build();

        var services = new ServiceCollection();
        services.AddApplication(config);
        services.AddInfrastructure(config);

        if (customRestClientFactory is not null)
        {
            services.Replace(ServiceDescriptor.Scoped(_ => customRestClientFactory));
        }

        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task FullLifecycle_Create_AddDiag_AddIcd9Cm_Discharge_Verify_LockGuard_Unlock_ReVerify()
    {
        var isVerified = false;
        var unlockReason = string.Empty;
        var diagCodes = new List<string>();
        var primaryDiagCode = string.Empty;

        // Master endpoints
        _server
            .Given(Request.Create().WithPath("/api/IcdX/search").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                {
                    "status": "success",
                    "code": "200",
                    "data": [
                        { "icdXId": "A09", "dtdId": "001", "keteranganIcd": "Diarrhoea and gastroenteritis", "keteranganDtd": "Infectious", "icdTypeId": 1, "icdType": 1, "icdTypeName": "REGULER" }
                    ]
                }
                """));

        _server
            .Given(Request.Create().WithPath("/api/Icd9Cm/search").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                {
                    "status": "success",
                    "code": "200",
                    "data": [
                        { "icd9CmId": "87.44", "icd9CmName": "Routine chest x-ray", "icd9CmNote": "-" }
                    ]
                }
                """));

        _server
            .Given(Request.Create().WithPath("/api/Morbiditas/KeadaanKeluarDk").UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                {
                    "status": "success",
                    "code": "200",
                    "data": [
                        { "keadaanKeluarDkId": "1", "keadaanKeluarDkName": "Sembuh" }
                    ]
                }
                """));

        // Morbiditas Create
        _server
            .Given(Request.Create().WithPath("/api/Morbiditas").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{ "status": "success", "code": "200", "data": "Done" }"""));

        // Morbiditas AddDiagReguler (state-aware guard when verified)
        _server
            .Given(Request.Create().WithPath("/api/Morbiditas/diagReguler").UsingPatch())
            .RespondWith(Response.Create()
                .WithCallback(req =>
                {
                    if (isVerified)
                    {
                        return new WireMock.ResponseMessage
                        {
                            StatusCode = 400,
                            Headers = new Dictionary<string, WireMock.Types.WireMockList<string>>
                            {
                                ["Content-Type"] = new("application/json")
                            },
                            BodyData = new WireMock.Util.BodyData
                            {
                                DetectedBodyType = WireMock.Types.BodyType.String,
                                BodyAsString = """{ "status": "fail", "code": "400", "data": "Morbiditas sudah diverifikasi dan terkunci." }"""
                            }
                        };
                    }

                    using var doc = JsonDocument.Parse(req.Body ?? "{}");
                    var code = doc.RootElement.GetProperty("icdCode").GetString()!;
                    if (!diagCodes.Contains(code))
                        diagCodes.Add(code);
                    if (string.IsNullOrEmpty(primaryDiagCode))
                        primaryDiagCode = code;

                    return new WireMock.ResponseMessage
                    {
                        StatusCode = 200,
                        Headers = new Dictionary<string, WireMock.Types.WireMockList<string>>
                        {
                            ["Content-Type"] = new("application/json")
                        },
                        BodyData = new WireMock.Util.BodyData
                        {
                            DetectedBodyType = WireMock.Types.BodyType.String,
                            BodyAsString = """{ "status": "success", "code": "200", "data": "Done" }"""
                        }
                    };
                }));

        // Morbiditas SetUrut
        _server
            .Given(Request.Create().WithPath("/api/Morbiditas/Diag/SetUrut").UsingPut())
            .RespondWith(Response.Create()
                .WithCallback(req =>
                {
                    if (isVerified)
                    {
                        return new WireMock.ResponseMessage
                        {
                            StatusCode = 400,
                            BodyData = new WireMock.Util.BodyData
                            {
                                DetectedBodyType = WireMock.Types.BodyType.String,
                                BodyAsString = """{ "status": "fail", "code": "400", "data": "Morbiditas sudah diverifikasi dan terkunci." }"""
                            }
                        };
                    }

                    using var doc = JsonDocument.Parse(req.Body ?? "{}");
                    primaryDiagCode = doc.RootElement.GetProperty("icdCode").GetString()!;
                    return new WireMock.ResponseMessage
                    {
                        StatusCode = 200,
                        BodyData = new WireMock.Util.BodyData
                        {
                            DetectedBodyType = WireMock.Types.BodyType.String,
                            BodyAsString = """{ "status": "success", "code": "200", "data": "Done" }"""
                        }
                    };
                }));

        // Diagnosis9Cm Add (state-aware guard when verified)
        _server
            .Given(Request.Create().WithPath("/api/Diagnosis9Cm").UsingPost())
            .RespondWith(Response.Create()
                .WithCallback(_ =>
                {
                    if (isVerified)
                    {
                        return new WireMock.ResponseMessage
                        {
                            StatusCode = 400,
                            Headers = new Dictionary<string, WireMock.Types.WireMockList<string>>
                            {
                                ["Content-Type"] = new("application/json")
                            },
                            BodyData = new WireMock.Util.BodyData
                            {
                                DetectedBodyType = WireMock.Types.BodyType.String,
                                BodyAsString = """{ "status": "fail", "code": "400", "data": "Morbiditas sudah diverifikasi dan terkunci." }"""
                            }
                        };
                    }

                    return new WireMock.ResponseMessage
                    {
                        StatusCode = 200,
                        Headers = new Dictionary<string, WireMock.Types.WireMockList<string>>
                        {
                            ["Content-Type"] = new("application/json")
                        },
                        BodyData = new WireMock.Util.BodyData
                        {
                            DetectedBodyType = WireMock.Types.BodyType.String,
                            BodyAsString = """
                            {
                                "status": "success",
                                "code": "200",
                                "data": {
                                    "regId": "RG-IT-001",
                                    "pasienId": "PS-001",
                                    "pasienName": "Siti Aminah",
                                    "icd9CmId": "87.44",
                                    "icd9CmName": "Routine chest x-ray",
                                    "icd9CmNote": "-",
                                    "userrId": "KODER01",
                                    "tglJam": "2026-11-30 10:00:00"
                                }
                            }
                            """
                        }
                    };
                }));

        // Morbiditas Discharge (state-aware guard when verified)
        _server
            .Given(Request.Create().WithPath("/api/Morbiditas/discharge").UsingPatch())
            .RespondWith(Response.Create()
                .WithCallback(_ =>
                {
                    if (isVerified)
                    {
                        return new WireMock.ResponseMessage
                        {
                            StatusCode = 400,
                            BodyData = new WireMock.Util.BodyData
                            {
                                DetectedBodyType = WireMock.Types.BodyType.String,
                                BodyAsString = """{ "status": "fail", "code": "400", "data": "Morbiditas sudah diverifikasi dan terkunci." }"""
                            }
                        };
                    }

                    return new WireMock.ResponseMessage
                    {
                        StatusCode = 200,
                        BodyData = new WireMock.Util.BodyData
                        {
                            DetectedBodyType = WireMock.Types.BodyType.String,
                            BodyAsString = """{ "status": "success", "code": "200", "data": "Done" }"""
                        }
                    };
                }));

        // Morbiditas Verify
        _server
            .Given(Request.Create().WithPath("/api/Morbiditas/verify").UsingPut())
            .RespondWith(Response.Create()
                .WithCallback(_ =>
                {
                    isVerified = true;
                    return new WireMock.ResponseMessage
                    {
                        StatusCode = 200,
                        BodyData = new WireMock.Util.BodyData
                        {
                            DetectedBodyType = WireMock.Types.BodyType.String,
                            BodyAsString = """{ "status": "success", "code": "200", "data": "Done" }"""
                        }
                    };
                }));

        // Morbiditas Unlock
        _server
            .Given(Request.Create().WithPath("/api/Morbiditas/unlock").UsingPut())
            .RespondWith(Response.Create()
                .WithCallback(req =>
                {
                    using var doc = JsonDocument.Parse(req.Body ?? "{}");
                    unlockReason = doc.RootElement.GetProperty("unlockReason").GetString() ?? string.Empty;
                    isVerified = false;
                    return new WireMock.ResponseMessage
                    {
                        StatusCode = 200,
                        BodyData = new WireMock.Util.BodyData
                        {
                            DetectedBodyType = WireMock.Types.BodyType.String,
                            BodyAsString = """{ "status": "success", "code": "200", "data": "Done" }"""
                        }
                    };
                }));

        // Morbiditas GetByRegId
        _server
            .Given(Request.Create().WithPath("/api/Morbiditas/RG-IT-001").UsingGet())
            .RespondWith(Response.Create()
                .WithCallback(_ =>
                {
                    var diagList = diagCodes.Select((code, idx) => new
                    {
                        noUrut = idx + 1,
                        isUtama = code == primaryDiagCode,
                        icdCode = code,
                        icdName = code == "A09" ? "Diarrhoea and gastroenteritis" : "Functional dyspepsia",
                        icdTypeId = 1,
                        icdTypeName = "REGULER"
                    });

                    var payload = new
                    {
                        status = "success",
                        code = "200",
                        data = new
                        {
                            regId = "RG-IT-001",
                            pasienId = "PS-001",
                            pasienName = "Siti Aminah",
                            tglLahir = "1990-05-12",
                            gender = "P",
                            address = "Jl. Merdeka No. 10",
                            kota = "Pekalongan",
                            tglMasuk = "2026-11-28",
                            tglKeluar = "2026-11-30",
                            regJenis = "Rawat Inap",
                            tipeJaminanId = "JKN",
                            tipeJaminan = "BPJS Kesehatan",
                            dokterId = "DR01",
                            dokterName = "dr. Ahmad",
                            layananId = "LY01",
                            layananName = "Bangsal Melati",
                            userCreateId = "KODER01",
                            tglJamCreate = "2026-11-30 08:00:00",
                            userModifyId = "KODER01",
                            tglJamModify = "2026-11-30 10:05:00",
                            isVerified,
                            userVerifyId = isVerified ? "VERIF01" : string.Empty,
                            tglJamVerify = isVerified ? "2026-11-30 10:10:00" : "3000-01-01 00:00:00",
                            unlockReason,
                            discharge = new
                            {
                                keadaanKeluarDkId = "1",
                                keadaanKeluarDkName = "Sembuh",
                                caraKeluarDkId = "1",
                                caraKeluarDkName = "Pulang Biasa",
                                alasanPulangPaksaId = "-",
                                alasanPulangPaksaName = "-",
                                diagSebabMatiId = "-",
                                diagSebabMatiName = "-",
                                rujukanId = "-",
                                rujukanName = "-",
                                alasanDirujuk = "-"
                            },
                            diagList
                        }
                    };

                    return new WireMock.ResponseMessage
                    {
                        StatusCode = 200,
                        Headers = new Dictionary<string, WireMock.Types.WireMockList<string>>
                        {
                            ["Content-Type"] = new("application/json")
                        },
                        BodyData = new WireMock.Util.BodyData
                        {
                            DetectedBodyType = WireMock.Types.BodyType.String,
                            BodyAsString = JsonSerializer.Serialize(payload)
                        }
                    };
                }));

        using var provider = BuildServiceProvider(_server.Urls[0]);
        using var scope = provider.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        var masterCtrl = new BrmMasterController(mediator);
        var diag9CmCtrl = new Diagnosis9CmController(mediator);
        var morbiditasCtrl = new MorbiditasController(mediator);

        // 1. Lookup Master ICD-10, ICD-9-CM, & Keadaan Keluar
        var icd10Search = (await masterCtrl.SearchIcd10(new BrmSearchKeywordRequest("A09")))
            .Should().BeOfType<OkObjectResult>().Subject.Value.Should().BeOfType<JSendOk>().Subject;
        icd10Search.data.Should().BeAssignableTo<IEnumerable<BrmIcd10Dto>>()
            .Which.Should().ContainSingle(x => x.IcdXId == "A09");

        var icd9Search = (await masterCtrl.SearchIcd9Cm(new BrmSearchKeywordRequest("87.44")))
            .Should().BeOfType<OkObjectResult>().Subject.Value.Should().BeOfType<JSendOk>().Subject;
        icd9Search.data.Should().BeAssignableTo<IEnumerable<BrmIcd9CmDto>>()
            .Which.Should().ContainSingle(x => x.Icd9CmId == "87.44");

        var keluarList = (await masterCtrl.ListKeadaanKeluarDk())
            .Should().BeOfType<OkObjectResult>().Subject.Value.Should().BeOfType<JSendOk>().Subject;
        keluarList.data.Should().BeAssignableTo<IEnumerable<BrmKeadaanKeluarDkDto>>()
            .Which.Should().ContainSingle(x => x.KeadaanKeluarDkId == "1");

        // 2. Inisiasi Morbiditas
        var createRes = await morbiditasCtrl.Create(new CreateMorbiditasCommand("RG-IT-001", "KODER01"));
        createRes.Should().BeOfType<OkObjectResult>();

        // 3. Add Diagnosa ICD-10 & Set Urut
        var addDiagRes = await morbiditasCtrl.AddDiagReguler(new AddMorbiditasDiagRegulerCommand("RG-IT-001", "A09"));
        addDiagRes.Should().BeOfType<OkObjectResult>();

        var setUrutRes = await morbiditasCtrl.SetDiagUrut(new SetMorbiditasDiagUrutCommand("RG-IT-001", "A09", 1));
        setUrutRes.Should().BeOfType<OkObjectResult>();

        // 4. Add Tindakan ICD-9-CM
        var add9CmRes = (await diag9CmCtrl.AddDiagnosis9Cm(new AddDiagnosis9CmCommand("RG-IT-001", "87.44", "KODER01")))
            .Should().BeOfType<OkObjectResult>().Subject.Value.Should().BeOfType<JSendOk>().Subject;
        add9CmRes.data.Should().BeOfType<BrmAddDiagnosis9CmResultDto>()
            .Which.Icd9CmId.Should().Be("87.44");

        // 5. Update Discharge
        var dischargeRes = await morbiditasCtrl.AddDischarge(new AddMorbiditasDischargeCommand(
            "RG-IT-001", "1", "1", "-", "-", "-", "-", "KODER01"));
        dischargeRes.Should().BeOfType<OkObjectResult>();

        // 6. Get & Verify NoUrut, IsUtama, Demographics, Audit
        var getBeforeVerify = (await morbiditasCtrl.GetByRegId("RG-IT-001"))
            .Should().BeOfType<OkObjectResult>().Subject.Value.Should().BeOfType<JSendOk>().Subject;
        var dtoBefore = getBeforeVerify.data.Should().BeOfType<BrmMorbiditasGetDto>().Subject;
        dtoBefore.PasienId.Should().Be("PS-001");
        dtoBefore.PasienName.Should().Be("Siti Aminah");
        dtoBefore.TglLahir.Should().Be("1990-05-12");
        dtoBefore.Gender.Should().Be("P");
        dtoBefore.UserCreateId.Should().Be("KODER01");
        dtoBefore.IsVerified.Should().BeFalse();
        dtoBefore.Discharge.KeadaanKeluarDkName.Should().Be("Sembuh");
        dtoBefore.DiagList.Should().ContainSingle(d => d.IcdCode == "A09" && d.NoUrut == 1 && d.IsUtama);

        // 7. Verify (Lock)
        var verifyRes = await morbiditasCtrl.Verify(new VerifyMorbiditasCommand("RG-IT-001", "VERIF01"));
        verifyRes.Should().BeOfType<OkObjectResult>();

        // 8. Guard mutasi saat terkunci (400 Bad Request)
        var lockedDiagRes = (await morbiditasCtrl.AddDiagReguler(new AddMorbiditasDiagRegulerCommand("RG-IT-001", "K30")))
            .Should().BeOfType<ObjectResult>().Subject;
        lockedDiagRes.StatusCode.Should().Be(400);
        lockedDiagRes.Value.Should().BeOfType<JSend>().Which.status.Should().Be("fail");

        var locked9CmRes = (await diag9CmCtrl.AddDiagnosis9Cm(new AddDiagnosis9CmCommand("RG-IT-001", "87.44", "KODER01")))
            .Should().BeOfType<ObjectResult>().Subject;
        locked9CmRes.StatusCode.Should().Be(400);
        locked9CmRes.Value.Should().BeOfType<JSend>().Which.status.Should().Be("fail");

        var lockedDischargeRes = (await morbiditasCtrl.AddDischarge(new AddMorbiditasDischargeCommand(
            "RG-IT-001", "1", "1", "-", "-", "-", "-", "KODER01")))
            .Should().BeOfType<ObjectResult>().Subject;
        lockedDischargeRes.StatusCode.Should().Be(400);

        // 9. Unlock
        var unlockRes = await morbiditasCtrl.Unlock(new UnlockMorbiditasCommand(
            "RG-IT-001", "VERIF01", "Tambah diagnosa sekunder"));
        unlockRes.Should().BeOfType<OkObjectResult>();

        // 10. Mutasi berhasil kembali setelah Unlock, lalu Re-Verify
        var unlockedDiagRes = await morbiditasCtrl.AddDiagReguler(new AddMorbiditasDiagRegulerCommand("RG-IT-001", "K30"));
        unlockedDiagRes.Should().BeOfType<OkObjectResult>();

        var reVerifyRes = await morbiditasCtrl.Verify(new VerifyMorbiditasCommand("RG-IT-001", "VERIF01"));
        reVerifyRes.Should().BeOfType<OkObjectResult>();

        var getAfterReVerify = (await morbiditasCtrl.GetByRegId("RG-IT-001"))
            .Should().BeOfType<OkObjectResult>().Subject.Value.Should().BeOfType<JSendOk>().Subject;
        var dtoAfter = getAfterReVerify.data.Should().BeOfType<BrmMorbiditasGetDto>().Subject;
        dtoAfter.IsVerified.Should().BeTrue();
        dtoAfter.UserVerifyId.Should().Be("VERIF01");
        dtoAfter.UnlockReason.Should().Be("Tambah diagnosa sekunder");
        dtoAfter.DiagList.Should().HaveCount(2);
        dtoAfter.DiagList.Should().Contain(d => d.IcdCode == "A09" && d.NoUrut == 1 && d.IsUtama);
        dtoAfter.DiagList.Should().Contain(d => d.IcdCode == "K30" && d.NoUrut == 2 && !d.IsUtama);
    }

    [Fact]
    public async Task UpstreamErrors_400_And_404_PropagatedAcrossAllBrmControllers()
    {
        _server
            .Given(Request.Create().WithPath("/api/Morbiditas/verify").UsingPut())
            .RespondWith(Response.Create()
                .WithStatusCode(400)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{ "status": "fail", "code": "400", "data": "Morbiditas harus memiliki tepat satu diagnosa utama." }"""));

        _server
            .Given(Request.Create().WithPath("/api/Morbiditas/RG-404").UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(404)
                .WithBody("Morbiditas RG-404 not found"));

        _server
            .Given(Request.Create().WithPath("/api/Diagnosis9Cm").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(400)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{ "status": "fail", "code": "400", "data": "Kode ICD-9-CM tidak valid." }"""));

        _server
            .Given(Request.Create().WithPath("/api/Diagnosis9Cm/RegId/RG-404").UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(404)
                .WithBody("Not found"));

        _server
            .Given(Request.Create().WithPath("/api/IcdX/ZZZ99").UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(404)
                .WithBody("ICD-10 ZZZ99 tidak ditemukan"));

        using var provider = BuildServiceProvider(_server.Urls[0]);
        using var scope = provider.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        var morbiditasCtrl = new MorbiditasController(mediator);
        var diag9CmCtrl = new Diagnosis9CmController(mediator);
        var masterCtrl = new BrmMasterController(mediator);

        // 400 Bad Request
        var m400 = (await morbiditasCtrl.Verify(new VerifyMorbiditasCommand("RG-001", "VERIF01")))
            .Should().BeOfType<ObjectResult>().Subject;
        m400.StatusCode.Should().Be(400);
        m400.Value.Should().BeOfType<JSend>().Which.status.Should().Be("fail");

        var d400 = (await diag9CmCtrl.AddDiagnosis9Cm(new AddDiagnosis9CmCommand("RG-001", "INVALID", "USR01")))
            .Should().BeOfType<ObjectResult>().Subject;
        d400.StatusCode.Should().Be(400);
        d400.Value.Should().BeOfType<JSend>().Which.status.Should().Be("fail");

        // 404 Not Found
        var m404 = (await morbiditasCtrl.GetByRegId("RG-404"))
            .Should().BeOfType<ObjectResult>().Subject;
        m404.StatusCode.Should().Be(404);
        m404.Value.Should().BeOfType<JSend>().Which.status.Should().Be("fail");

        var d404 = (await diag9CmCtrl.ListDiagnosis9Cm("RG-404"))
            .Should().BeOfType<ObjectResult>().Subject;
        d404.StatusCode.Should().Be(404);

        var master404 = (await masterCtrl.GetIcd10("ZZZ99"))
            .Should().BeOfType<ObjectResult>().Subject;
        master404.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task DeterministicTimeout_Returns502BadGatewayAcrossAllBrmControllers()
    {
        var timeoutHandler = new TimeoutSimulatingHttpMessageHandler();
        var restFactory = new StubHandlerRestClientFactory(timeoutHandler);

        using var provider = BuildServiceProvider("http://emr25.timeout.local", restFactory);
        using var scope = provider.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        var morbiditasCtrl = new MorbiditasController(mediator);
        var diag9CmCtrl = new Diagnosis9CmController(mediator);
        var masterCtrl = new BrmMasterController(mediator);

        var m502 = (await morbiditasCtrl.GetByRegId("RG-001"))
            .Should().BeOfType<ObjectResult>().Subject;
        m502.StatusCode.Should().Be((int)HttpStatusCode.BadGateway);
        m502.Value.Should().BeOfType<JSend>().Which.status.Should().Be("error");

        var d502 = (await diag9CmCtrl.ListDiagnosis9Cm("RG-001"))
            .Should().BeOfType<ObjectResult>().Subject;
        d502.StatusCode.Should().Be((int)HttpStatusCode.BadGateway);
        d502.Value.Should().BeOfType<JSend>().Which.status.Should().Be("error");

        var master502 = (await masterCtrl.ListKeadaanKeluarDk())
            .Should().BeOfType<ObjectResult>().Subject;
        master502.StatusCode.Should().Be((int)HttpStatusCode.BadGateway);
        master502.Value.Should().BeOfType<JSend>().Which.status.Should().Be("error");

        timeoutHandler.RequestCount.Should().Be(3);
    }

    [Fact]
    public async Task UnreachableUpstream_Returns502BadGatewayAcrossAllBrmControllers()
    {
        using var provider = BuildServiceProvider("http://127.0.0.1:1");
        using var scope = provider.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        var morbiditasCtrl = new MorbiditasController(mediator);
        var diag9CmCtrl = new Diagnosis9CmController(mediator);
        var masterCtrl = new BrmMasterController(mediator);

        var m502 = (await morbiditasCtrl.GetByRegId("RG-001"))
            .Should().BeOfType<ObjectResult>().Subject;
        m502.StatusCode.Should().Be((int)HttpStatusCode.BadGateway);
        m502.Value.Should().BeOfType<JSend>().Which.status.Should().Be("error");

        var d502 = (await diag9CmCtrl.ListDiagnosis9Cm("RG-001"))
            .Should().BeOfType<ObjectResult>().Subject;
        d502.StatusCode.Should().Be((int)HttpStatusCode.BadGateway);
        d502.Value.Should().BeOfType<JSend>().Which.status.Should().Be("error");

        var master502 = (await masterCtrl.SearchIcd10(new BrmSearchKeywordRequest("A09")))
            .Should().BeOfType<ObjectResult>().Subject;
        master502.StatusCode.Should().Be((int)HttpStatusCode.BadGateway);
        master502.Value.Should().BeOfType<JSend>().Which.status.Should().Be("error");
    }

    private sealed class StubHandlerRestClientFactory(HttpMessageHandler handler) : IRestClientFactory
    {
        public RestClient Create(string endpoint)
            => new(new RestClientOptions(endpoint)
            {
                ConfigureMessageHandler = _ => handler
            });
    }

    private sealed class TimeoutSimulatingHttpMessageHandler : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;
            throw new TaskCanceledException("Simulated 15s upstream timeout.");
        }
    }
}
