using System.Net;
using System.Text.Json;
using Bilreg.Api.Configurations;
using Bilreg.Api.Controllers.BrmContext.DiagnosisSnomedFeature;
using Bilreg.Application.BrmContext.BrmMasterFeature;
using Bilreg.Application.BrmContext.DiagnosisSnomedFeature;
using Bilreg.Infrastructure.BrmContext.DiagnosisSnomedFeature;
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

namespace Bilreg.Test.BrmContext.DiagnosisSnomedFeature;

public class DiagnosisSnomedEmrGatewayTest : IDisposable
{
    private readonly WireMockServer _server;
    private readonly DiagnosisSnomedEmrGateway _sut;

    public DiagnosisSnomedEmrGatewayTest()
    {
        _server = WireMockServer.Start();

        var emrOptions = Options.Create(new EmrOptions
        {
            BaseApiUrl = _server.Urls[0]
        });

        _sut = new DiagnosisSnomedEmrGateway(emrOptions, new RestClientFactory());
    }

    public void Dispose()
    {
        _server.Stop();
        _server.Dispose();
    }

    [Fact]
    public void AddInfrastructure_RegistersIDiagnosisSnomedEmrGatewayWithEmrOptions()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Emr:BaseApiUrl"] = "http://localhost:5055"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddInfrastructure(config);

        var descriptor = services.FirstOrDefault(s => s.ServiceType == typeof(IDiagnosisSnomedEmrGateway));
        descriptor.Should().NotBeNull();
        descriptor!.ImplementationType.Should().Be(typeof(DiagnosisSnomedEmrGateway));
        descriptor.Lifetime.Should().Be(ServiceLifetime.Scoped);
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
                    "noUrut": 1,
                    "procedureCategoryId": "387713003",
                    "procedureCategoryName": "Surgical procedure",
                    "bodySiteId": "12738006",
                    "bodySiteName": "Brain structure",
                    "userrId": "USR01",
                    "tglJam": "2026-12-01 10:00:00"
                }
            ]
        }
        """;

        _server
            .Given(Request.Create()
                .WithPath("/api/DiagnosisSnomedCt/Procedure/RegId/RG001")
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
        items[0].ProcedureCategoryId.Should().Be("387713003");
        items[0].BodySiteId.Should().Be("12738006");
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
                "noUrut": 1,
                "procedureCategoryId": "387713003",
                "bodySiteId": "12738006",
                "userrId": "USR01"
            }
        }
        """;

        _server
            .Given(Request.Create()
                .WithPath("/api/DiagnosisSnomedCt/Procedure")
                .UsingPost()
                .WithBody(b => b != null
                    && b.Contains("\"regId\":\"RG001\"", StringComparison.Ordinal)
                    && b.Contains("\"procedureCategoryId\":\"387713003\"", StringComparison.Ordinal)
                    && b.Contains("\"bodySiteId\":\"12738006\"", StringComparison.Ordinal)
                    && b.Contains("\"userrId\":\"USR01\"", StringComparison.Ordinal)))
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(body));

        var result = await _sut.Add(new AddSnomedProcedureRequest("RG001", "387713003", "12738006", "USR01"));

        result.Success.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        result.Data.Should().NotBeNull();
        result.Data!.Value.GetProperty("regId").GetString().Should().Be("RG001");
        result.Data.Value.GetProperty("bodySiteId").GetString().Should().Be("12738006");
    }

    [Fact]
    public async Task Add_WhenUpstreamReturnsEmpty200Ok_ReturnsSuccessDone()
    {
        _server
            .Given(Request.Create()
                .WithPath("/api/DiagnosisSnomedCt/Procedure")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200));

        var result = await _sut.Add(new AddSnomedProcedureRequest("RG001", "387713003", "12738006", "USR01"));

        result.Success.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        result.Data!.Value.GetString().Should().Be("Done");
    }

    [Fact]
    public async Task Remove_WhenUpstreamReturnsEmpty200Ok_ReturnsSuccessDone()
    {
        _server
            .Given(Request.Create()
                .WithPath("/api/DiagnosisSnomedCt/Procedure/Remove")
                .UsingPut()
                .WithBody(b => b != null
                    && b.Contains("\"regId\":\"RG001\"", StringComparison.Ordinal)
                    && b.Contains("\"bodySiteId\":\"12738006\"", StringComparison.Ordinal)))
            .RespondWith(Response.Create()
                .WithStatusCode(200));

        var result = await _sut.Remove(new RemoveSnomedProcedureRequest("RG001", "387713003", "12738006", 1));

        result.Success.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        result.Data.Should().Be("Done");
    }

    [Fact]
    public async Task SetUrut_WhenSuccessful_PutsCommandAndUnwrapsJSendOk()
    {
        _server
            .Given(Request.Create()
                .WithPath("/api/DiagnosisSnomedCt/Procedure/SetUrut")
                .UsingPut()
                .WithBody(b => b != null
                    && b.Contains("\"regId\":\"RG001\"", StringComparison.Ordinal)
                    && b.Contains("\"bodySiteId\":\"12738006\"", StringComparison.Ordinal)
                    && b.Contains("\"noUrut\":2", StringComparison.Ordinal)))
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{"status":"success","code":"200","data":"Done"}"""));

        var result = await _sut.SetUrut(new SnomedProcedureSetUrutRequest("RG001", "387713003", "12738006", 2));

        result.Success.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        result.Data.Should().Be("Done");
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, 400, "Data prosedur SNOMED tidak valid.")]
    [InlineData(HttpStatusCode.NotFound, 404, "Registrasi tidak ditemukan.")]
    [InlineData(HttpStatusCode.InternalServerError, 502, "Layanan EMR25 API tidak dapat dihubungi atau mengalami timeout.")]
    public async Task Gateway_MapsUpstreamErrorStatusCodes(
        HttpStatusCode upstreamCode,
        int expectedCode,
        string upstreamMessage)
    {
        _server
            .Given(Request.Create()
                .WithPath("/api/DiagnosisSnomedCt/Procedure/RegId/RG999")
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
    public async Task Controller_AllEndpoints_ForwardToMediatorAndWrapJSendOk()
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(It.IsAny<ListSnomedProcedureQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BrmGatewayResult<IEnumerable<BrmSnomedProcedureItemDto>>.Ok([
                new BrmSnomedProcedureItemDto { RegId = "RG001", NoUrut = 1, BodySiteId = "12738006" }
            ]));
        using var jsonDoc = JsonDocument.Parse("""{"regId":"RG001"}""");
        mediator.Setup(m => m.Send(It.IsAny<AddSnomedProcedureCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BrmGatewayResult<JsonElement?>.Ok(jsonDoc.RootElement.Clone()));
        mediator.Setup(m => m.Send(It.IsAny<RemoveSnomedProcedureCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BrmGatewayResult<string>.Ok("Done"));
        mediator.Setup(m => m.Send(It.IsAny<SnomedProcedureSetUrutCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BrmGatewayResult<string>.Ok("Done"));

        var controller = new DiagnosisSnomedController(mediator.Object);

        var listRes = await controller.ListSnomedProcedure("RG001");
        listRes.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeOfType<JSendOk>();

        var addRes = await controller.AddSnomedProcedure(new AddSnomedProcedureCommand("RG001", "387713003", "12738006", "USR01"));
        addRes.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeOfType<JSendOk>();

        var removeRes = await controller.RemoveSnomedProcedure(new RemoveSnomedProcedureCommand("RG001", "387713003", "12738006", 1));
        removeRes.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeOfType<JSendOk>();

        var setUrutRes = await controller.SetUrut(new SnomedProcedureSetUrutCommand("RG001", "387713003", "12738006", 2));
        setUrutRes.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeOfType<JSendOk>();
    }

    [Fact]
    public async Task Controller_WhenGatewayFails_ReturnsUpstreamStatusCodeInJSend()
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(It.IsAny<ListSnomedProcedureQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BrmGatewayResult<IEnumerable<BrmSnomedProcedureItemDto>>.Fail(502, "Upstream timeout"));

        var controller = new DiagnosisSnomedController(mediator.Object);

        var result = await controller.ListSnomedProcedure("RG001");

        var objectResult = result.Should().BeOfType<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(502);
        var jsend = objectResult.Value.Should().BeOfType<JSend>().Subject;
        jsend.status.Should().Be("error");
        jsend.code.Should().Be("502");
    }
}
