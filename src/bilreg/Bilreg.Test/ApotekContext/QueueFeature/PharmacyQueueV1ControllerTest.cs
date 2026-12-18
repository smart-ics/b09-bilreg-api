using System.Reflection;
using System.Security.Claims;
using Bilreg.Api.Authorization;
using Bilreg.Api.Controllers.ApotekContext;
using Bilreg.Application.ApotekContext.QueueFeature;
using Bilreg.Application.ApotekContext.QueueFeature.UseCases;
using Bilreg.Application.Shared;
using Bilreg.Domain.ApotekContext.QueueFeature;
using Bilreg.Domain.ApotekContext.Shared;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Nuna.Lib.ActionResultHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Test.ApotekContext.QueueFeature;

public class PharmacyQueueV1ControllerTest
{
    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<ICurrentUserContext> _user = new();
    private readonly Mock<ITglJamProvider> _clock = new();
    private readonly PharmacyQueueV1Controller _sut;

    public PharmacyQueueV1ControllerTest()
    {
        _clock.Setup(x => x.Now).Returns(new DateTime(2026, 12, 18, 9, 30, 0));
        _user.Setup(x => x.GetActorUserId()).Returns("PETUGAS_01");

        _sut = new PharmacyQueueV1Controller(_mediator.Object, _user.Object, _clock.Object);

        var httpContext = new DefaultHttpContext();
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "PETUGAS_01"),
            new Claim(ClaimTypes.Name, "Petugas Apotek 1")
        ], "TestAuth"));

        _sut.ControllerContext = new ControllerContext
        {
            HttpContext = httpContext
        };
    }

    [Fact]
    public void Controller_HasExpectedRouteSecurityAndEndpoints_WithZeroLoketRoutes()
    {
        var type = typeof(PharmacyQueueV1Controller);
        type.GetCustomAttribute<RouteAttribute>()!.Template.Should().Be("api/v1/pharmacy-queue");
        type.GetCustomAttribute<ApiControllerAttribute>().Should().NotBeNull();
        type.GetCustomAttribute<AuthorizeAttribute>().Should().NotBeNull();
        type.GetCustomAttribute<ServiceFilterAttribute>()!.ServiceType.Should().Be(typeof(ApotekExceptionFilter));

        var methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);

        var allRoutes = methods
            .SelectMany(m => m.GetCustomAttributes<HttpGetAttribute>().Select(a => a.Template)
                .Concat(m.GetCustomAttributes<HttpPostAttribute>().Select(a => a.Template))
                .Concat(m.GetCustomAttributes<HttpPutAttribute>().Select(a => a.Template))
                .Concat(m.GetCustomAttributes<HttpDeleteAttribute>().Select(a => a.Template)))
            .Where(t => t is not null)
            .ToList();

        allRoutes.Should().NotContain(r => r!.Contains("loket", StringComparison.OrdinalIgnoreCase));
        allRoutes.Should().Contain([
            "intake",
            "service-points",
            "service-points/{servicePointId}",
            "workstations",
            "workstations/{workstationId}",
            "workstations/{workstationId}/service-points",
            "displays/{workstationId}/snapshot",
            "worklist",
            "call-next",
            "call-serah",
            "recall",
            "skip",
            "start-service",
            "release",
            "map-demand",
            "flag-pasien-hadir",
            "complete-handover"
        ]);
    }

    [Fact]
    public void Public_And_Admin_Endpoints_HaveExpectedAuthorizationAttributes()
    {
        var type = typeof(PharmacyQueueV1Controller);

        foreach (var name in new[]
        {
            nameof(PharmacyQueueV1Controller.Intake),
            nameof(PharmacyQueueV1Controller.ListServicePoints),
            nameof(PharmacyQueueV1Controller.GetWorkstation),
            nameof(PharmacyQueueV1Controller.GetDisplaySnapshot)
        })
        {
            type.GetMethod(name)!.GetCustomAttribute<AllowAnonymousAttribute>().Should().NotBeNull($"{name} must be AllowAnonymous");
        }

        foreach (var name in new[]
        {
            nameof(PharmacyQueueV1Controller.CreateServicePoint),
            nameof(PharmacyQueueV1Controller.UpdateServicePoint),
            nameof(PharmacyQueueV1Controller.DeleteServicePoint),
            nameof(PharmacyQueueV1Controller.CreateWorkstation),
            nameof(PharmacyQueueV1Controller.UpdateWorkstation),
            nameof(PharmacyQueueV1Controller.DeleteWorkstation),
            nameof(PharmacyQueueV1Controller.UpdateWorkstationServicePoints)
        })
        {
            var auth = type.GetMethod(name)!.GetCustomAttribute<AuthorizeAttribute>();
            auth.Should().NotBeNull($"{name} must require ApotekConfigPolicies");
            auth!.Policy.Should().Be(ApotekConfigPolicies.PolicyName);
        }
    }

    [Fact]
    public async Task Intake_PassesWorkstationId_And_ReturnsJSendOk()
    {
        var resp = new PharmacyQueueIntakeResponse(
            "ANT1", 1, "A001", "SP-FAR-BPJS", "Antrean BPJS", "A", ApotekPhaseEnum.TAKEN, DateTime.Now, 0);
        _mediator.Setup(x => x.Send(It.IsAny<PharmacyQueueIntakeCmd>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(resp);

        var ok = await _sut.Intake(new PharmacyQueueIntakeRequest(WorkstationId: "KIOSK-01", RegId: "REG-1")) as OkObjectResult;

        ok.Should().NotBeNull();
        ok!.Value.Should().BeOfType<JSendOk>();
        _mediator.Verify(x => x.Send(
            It.Is<PharmacyQueueIntakeCmd>(c => c.WorkstationId == "KIOSK-01" && c.RegId == "REG-1"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CallingEndpoints_SendWorkstationCommands_And_ReturnJSendOk()
    {
        var rv = new byte[] { 1, 2, 3, 4 };
        var rvB64 = Convert.ToBase64String(rv);
        var callResp = new PharmacyWorkstationCallMutationResponse(
            "WS-OP-01", "Loket 1", "LYAPT", "ANT1", 1, "A001", "SP-FAR-BPJS",
            WorkstationClaimStateEnum.Called, true, 1, DateTime.Now, rv, true, "OK");

        _mediator.Setup(x => x.Send(It.IsAny<PharmacyQueueCallNextCmd>(), It.IsAny<CancellationToken>())).ReturnsAsync(callResp);
        _mediator.Setup(x => x.Send(It.IsAny<PharmacyQueueCallSerahWorkstationCmd>(), It.IsAny<CancellationToken>())).ReturnsAsync(callResp);
        _mediator.Setup(x => x.Send(It.IsAny<PharmacyQueueRecallWorkstationCmd>(), It.IsAny<CancellationToken>())).ReturnsAsync(callResp);
        _mediator.Setup(x => x.Send(It.IsAny<PharmacyQueueSkipWorkstationCmd>(), It.IsAny<CancellationToken>())).ReturnsAsync(callResp);
        _mediator.Setup(x => x.Send(It.IsAny<PharmacyQueueStartServiceWorkstationCmd>(), It.IsAny<CancellationToken>())).ReturnsAsync(callResp);
        _mediator.Setup(x => x.Send(It.IsAny<PharmacyQueueReleaseWorkstationCmd>(), It.IsAny<CancellationToken>())).ReturnsAsync(callResp);

        (await _sut.CallNext(new PharmacyQueueCallRequest("WS-OP-01"))).Should().BeOfType<OkObjectResult>();
        (await _sut.CallSerah(new PharmacyQueueCallRequest("WS-OP-01"))).Should().BeOfType<OkObjectResult>();
        (await _sut.Recall(new PharmacyQueueRecallRequest("WS-OP-01", rvB64))).Should().BeOfType<OkObjectResult>();
        (await _sut.Skip(new PharmacyQueueSkipRequest("WS-OP-01", "Tidak hadir", rvB64))).Should().BeOfType<OkObjectResult>();
        (await _sut.StartService(new PharmacyQueueStartServiceRequest("WS-OP-01", rvB64))).Should().BeOfType<OkObjectResult>();
        (await _sut.Release(new PharmacyQueueReleaseRequest("WS-OP-01", rvB64))).Should().BeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task GetWorkstation_And_GetDisplaySnapshot_DelegateToMediator()
    {
        var summary = new PharmacyWorkstationSummaryResponse("DISP-01", "LYAPT", "Apotek", WorkstationTypeEnum.Display, "TV 1", true);
        var cfg = new PharmacyWorkstationDeviceConfigResponse(null, true, 15000, "Lantai 1");
        var detail = new PharmacyWorkstationDetailResponse("WS-01", "LYAPT", "Apotek", WorkstationTypeEnum.Operator, "Loket 1", true, [], cfg, null);
        var snapshot = new PharmacyDisplaySnapshotResponse(summary, cfg, [], [], [], []);

        _mediator.Setup(x => x.Send(It.Is<GetWorkstationQry>(q => q.WorkstationId == "WS-01"), It.IsAny<CancellationToken>())).ReturnsAsync(detail);
        _mediator.Setup(x => x.Send(It.Is<GetPharmacyDisplaySnapshotQry>(q => q.WorkstationId == "DISP-01"), It.IsAny<CancellationToken>())).ReturnsAsync(snapshot);

        ((await _sut.GetWorkstation("WS-01")) as OkObjectResult)!.Value.Should().BeOfType<JSendOk>();
        ((await _sut.GetDisplaySnapshot("DISP-01")) as OkObjectResult)!.Value.Should().BeOfType<JSendOk>();
    }
}
