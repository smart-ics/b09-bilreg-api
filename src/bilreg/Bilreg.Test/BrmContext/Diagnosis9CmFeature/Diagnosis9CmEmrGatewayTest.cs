using System.Net;
using Bilreg.Api.Configurations;
using Bilreg.Api.Controllers.BrmContext.Diagnosis9CmFeature;
using Bilreg.Application.BrmContext.BrmMasterFeature;
using Bilreg.Application.BrmContext.Diagnosis9CmFeature;
using Bilreg.Infrastructure.BrmContext.Diagnosis9CmFeature;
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

namespace Bilreg.Test.BrmContext.Diagnosis9CmFeature;

public class Diagnosis9CmEmrGatewayTest : IDisposable
{
    private readonly WireMockServer _server;
    private readonly Diagnosis9CmEmrGateway _sut;

    public Diagnosis9CmEmrGatewayTest()
    {
        _server = WireMockServer.Start();

        var emrOptions = Options.Create(new EmrOptions
        {
            BaseApiUrl = _server.Urls[0]
        });

        _sut = new Diagnosis9CmEmrGateway(emrOptions, new RestClientFactory());
    }

    public void Dispose()
    {
        _server.Stop();
        _server.Dispose();
    }

    [Fact]
    public void AddInfrastructure_RegistersIDiagnosis9CmEmrGatewayWithEmrOptions()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Emr:BaseApiUrl"] = "http://localhost:5055"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddInfrastructure(config);

        var descriptor = services.FirstOrDefault(s => s.ServiceType == typeof(IDiagnosis9CmEmrGateway));
        descriptor.Should().NotBeNull();
        descriptor!.ImplementationType.Should().Be(typeof(Diagnosis9CmEmrGateway));
        descriptor.Lifetime.Should().Be(ServiceLifetime.Scoped);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<EmrOptions>>();
        options.Value.BaseApiUrl.Should().Be("http://localhost:5055");
    }

    [Fact]
    public async Task ListByRegId_WhenSuccessful_GetsUpstreamAndUnwrapsJSendOk()
    {
        var body = """
        {
            "status": "success",
            "code": "200",
            "data": [
                {
                    "regId": "RG001",
                    "pasienId": "PS001",
                    "pasienName": "Budi",
                    "noUrut": 1,
                    "icd9CmId": "99.04",
                    "icd9CmName": "Transfusion of packed cells",
                    "icd9CmNote": "PRC 2 kolf",
                    "userrId": "USR01",
                    "tglJam": "2026-11-30 10:00:00"
                }
            ]
        }
        """;

        _server
            .Given(Request.Create()
                .WithPath("/api/Diagnosis9Cm/RegId/RG001")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(body));

        var result = await _sut.ListByRegId("RG001");

        result.Success.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        var items = result.Data!.ToList();
        items.Should().HaveCount(1);
        items[0].RegId.Should().Be("RG001");
        items[0].NoUrut.Should().Be(1);
        items[0].Icd9CmId.Should().Be("99.04");
        items[0].UserrId.Should().Be("USR01");
    }

    [Fact]
    public async Task ListByRegId_WhenRegIdIsEmpty_ReturnsBadRequestWithoutCallingUpstream()
    {
        var result = await _sut.ListByRegId("   ");

        result.Success.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        _server.LogEntries.Should().BeEmpty();
    }

    [Fact]
    public async Task Add_WhenSuccessful_PostsCommandAndUnwrapsJSendOk()
    {
        var body = """
        {
            "status": "success",
            "code": "200",
            "data": {
                "regId": "RG001",
                "pasienId": "PS001",
                "pasienName": "Budi",
                "icd9CmId": "99.04",
                "icd9CmName": "Transfusion of packed cells",
                "icd9CmNote": "",
                "userrId": "USR01",
                "tglJam": "2026-11-30 10:00:00"
            }
        }
        """;

        _server
            .Given(Request.Create()
                .WithPath("/api/Diagnosis9Cm")
                .UsingPost()
                .WithBody(b => b != null
                    && b.Contains("\"regId\":\"RG001\"", StringComparison.Ordinal)
                    && b.Contains("\"icd9CmId\":\"99.04\"", StringComparison.Ordinal)
                    && b.Contains("\"userrId\":\"USR01\"", StringComparison.Ordinal)))
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(body));

        var result = await _sut.Add(new AddDiagnosis9CmRequest("RG001", "99.04", "USR01"));

        result.Success.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        result.Data!.RegId.Should().Be("RG001");
        result.Data.Icd9CmId.Should().Be("99.04");
        result.Data.UserrId.Should().Be("USR01");
    }

    [Fact]
    public async Task Remove_WhenUpstreamReturnsEmpty200Ok_ReturnsSuccessDone()
    {
        _server
            .Given(Request.Create()
                .WithPath("/api/Diagnosis9Cm/Remove")
                .UsingPut()
                .WithBody(b => b != null
                    && b.Contains("\"regId\":\"RG001\"", StringComparison.Ordinal)
                    && b.Contains("\"icd9CmId\":\"99.04\"", StringComparison.Ordinal)))
            .RespondWith(Response.Create()
                .WithStatusCode(200));

        var result = await _sut.Remove(new RemoveDiagnosis9CmRequest("RG001", "99.04"));

        result.Success.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        result.Data.Should().Be("Done");
    }

    [Fact]
    public async Task DeleteByRegId_WhenUpstreamReturnsEmpty200Ok_ReturnsSuccessDone()
    {
        _server
            .Given(Request.Create()
                .WithPath("/api/Diagnosis9Cm")
                .UsingDelete()
                .WithBody(b => b != null && b.Contains("\"regId\":\"RG001\"", StringComparison.Ordinal)))
            .RespondWith(Response.Create()
                .WithStatusCode(200));

        var result = await _sut.DeleteByRegId(new DeleteRegDiagnosis9CmRequest("RG001"));

        result.Success.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        result.Data.Should().Be("Done");
    }

    [Fact]
    public async Task SetUrut_WhenSuccessful_PutsCommandAndUnwrapsJSendOk()
    {
        _server
            .Given(Request.Create()
                .WithPath("/api/Diagnosis9Cm/SetUrut")
                .UsingPut()
                .WithBody(b => b != null
                    && b.Contains("\"regId\":\"RG001\"", StringComparison.Ordinal)
                    && b.Contains("\"icd9CmId\":\"99.04\"", StringComparison.Ordinal)
                    && b.Contains("\"noUrut\":2", StringComparison.Ordinal)))
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{"status":"success","code":"200","data":"Done"}"""));

        var result = await _sut.SetUrut(new Diagnosis9CmSetUrutRequest("RG001", "99.04", 2));

        result.Success.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        result.Data.Should().Be("Done");
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, 400, "Data tindakan tidak valid.")]
    [InlineData(HttpStatusCode.NotFound, 404, "Registrasi tidak ditemukan.")]
    [InlineData(HttpStatusCode.InternalServerError, 502, "Layanan EMR25 API tidak dapat dihubungi atau mengalami timeout.")]
    public async Task Gateway_MapsUpstreamErrorStatusCodes(
        HttpStatusCode upstreamCode,
        int expectedCode,
        string upstreamMessage)
    {
        _server
            .Given(Request.Create()
                .WithPath("/api/Diagnosis9Cm/RegId/RG999")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(upstreamCode)
                .WithHeader("Content-Type", "application/json")
                .WithBody($$"""{"status":"fail","code":"{{(int)upstreamCode}}","data":"{{upstreamMessage}}"}"""));

        var result = await _sut.ListByRegId("RG999");

        result.Success.Should().BeFalse();
        result.StatusCode.Should().Be(expectedCode);
        result.ErrorMessage.Should().Be(upstreamMessage);
    }

    [Fact]
    public async Task Gateway_WhenUpstreamUnreachable_Returns502BadGateway()
    {
        var unreachableSut = new Diagnosis9CmEmrGateway(
            Options.Create(new EmrOptions { BaseApiUrl = "http://127.0.0.1:1" }),
            new RestClientFactory());

        var result = await unreachableSut.ListByRegId("RG001");

        result.Success.Should().BeFalse();
        result.StatusCode.Should().Be(502);
    }

    [Fact]
    public async Task Controller_AllEndpoints_ForwardToMediatorAndWrapJSendOk()
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(It.IsAny<ListDiagnosis9CmQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BrmGatewayResult<IEnumerable<BrmDiagnosis9CmItemDto>>.Ok([
                new BrmDiagnosis9CmItemDto { RegId = "RG001", NoUrut = 1, Icd9CmId = "99.04" }
            ]));
        mediator.Setup(m => m.Send(It.IsAny<AddDiagnosis9CmCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BrmGatewayResult<BrmAddDiagnosis9CmResultDto>.Ok(
                new BrmAddDiagnosis9CmResultDto { RegId = "RG001", Icd9CmId = "99.04" }));
        mediator.Setup(m => m.Send(It.IsAny<RemoveDiagnosis9CmCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BrmGatewayResult<string>.Ok("Done"));
        mediator.Setup(m => m.Send(It.IsAny<DeleteRegDiagnosis9CmCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BrmGatewayResult<string>.Ok("Done"));
        mediator.Setup(m => m.Send(It.IsAny<Diagnosis9CmSetUrutCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BrmGatewayResult<string>.Ok("Done"));

        var controller = new Diagnosis9CmController(mediator.Object);

        var listRes = await controller.ListDiagnosis9Cm("RG001");
        listRes.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeOfType<JSendOk>();

        var addRes = await controller.AddDiagnosis9Cm(new AddDiagnosis9CmCommand("RG001", "99.04", "USR01"));
        addRes.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeOfType<JSendOk>();

        var removeRes = await controller.RemoveDiagnosis9Cm(new RemoveDiagnosis9CmCommand("RG001", "99.04"));
        removeRes.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeOfType<JSendOk>();

        var deleteRes = await controller.DeleteByRegId(new DeleteRegDiagnosis9CmCommand("RG001"));
        deleteRes.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeOfType<JSendOk>();

        var setUrutRes = await controller.SetUrut(new Diagnosis9CmSetUrutCommand("RG001", "99.04", 2));
        setUrutRes.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeOfType<JSendOk>();
    }

    [Fact]
    public async Task Controller_WhenGatewayFails_ReturnsUpstreamStatusCodeInJSend()
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(It.IsAny<ListDiagnosis9CmQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BrmGatewayResult<IEnumerable<BrmDiagnosis9CmItemDto>>.Fail(502, "Upstream timeout"));

        var controller = new Diagnosis9CmController(mediator.Object);

        var result = await controller.ListDiagnosis9Cm("RG001");

        var objectResult = result.Should().BeOfType<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(502);
        var jsend = objectResult.Value.Should().BeOfType<JSend>().Subject;
        jsend.status.Should().Be("error");
        jsend.code.Should().Be("502");
    }
}
