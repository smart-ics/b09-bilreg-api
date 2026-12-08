using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Bilreg.Api.Configurations;
using Bilreg.Api.Controllers.BedUsageContext.KamarOperasiFeature;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Infrastructure.BedUsageContext.KamarOperasiFeature;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nuna.Lib.ActionResultHelper;
using Xunit;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature;

public class PreOpClearanceControllerTest
{
    private readonly Mock<IMediator> _mediatorMock = new();
    private readonly PreOpClearanceController _sut;

    public PreOpClearanceControllerTest()
    {
        _sut = new PreOpClearanceController(_mediatorMock.Object);
    }

    [Fact]
    public void Controller_ShouldHaveRouteApiControllerAndAuthorizeAttributes()
    {
        var type = typeof(PreOpClearanceController);

        var routeAttr = type.GetCustomAttribute<RouteAttribute>(true);
        routeAttr.Should().NotBeNull();
        routeAttr!.Template.Should().Be("api/[controller]");

        type.GetCustomAttribute<ApiControllerAttribute>(true).Should().NotBeNull();
        type.GetCustomAttribute<AuthorizeAttribute>(true).Should().NotBeNull();
    }

    [Fact]
    public void Actions_ShouldHaveExpectedHttpMethodAndRouteAttributes()
    {
        var saveMethod = typeof(PreOpClearanceController).GetMethod(nameof(PreOpClearanceController.Save));
        saveMethod.Should().NotBeNull();
        var httpPostSaveAttr = saveMethod!.GetCustomAttribute<HttpPostAttribute>();
        httpPostSaveAttr.Should().NotBeNull();
        httpPostSaveAttr!.Template.Should().Be("Save");

        var emrSignOffMethod = typeof(PreOpClearanceController).GetMethod(nameof(PreOpClearanceController.EmrSignOff));
        emrSignOffMethod.Should().NotBeNull();
        var httpPostEmrAttr = emrSignOffMethod!.GetCustomAttribute<HttpPostAttribute>();
        httpPostEmrAttr.Should().NotBeNull();
        httpPostEmrAttr!.Template.Should().Be("EmrSignOff");

        var getMethod = typeof(PreOpClearanceController).GetMethod(nameof(PreOpClearanceController.Get));
        getMethod.Should().NotBeNull();
        var httpGetAttr = getMethod!.GetCustomAttribute<HttpGetAttribute>();
        httpGetAttr.Should().NotBeNull();
        httpGetAttr!.Template.Should().Be("Get");

        var pendingEmrMethod = typeof(PreOpClearanceController).GetMethod(nameof(PreOpClearanceController.PendingEmrSignOff));
        pendingEmrMethod.Should().NotBeNull();
        var httpGetPendingAttr = pendingEmrMethod!.GetCustomAttribute<HttpGetAttribute>();
        httpGetPendingAttr.Should().NotBeNull();
        httpGetPendingAttr!.Template.Should().Be("PendingEmrSignOff");

        var historyMethod = typeof(PreOpClearanceController).GetMethod(nameof(PreOpClearanceController.History));
        historyMethod.Should().NotBeNull();
        var httpGetHistoryAttr = historyMethod!.GetCustomAttribute<HttpGetAttribute>();
        httpGetHistoryAttr.Should().NotBeNull();
        httpGetHistoryAttr!.Template.Should().Be("History");
    }

    [Fact]
    public async Task Save_GivenValidCommand_WhenSuccess_Returns200OkWithJSendOk()
    {
        // ARRANGE
        var checklist = new List<ChecklistItemInput>
        {
            new(PreOpChecklistItemType.PatientIdentity, ChecklistItemStatusEnum.Verified, "Sesuai"),
            new(PreOpChecklistItemType.InformedConsent, ChecklistItemStatusEnum.Cleared, "Tertandatangani")
        };

        var cmd = new OkPreOpClearanceSaveCommand(
            OrderOpId: "ORD-001",
            UserId: "user-01",
            ChecklistItems: checklist,
            VerifikatorPpaId: "PPA-01",
            DokterPjId: "DOK-01",
            FinalStatus: "CLEARED");

        var expectedResponse = new OkPreOpClearanceSaveResponse(
            ClearanceId: "CLR-001",
            ScheduleOpId: "SCH-001",
            OrderOpId: "ORD-001",
            RegId: "REG-001",
            NoUrut: 1,
            ClearanceStatus: nameof(PreOpClearanceStatusEnum.Cleared),
            OpCaseState: nameof(OpCaseStateEnum.PreOpCleared),
            VerifikatorPpaId: "PPA-01",
            DokterPjId: "DOK-01",
            CompletedAt: new DateTime(2026, 11, 25, 8, 0, 0),
            DokterOverrideId: string.Empty,
            AlasanOverride: string.Empty,
            AlasanNotCleared: string.Empty,
            ChecklistItems:
            [
                new PreOpChecklistItemDto(PreOpChecklistItemType.PatientIdentity, ChecklistItemStatusEnum.Verified, "Sesuai"),
                new PreOpChecklistItemDto(PreOpChecklistItemType.InformedConsent, ChecklistItemStatusEnum.Cleared, "Tertandatangani")
            ]);

        _mediatorMock
            .Setup(x => x.Send(cmd, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResponse);

        // ACT
        var result = await _sut.Save(cmd, CancellationToken.None);

        // ASSERT
        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        okResult.StatusCode.Should().Be(StatusCodes.Status200OK);
        var jsend = okResult.Value.Should().BeOfType<JSendOk>().Subject;
        jsend.data.Should().Be(expectedResponse);

        _mediatorMock.Verify(x => x.Send(cmd, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Save_WhenUserClaimExists_OverridesUserIdWithClaim()
    {
        // ARRANGE
        const string claimUserId = "claim-preop-user";
        var user = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim("UserId", claimUserId)
        ], "TestAuth"));

        _sut.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = user }
        };

        var cmd = new OkPreOpClearanceSaveCommand(
            OrderOpId: "ORD-001",
            UserId: "client-user",
            ChecklistItems: [new(PreOpChecklistItemType.PatientIdentity, ChecklistItemStatusEnum.Pending)],
            VerifikatorPpaId: "PPA-01",
            DokterPjId: "DOK-01");

        OkPreOpClearanceSaveCommand? capturedCmd = null;
        var expectedResponse = new OkPreOpClearanceSaveResponse(
            ClearanceId: "CLR-001",
            ScheduleOpId: "SCH-001",
            OrderOpId: "ORD-001",
            RegId: "REG-001",
            NoUrut: 1,
            ClearanceStatus: nameof(PreOpClearanceStatusEnum.PendingClearance),
            OpCaseState: nameof(OpCaseStateEnum.Scheduled),
            VerifikatorPpaId: "PPA-01",
            DokterPjId: "DOK-01",
            CompletedAt: new DateTime(3000, 1, 1),
            DokterOverrideId: string.Empty,
            AlasanOverride: string.Empty,
            AlasanNotCleared: string.Empty,
            ChecklistItems: [new(PreOpChecklistItemType.PatientIdentity, ChecklistItemStatusEnum.Pending, string.Empty)]);

        _mediatorMock
            .Setup(x => x.Send(It.IsAny<OkPreOpClearanceSaveCommand>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<OkPreOpClearanceSaveResponse>, CancellationToken>((req, _) =>
                capturedCmd = req as OkPreOpClearanceSaveCommand)
            .ReturnsAsync(expectedResponse);

        // ACT
        var result = await _sut.Save(cmd, CancellationToken.None);

        // ASSERT
        result.Should().BeOfType<OkObjectResult>();
        capturedCmd.Should().NotBeNull();
        capturedCmd!.UserId.Should().Be(claimUserId);
    }

    [Fact]
    public async Task Save_WhenPreOpChecklistIncompleteExceptionThrown_ThrowsPreOpChecklistIncompleteException()
    {
        // ARRANGE
        const string errorMessage = "Checklist Pre-Operative belum lengkap atau terdapat item FAILED.";
        var cmd = new OkPreOpClearanceSaveCommand(
            OrderOpId: "ORD-001",
            UserId: "user-01",
            ChecklistItems: [new(PreOpChecklistItemType.PatientIdentity, ChecklistItemStatusEnum.Failed, "Tidak cocok")],
            VerifikatorPpaId: "PPA-01",
            DokterPjId: "DOK-01",
            FinalStatus: "CLEARED");

        _mediatorMock
            .Setup(x => x.Send(It.IsAny<OkPreOpClearanceSaveCommand>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PreOpChecklistIncompleteException(errorMessage));

        // ACT
        var act = () => _sut.Save(cmd, CancellationToken.None);

        // ASSERT
        await act.Should().ThrowAsync<PreOpChecklistIncompleteException>()
            .WithMessage(errorMessage);
    }

    [Fact]
    public async Task Get_GivenOrderOpIdAndScheduleOpId_WhenSuccess_Returns200OkWithJSendOk()
    {
        // ARRANGE
        const string orderOpId = "ORD-001";
        const string scheduleOpId = "SCH-001";

        var expectedResponse = new OkPreOpClearanceGetResponse(
            ClearanceId: "CLR-001",
            ScheduleOpId: scheduleOpId,
            OrderOpId: orderOpId,
            RegId: "REG-001",
            NoUrut: 1,
            ClearanceStatus: nameof(PreOpClearanceStatusEnum.Cleared),
            VerifikatorPpaId: "PPA-01",
            DokterPjId: "DOK-01",
            CompletedAt: new DateTime(2026, 11, 25, 8, 0, 0),
            DokterOverrideId: string.Empty,
            AlasanOverride: string.Empty,
            AlasanNotCleared: string.Empty,
            ChecklistItems:
            [
                new PreOpChecklistItemDto(PreOpChecklistItemType.PatientIdentity, ChecklistItemStatusEnum.Verified, "OK")
            ]);

        _mediatorMock
            .Setup(x => x.Send(
                It.Is<OkPreOpClearanceGetQuery>(q => q.OrderOpId == orderOpId && q.ScheduleOpId == scheduleOpId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResponse);

        // ACT
        var result = await _sut.Get(orderOpId, scheduleOpId, CancellationToken.None);

        // ASSERT
        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        okResult.StatusCode.Should().Be(StatusCodes.Status200OK);
        var jsend = okResult.Value.Should().BeOfType<JSendOk>().Subject;
        jsend.data.Should().Be(expectedResponse);

        _mediatorMock.Verify(x => x.Send(
            It.Is<OkPreOpClearanceGetQuery>(q => q.OrderOpId == orderOpId && q.ScheduleOpId == scheduleOpId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task EmrSignOff_GivenValidCommand_WhenSuccess_Returns200OkWithJSendOk()
    {
        // ARRANGE
        var cmd = new OkPreOpClearanceEmrSignOffCommand(
            ClearanceId: "CLR-001",
            OrderOpId: "ORD-001",
            DokterId: "DOK-01",
            EmrClinicalReason: "Pasien telah dievaluasi klinis dan layak operasi CITO.");

        var expectedResponse = new OkPreOpClearanceEmrSignOffResponse(
            ClearanceId: "CLR-001",
            ScheduleOpId: "SCH-001",
            OrderOpId: "ORD-001",
            RegId: "REG-001",
            NoUrut: 1,
            ClearanceStatus: "EMERGENCY_OVERRIDDEN",
            DokterOverrideId: "DOK-01",
            OverrideRecordedByUserId: "perawat-01",
            AlasanOverride: "CITO trauma abdomen",
            StatusSignOffOverrideEmr: "VERIFIED_BY_DOCTOR",
            EmrClinicalReason: cmd.EmrClinicalReason,
            EmrSignOffAt: new DateTime(2026, 12, 8, 10, 30, 0));

        _mediatorMock
            .Setup(x => x.Send(cmd, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResponse);

        // ACT
        var result = await _sut.EmrSignOff(cmd, CancellationToken.None);

        // ASSERT
        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        okResult.StatusCode.Should().Be(StatusCodes.Status200OK);
        var jsend = okResult.Value.Should().BeOfType<JSendOk>().Subject;
        jsend.data.Should().Be(expectedResponse);
        _mediatorMock.Verify(x => x.Send(cmd, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("DOK-01")]
    public async Task PendingEmrSignOff_GivenOptionalDokterOverrideId_Returns200OkWithJSendOk(string? dokterOverrideId)
    {
        // ARRANGE
        IEnumerable<OkPreOpClearancePendingEmrItemResponse> expectedResponse =
        [
            new OkPreOpClearancePendingEmrItemResponse(
                ClearanceId: "CLR-001",
                ScheduleOpId: "SCH-001",
                OrderOpId: "ORD-001",
                RegId: "REG-001",
                NoUrut: 1,
                ClearanceStatus: "EMERGENCY_OVERRIDDEN",
                DokterOverrideId: dokterOverrideId ?? "DOK-01",
                OverrideRecordedByUserId: "perawat-01",
                AlasanOverride: "CITO trauma abdomen",
                StatusSignOffOverrideEmr: "PENDING_EMR_SIGNOFF",
                CompletedAt: new DateTime(2026, 12, 8, 9, 0, 0))
        ];

        _mediatorMock
            .Setup(x => x.Send(
                It.Is<OkPreOpClearanceListPendingEmrQuery>(q => q.DokterOverrideId == dokterOverrideId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResponse);

        // ACT
        var result = await _sut.PendingEmrSignOff(dokterOverrideId, CancellationToken.None);

        // ASSERT
        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        okResult.StatusCode.Should().Be(StatusCodes.Status200OK);
        var jsend = okResult.Value.Should().BeOfType<JSendOk>().Subject;
        jsend.data.Should().Be(expectedResponse);
        _mediatorMock.Verify(x => x.Send(
            It.Is<OkPreOpClearanceListPendingEmrQuery>(q => q.DokterOverrideId == dokterOverrideId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task History_GivenScheduleOpId_Returns200OkWithJSendOk()
    {
        // ARRANGE
        const string scheduleOpId = "SCH-001";
        IEnumerable<OkPreOpClearanceGetResponse> expectedResponse =
        [
            new OkPreOpClearanceGetResponse(
                ClearanceId: "CLR-001",
                ScheduleOpId: scheduleOpId,
                OrderOpId: "ORD-001",
                RegId: "REG-001",
                NoUrut: 1,
                ClearanceStatus: "NOT_CLEARED",
                VerifikatorPpaId: "PPA-01",
                DokterPjId: "DOK-01",
                CompletedAt: new DateTime(2026, 12, 8, 8, 0, 0),
                DokterOverrideId: string.Empty,
                AlasanOverride: string.Empty,
                AlasanNotCleared: "Puasa belum terpenuhi",
                ChecklistItems: [new PreOpChecklistItemDto(PreOpChecklistItemType.PatientIdentity, ChecklistItemStatusEnum.Failed, "Belum sesuai")]),
            new OkPreOpClearanceGetResponse(
                ClearanceId: "CLR-002",
                ScheduleOpId: scheduleOpId,
                OrderOpId: "ORD-001",
                RegId: "REG-001",
                NoUrut: 2,
                ClearanceStatus: "CLEARED",
                VerifikatorPpaId: "PPA-01",
                DokterPjId: "DOK-01",
                CompletedAt: new DateTime(2026, 12, 8, 12, 0, 0),
                DokterOverrideId: string.Empty,
                AlasanOverride: string.Empty,
                AlasanNotCleared: string.Empty,
                ChecklistItems: [new PreOpChecklistItemDto(PreOpChecklistItemType.PatientIdentity, ChecklistItemStatusEnum.Verified, "Sudah sesuai")])
        ];

        _mediatorMock
            .Setup(x => x.Send(
                It.Is<OkPreOpClearanceListHistoryQuery>(q => q.ScheduleOpId == scheduleOpId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResponse);

        // ACT
        var result = await _sut.History(scheduleOpId, CancellationToken.None);

        // ASSERT
        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        okResult.StatusCode.Should().Be(StatusCodes.Status200OK);
        var jsend = okResult.Value.Should().BeOfType<JSendOk>().Subject;
        jsend.data.Should().Be(expectedResponse);
        _mediatorMock.Verify(x => x.Send(
            It.Is<OkPreOpClearanceListHistoryQuery>(q => q.ScheduleOpId == scheduleOpId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task EmrSignOff_WhenMediatorThrowsException_BubblesUpWithoutCatching()
    {
        var cmd = new OkPreOpClearanceEmrSignOffCommand(ClearanceId: "CLR-001", DokterId: "DOK-01", EmrClinicalReason: "Valid clinical reason");

        _mediatorMock.Setup(x => x.Send(cmd, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new UnauthorizedAccessException("Dokter tidak berwenang."));
        await FluentActions.Invoking(() => _sut.EmrSignOff(cmd, CancellationToken.None))
            .Should().ThrowAsync<UnauthorizedAccessException>();

        _mediatorMock.Setup(x => x.Send(cmd, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Clearance sudah VerifiedByDoctor."));
        await FluentActions.Invoking(() => _sut.EmrSignOff(cmd, CancellationToken.None))
            .Should().ThrowAsync<InvalidOperationException>();

        _mediatorMock.Setup(x => x.Send(cmd, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeyNotFoundException("Clearance tidak ditemukan."));
        await FluentActions.Invoking(() => _sut.EmrSignOff(cmd, CancellationToken.None))
            .Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task History_WhenArgumentExceptionThrown_BubblesUpWithoutCatching()
    {
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<OkPreOpClearanceListHistoryQuery>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ArgumentException("ScheduleOpId wajib diisi."));

        var act = () => _sut.History(string.Empty, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task ErrorHandlerMiddleware_WhenUnauthorizedAccessExceptionWithAuthenticatedUser_Returns403Forbidden4FieldEnvelope()
    {
        // ARRANGE
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("UserId", "user-01")], "TestAuth"))
        };
        context.Request.Path = "/api/PreOpClearance/EmrSignOff";
        context.Response.Body = new MemoryStream();

        const string errorMessage = "Dokter override tidak berwenang pada jadwal ini.";
        RequestDelegate next = _ => throw new UnauthorizedAccessException(errorMessage);
        var middleware = new ErrorHandlerMiddleware(next, NullLogger<ErrorHandlerMiddleware>.Instance);

        // ACT
        await middleware.Invoke(context);

        // ASSERT
        AssertKmo4FieldErrorEnvelope(context, HttpStatusCode.Forbidden, "AQ_FORBIDDEN", errorMessage);
    }

    [Fact]
    public async Task ErrorHandlerMiddleware_WhenInvalidOperationException_Returns400BadRequest4FieldEnvelope()
    {
        // ARRANGE
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/PreOpClearance/EmrSignOff";
        context.Response.Body = new MemoryStream();

        const string errorMessage = "Jadwal operasi masih berstatus DRAFT.";
        RequestDelegate next = _ => throw new InvalidOperationException(errorMessage);
        var middleware = new ErrorHandlerMiddleware(next, NullLogger<ErrorHandlerMiddleware>.Instance);

        // ACT
        await middleware.Invoke(context);

        // ASSERT
        AssertKmo4FieldErrorEnvelope(context, HttpStatusCode.BadRequest, "AQ_OPERATION_NOT_ALLOWED", errorMessage);
    }

    [Fact]
    public async Task ErrorHandlerMiddleware_WhenPreOpChecklistIncompleteException_Returns422UnprocessableEntity4FieldEnvelope()
    {
        // ARRANGE
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/PreOpClearance/Save";
        context.Response.Body = new MemoryStream();

        const string errorMessage = "Checklist Pre-Operative belum lengkap atau terdapat item FAILED.";
        RequestDelegate next = _ => throw new PreOpChecklistIncompleteException(errorMessage);
        var middleware = new ErrorHandlerMiddleware(next, NullLogger<ErrorHandlerMiddleware>.Instance);

        // ACT
        await middleware.Invoke(context);

        // ASSERT
        AssertKmo4FieldErrorEnvelope(context, HttpStatusCode.UnprocessableEntity, "KMO_PREOP_CHECKLIST_INCOMPLETE", errorMessage);
    }

    [Fact]
    public async Task ErrorHandlerMiddleware_WhenArgumentException_Returns400BadRequest4FieldEnvelope()
    {
        // ARRANGE
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/PreOpClearance/History";
        context.Response.Body = new MemoryStream();

        const string errorMessage = "ScheduleOpId wajib diisi.";
        RequestDelegate next = _ => throw new ArgumentException(errorMessage);
        var middleware = new ErrorHandlerMiddleware(next, NullLogger<ErrorHandlerMiddleware>.Instance);

        // ACT
        await middleware.Invoke(context);

        // ASSERT
        AssertKmo4FieldErrorEnvelope(context, HttpStatusCode.BadRequest, "AQ_INVALID_REQUEST", errorMessage);
    }

    [Fact]
    public async Task ErrorHandlerMiddleware_WhenKeyNotFoundException_Returns404NotFound4FieldEnvelope()
    {
        // ARRANGE
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/PreOpClearance/EmrSignOff";
        context.Response.Body = new MemoryStream();

        const string errorMessage = "Record Pre-Op Clearance tidak ditemukan.";
        RequestDelegate next = _ => throw new KeyNotFoundException(errorMessage);
        var middleware = new ErrorHandlerMiddleware(next, NullLogger<ErrorHandlerMiddleware>.Instance);

        // ACT
        await middleware.Invoke(context);

        // ASSERT
        AssertKmo4FieldErrorEnvelope(context, HttpStatusCode.NotFound, "AQ_RESOURCE_NOT_FOUND", errorMessage);
    }

    private static void AssertKmo4FieldErrorEnvelope(
        HttpContext context,
        HttpStatusCode expectedStatusCode,
        string expectedCode,
        string expectedMessage)
    {
        context.Response.StatusCode.Should().Be((int)expectedStatusCode);
        context.Response.Body.Seek(0, SeekOrigin.Begin);
        using var reader = new StreamReader(context.Response.Body);
        var body = reader.ReadToEnd();
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;

        root.GetProperty("status").GetString().Should().Be("fail");
        root.GetProperty("code").GetString().Should().Be(expectedCode);
        root.GetProperty("message").GetString().Should().Be(expectedMessage);
        root.GetProperty("data").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public void DependencyInjection_WhenAddInfrastructureCalled_RegistersPreOpClearanceAndStartOpServicesAsScoped()
    {
        // ARRANGE
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:ServerName"] = "localhost",
                ["Database:DbName"] = "test"
            })
            .Build();

        // ACT
        services.AddInfrastructure(configuration);

        // ASSERT
        services.Should().Contain(d =>
            d.ServiceType == typeof(IPreOpClearanceDal) &&
            d.ImplementationType == typeof(PreOpClearanceDal) &&
            d.Lifetime == ServiceLifetime.Scoped);

        services.Should().Contain(d =>
            d.ServiceType == typeof(IPreOpClearanceChecklistDal) &&
            d.ImplementationType == typeof(PreOpClearanceChecklistDal) &&
            d.Lifetime == ServiceLifetime.Scoped);

        services.Should().Contain(d =>
            d.ServiceType == typeof(IPreOpClearanceRepo) &&
            d.ImplementationType == typeof(PreOpClearanceRepo) &&
            d.Lifetime == ServiceLifetime.Scoped);

        services.Should().Contain(d =>
            d.ServiceType == typeof(IEmrPreOpSignOffTaskService) &&
            d.ImplementationType == typeof(EmrPreOpSignOffTaskService) &&
            d.Lifetime == ServiceLifetime.Scoped);

        services.Should().Contain(d =>
            d.ServiceType == typeof(IStartOpDal) &&
            d.Lifetime == ServiceLifetime.Scoped);

        services.Should().Contain(d =>
            d.ServiceType == typeof(IStartOpRepo) &&
            d.Lifetime == ServiceLifetime.Scoped);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var sp = scope.ServiceProvider;

        sp.GetRequiredService<IPreOpClearanceDal>().Should().BeOfType<PreOpClearanceDal>();
        sp.GetRequiredService<IPreOpClearanceChecklistDal>().Should().BeOfType<PreOpClearanceChecklistDal>();
        sp.GetRequiredService<IPreOpClearanceRepo>().Should().BeOfType<PreOpClearanceRepo>();
        sp.GetRequiredService<IEmrPreOpSignOffTaskService>().Should().BeOfType<EmrPreOpSignOffTaskService>();
        sp.GetRequiredService<IStartOpDal>().Should().BeOfType<StartOpDal>();
        sp.GetRequiredService<IStartOpRepo>().Should().BeOfType<StartOpRepo>();
    }

    [Fact]
    public void DependencyInjection_WhenAddApplicationCalled_RegistersPublishTrackerOnPreOpClearedEvHandler()
    {
        // ARRANGE
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();

        // ACT
        services.AddApplication(configuration);

        // ASSERT
        services.Should().Contain(d =>
            d.ServiceType == typeof(INotificationHandler<OkPreOpClearedEvent>) &&
            d.ImplementationType == typeof(PublishTrackerOnPreOpClearedEvHandler));

        services.Should().Contain(d =>
            d.ServiceType == typeof(INotificationHandler<OkPreOpEmergencyOverriddenEvent>) &&
            d.ImplementationType == typeof(NotifyEmrOnPreOpOverrideEvHandler));
    }
}
