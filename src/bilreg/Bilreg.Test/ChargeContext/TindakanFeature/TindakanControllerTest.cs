using System.Net;
using System.Security.Claims;
using Bilreg.Api.Controllers.ChargeContext;
using Bilreg.Application.ChargeContext.TindakanFeature.UseCases;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Bilreg.Domain.PaymentContext.TataRekeningFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Nuna.Lib.ActionResultHelper;
using Xunit;

namespace Bilreg.Test.ChargeContext.TindakanFeature;

public class TindakanControllerTest
{
    private readonly Mock<IMediator> _mediatorMock = new();
    private readonly TindakanController _sut;

    public TindakanControllerTest()
    {
        _sut = new TindakanController(_mediatorMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };
    }

    [Fact]
    public async Task Create_DelegatesToTdkCreateTindakanCmd_ReturnsOk()
    {
        // Arrange
        var ppaList = new List<TdkCreateTindakanPpaCmd> { new("KOMP01", "PPA01") };
        var cmd = new TdkCreateTindakanCmd("REG001", "LAY01", "NT001", "user1", ppaList, "BED001", 3);
        var expectedResponse = new TindakanCreateRespose("TDK001");

        TdkCreateTindakanCmd? capturedCmd = null;
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<TdkCreateTindakanCmd>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<TindakanCreateRespose>, CancellationToken>((c, _) => capturedCmd = (TdkCreateTindakanCmd)c)
            .ReturnsAsync(expectedResponse);

        // Act
        var result = await _sut.Create(cmd);

        // Assert
        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        var jsend = okResult.Value.Should().BeOfType<JSendOk>().Subject;
        jsend.data.Should().Be(expectedResponse);

        capturedCmd.Should().NotBeNull();
        capturedCmd!.RegId.Should().Be("REG001");
        capturedCmd.LayananId.Should().Be("LAY01");
        capturedCmd.NilaiTarifId.Should().Be("NT001");
        capturedCmd.UserId.Should().Be("user1");
        capturedCmd.PakaiBedId.Should().Be("BED001");
        capturedCmd.Qty.Should().Be(3);
        capturedCmd.ListPpa.Should().HaveCount(1);
    }

    [Fact]
    public async Task Create_WhenCalledWithIsDiskonDokter_SendsCommandToMediatorAndReturnsOk()
    {
        // Arrange
        var cmd = new TdkCreateTindakanCmd("REG-01", "LYN-01", "NT-01", "USER-01", [], Qty: 2, IsDiskonDokter: true);
        var expectedResponse = new TindakanCreateRespose("TDK-12346");
        _mediatorMock.Setup(x => x.Send(cmd, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResponse);

        // Act
        var result = await _sut.Create(cmd);

        // Assert
        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        var jsend = okResult.Value.Should().BeOfType<JSendOk>().Subject;
        jsend.data.Should().Be(expectedResponse);
    }

    [Fact]
    public async Task SaveTindakan_DelegatesToTdkSaveTindakanCmd_ReturnsOk()
    {
        // Arrange
        var ppaList = new List<TdkSaveTindakanPpaCmd> { new("KOMP01", "PPA01") };
        var cmd = new TdkSaveTindakanCmd("TDK001", "REG001", "LAY01", "NT001", "user1", ppaList, "BED001", 2);
        var expectedResponse = new TdkSaveTindakanRespose("TDK001");

        TdkSaveTindakanCmd? capturedCmd = null;
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<TdkSaveTindakanCmd>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<TdkSaveTindakanRespose>, CancellationToken>((c, _) => capturedCmd = (TdkSaveTindakanCmd)c)
            .ReturnsAsync(expectedResponse);

        // Act
        var result = await _sut.SaveTindakan(cmd);

        // Assert
        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        var jsend = okResult.Value.Should().BeOfType<JSendOk>().Subject;
        jsend.data.Should().Be(expectedResponse);

        capturedCmd.Should().NotBeNull();
        capturedCmd!.TindakanId.Should().Be("TDK001");
        capturedCmd.PakaiBedId.Should().Be("BED001");
        capturedCmd.Qty.Should().Be(2);
    }

    [Fact]
    public async Task UpdatePetugas_DelegatesToTdkUpdatePetugasCmd_ReturnsOk()
    {
        // Arrange
        var req = new TindakanUpdatePetugasRequest("TDK001", "DOC01", "admin");
        var expectedResponse = new TdkUpdatePetugasResponse("TDK001", "DOC01", "dr. Budi");

        TdkUpdatePetugasCmd? capturedCmd = null;
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<TdkUpdatePetugasCmd>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<TdkUpdatePetugasResponse>, CancellationToken>((c, _) => capturedCmd = (TdkUpdatePetugasCmd)c)
            .ReturnsAsync(expectedResponse);

        // Act
        var result = await _sut.UpdatePetugas(req);

        // Assert
        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        var jsend = okResult.Value.Should().BeOfType<JSendOk>().Subject;
        jsend.data.Should().Be(expectedResponse);

        capturedCmd.Should().NotBeNull();
        capturedCmd!.TindakanId.Should().Be("TDK001");
        capturedCmd.PpaId.Should().Be("DOC01");
        capturedCmd.UserId.Should().Be("admin");
    }

    [Fact]
    public async Task GetTindakan_DelegatesToTindakanGetQuery_ReturnsOk()
    {
        // Arrange
        var response = new TindakanGetResponse(
            "TDK001",
            new DateTime(2026, 10, 20, 10, 0, 0),
            "ORD01",
            new RegReff("REG001", "PAS001", "Pasien A"),
            new LayananReff("LAY01", "Layanan A"),
            new KelasReff("KL01", "Kelas 1"),
            new TipeTarifReff("TT01", "Umum"),
            new TarifReff("TRF01", "Tarif Tindakan"),
            3,
            150000m,
            false,
            AuditTrailType.Default,
            new List<TindakanGetKomponenResponse>(),
            "BED001");

        TindakanGetQuery? capturedQuery = null;
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<TindakanGetQuery>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<TindakanGetResponse>, CancellationToken>((q, _) => capturedQuery = (TindakanGetQuery)q)
            .ReturnsAsync(response);

        // Act
        var result = await _sut.Get("TDK001");

        // Assert
        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        var jsend = okResult.Value.Should().BeOfType<JSendOk>().Subject;
        jsend.data.Should().Be(response);

        capturedQuery.Should().NotBeNull();
        capturedQuery!.TindakanId.Should().Be("TDK001");
    }

    [Fact]
    public async Task ListTdkJual_DelegatesToTdkListTindakanJualQuery_ReturnsOk()
    {
        // Arrange
        var response = new List<TdkListTindakanJualResponse>
        {
            new(
                "TDK001",
                "2026-10-20 10:00:00",
                new RegReff("REG001", "PAS001", "Pasien A"),
                new LayananReff("LAY01", "Layanan A"),
                new TdkListTdkJualDesc("TRF01", "Tarif Tindakan", "TARIF"),
                150000m,
                3,
                "BED001")
        };

        TdkListTindakanJualQuery? capturedQuery = null;
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<TdkListTindakanJualQuery>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<IEnumerable<TdkListTindakanJualResponse>>, CancellationToken>((q, _) => capturedQuery = (TdkListTindakanJualQuery)q)
            .ReturnsAsync(response);

        // Act
        var result = await _sut.ListTdkJual("REG001");

        // Assert
        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        var jsend = okResult.Value.Should().BeOfType<JSendOk>().Subject;
        jsend.data.Should().Be(response);

        capturedQuery.Should().NotBeNull();
        capturedQuery!.RegId.Should().Be("REG001");
    }

    [Fact]
    public async Task Batal_WhenSuccessful_DelegatesToTindakanVoidCmd_ReturnsOk()
    {
        // Arrange
        var httpContext = new DefaultHttpContext();
        httpContext.Connection.RemoteIpAddress = IPAddress.Parse("127.0.0.1");
        httpContext.Request.Headers.UserAgent = "TestAgent/1.0";
        _sut.ControllerContext = new ControllerContext { HttpContext = httpContext };

        var req = new TindakanVoidRequest("TDK001", "user1", "Salah input pasien");

        TindakanVoidCmd? capturedCmd = null;
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<TindakanVoidCmd>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest, CancellationToken>((c, _) => capturedCmd = (TindakanVoidCmd)c)
            .Returns(Task.CompletedTask);

        // Act
        var result = await _sut.Batal(req);

        // Assert
        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        var jsend = okResult.Value.Should().BeOfType<JSendOk>().Subject;
        jsend.data.Should().Be("Done");

        capturedCmd.Should().NotBeNull();
        capturedCmd!.TindakanId.Should().Be("TDK001");
        capturedCmd.UserId.Should().Be("user1");
        capturedCmd.VoidReason.Should().Be("Salah input pasien");
    }

    [Fact]
    public async Task Batal_WhenBillingLockedOrClosed_CatchesInvalidOperationException_Returns422UnprocessableEntity()
    {
        // Arrange
        var req = new TindakanVoidRequest("TDK001", "user1", "Salah input pasien");
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<TindakanVoidCmd>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Tagihan tidak dapat dihapus. Billing sudah lunas"));

        // Act
        var result = await _sut.Batal(req);

        // Assert
        var objResult = result.Should().BeOfType<ObjectResult>().Subject;
        objResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);

        var jsend = objResult.Value.Should().BeOfType<JSend>().Subject;
        jsend.code.Should().Be("422");
        jsend.status.Should().Be("FAIL");
        jsend.data.ToString().Should().Contain("Billing sudah lunas");
    }

    [Fact]
    public async Task CreateByOrder_DelegatesToTdkCreateTindakanByOrderReq_ReturnsOk()
    {
        // Arrange
        var req = new TdkCreateTindakanByOrderReq("REG001", "LAY01", ["ORD01", "ORD02"], "user1");
        var expectedResponse = new TdkCreateTindakanByOrderResponse(["TDK01", "TDK02"]);

        TdkCreateTindakanByOrderReq? captured = null;
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<TdkCreateTindakanByOrderReq>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<TdkCreateTindakanByOrderResponse>, CancellationToken>((c, _) => captured = (TdkCreateTindakanByOrderReq)c)
            .ReturnsAsync(expectedResponse);

        // Act
        var result = await _sut.CreateByOrder(req);

        // Assert
        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        var jsend = okResult.Value.Should().BeOfType<JSendOk>().Subject;
        jsend.data.Should().Be(expectedResponse);

        captured.Should().NotBeNull();
        captured!.RegId.Should().Be("REG001");
        captured.LayananId.Should().Be("LAY01");
        captured.ListOrderTdkId.Should().ContainInOrder("ORD01", "ORD02");
    }

    [Fact]
    public async Task CreateByOrder_WhenUserIdEmptyAndPegIdClaimPresent_UsesPegIdOverNameIdentifierAndIdentityName()
    {
        // Arrange
        _sut.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim("pegId", "PEG01"),
                    new Claim(ClaimTypes.NameIdentifier, "ID_PANJANG_SEKALI"),
                    new Claim(ClaimTypes.Name, "User Panjang")
                ], "TestAuth"))
            }
        };

        var req = new TdkCreateTindakanByOrderReq("REG001", "LAY01", ["ORD01"], "");
        TdkCreateTindakanByOrderReq? captured = null;
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<TdkCreateTindakanByOrderReq>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<TdkCreateTindakanByOrderResponse>, CancellationToken>((c, _) => captured = (TdkCreateTindakanByOrderReq)c)
            .ReturnsAsync(new TdkCreateTindakanByOrderResponse(["TDK01"]));

        // Act
        await _sut.CreateByOrder(req);

        // Assert
        captured.Should().NotBeNull();
        captured!.UserId.Should().Be("PEG01");
    }

    [Fact]
    public async Task CreateByOrder_WhenUserIdEmptyAndNoPegId_UsesNameIdentifier()
    {
        // Arrange
        _sut.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, "NAMEID01"),
                    new Claim(ClaimTypes.Name, "User Name")
                ], "TestAuth"))
            }
        };

        var req = new TdkCreateTindakanByOrderReq("REG001", "LAY01", ["ORD01"], " ");
        TdkCreateTindakanByOrderReq? captured = null;
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<TdkCreateTindakanByOrderReq>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<TdkCreateTindakanByOrderResponse>, CancellationToken>((c, _) => captured = (TdkCreateTindakanByOrderReq)c)
            .ReturnsAsync(new TdkCreateTindakanByOrderResponse(["TDK01"]));

        // Act
        await _sut.CreateByOrder(req);

        // Assert
        captured.Should().NotBeNull();
        captured!.UserId.Should().Be("NAMEID01");
    }

    [Fact]
    public async Task CreateByOrder_WhenUserIdEmptyAndOnlyIdentityName_UsesIdentityName()
    {
        // Arrange
        _sut.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.Name, "USER01")
                ], "TestAuth"))
            }
        };

        var req = new TdkCreateTindakanByOrderReq("REG001", "LAY01", ["ORD01"], "");
        TdkCreateTindakanByOrderReq? captured = null;
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<TdkCreateTindakanByOrderReq>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<TdkCreateTindakanByOrderResponse>, CancellationToken>((c, _) => captured = (TdkCreateTindakanByOrderReq)c)
            .ReturnsAsync(new TdkCreateTindakanByOrderResponse(["TDK01"]));

        // Act
        await _sut.CreateByOrder(req);

        // Assert
        captured.Should().NotBeNull();
        captured!.UserId.Should().Be("USER01");
    }

    [Fact]
    public async Task CreateByOrder_WhenUserIdEmptyAndNoClaims_FallsBackToAdmin()
    {
        // Arrange
        var req = new TdkCreateTindakanByOrderReq("REG001", "LAY01", ["ORD01"], "");
        TdkCreateTindakanByOrderReq? captured = null;
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<TdkCreateTindakanByOrderReq>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<TdkCreateTindakanByOrderResponse>, CancellationToken>((c, _) => captured = (TdkCreateTindakanByOrderReq)c)
            .ReturnsAsync(new TdkCreateTindakanByOrderResponse(["TDK01"]));

        // Act
        await _sut.CreateByOrder(req);

        // Assert
        captured.Should().NotBeNull();
        captured!.UserId.Should().Be("admin");
    }

    [Fact]
    public async Task SyncOrderFromEmr_DelegatesToOrderTdkSyncFromEmrCmd_ReturnsOk()
    {
        // Arrange
        var cmd = new OrderTdkSyncFromEmrCmd("CH01", "CO01", "KP01", "REG01", "LAY01", "DOC01", "user1", "Order notes", []);
        var expectedResponse = new OrderTdkSyncFromEmrResponse(1, 0, 0, 0, ["ORD01"]);

        _mediatorMock
            .Setup(x => x.Send(It.IsAny<OrderTdkSyncFromEmrCmd>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResponse);

        // Act
        var result = await _sut.SyncOrderFromEmr(cmd);

        // Assert
        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        var jsend = okResult.Value.Should().BeOfType<JSendOk>().Subject;
        jsend.data.Should().Be(expectedResponse);
    }

    [Fact]
    public async Task CancelOrderByEmr_DelegatesToOrderTdkCancelByEmrCmd_ReturnsOk()
    {
        // Arrange
        var cmd = new OrderTdkCancelByEmrCmd("CO01", "KP01", "user1");
        var expectedResponse = new OrderTdkCancelByEmrResponse(1, 0, ["ORD01"]);

        _mediatorMock
            .Setup(x => x.Send(It.IsAny<OrderTdkCancelByEmrCmd>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResponse);

        // Act
        var result = await _sut.CancelOrderByEmr(cmd);

        // Assert
        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        var jsend = okResult.Value.Should().BeOfType<JSendOk>().Subject;
        jsend.data.Should().Be(expectedResponse);
    }

    [Fact]
    public async Task ListOrder_DelegatesToOrderTdkListQuery_ReturnsOk()
    {
        // Arrange
        var listResponse = new List<OrderTdkListResponse>
        {
            new("ORD01", "2026-10-16 10:00:00", "CH01", "CO01", "KP01", 1, "DOC01", "dr. Budi", "LAY01", "Poli Umum", "TRF01", "Tindakan A", 1, "Ket", 0, "Ordered", "", "NT01")
        };

        _mediatorMock
            .Setup(x => x.Send(It.Is<OrderTdkListQuery>(q => q.RegId == "REG001" && q.LayananId == "LAY01"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(listResponse);

        // Act
        var result = await _sut.ListOrder("REG001", "LAY01");

        // Assert
        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        var jsend = okResult.Value.Should().BeOfType<JSendOk>().Subject;
        jsend.data.Should().Be(listResponse);
    }

    [Fact]
    public async Task CancelOrder_DelegatesToOrderTdkCancelCmd_ReturnsOk()
    {
        // Arrange
        var req = new OrderTdkCancelRequest("ORD01", "user1");

        _mediatorMock
            .Setup(x => x.Send(It.Is<OrderTdkCancelCmd>(c => c.OrderTdkId == "ORD01" && c.UserId == "user1"), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _sut.CancelOrder(req);

        // Assert
        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        var jsend = okResult.Value.Should().BeOfType<JSendOk>().Subject;
        jsend.data.Should().Be("Done");
    }

    [Fact]
    public async Task Batal_WhenBillingLockViolationException_CatchesAsInvalidOperationException_Returns422UnprocessableEntity()
    {
        // Arrange
        var req = new TindakanVoidRequest("TDK001", "user1", "Salah input pasien");
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<TindakanVoidCmd>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new BillingLockViolationException("REG01", TataRekeningStatusEnum.Finalized));

        // Act
        var result = await _sut.Batal(req);

        // Assert
        var objResult = result.Should().BeOfType<ObjectResult>().Subject;
        objResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);

        var jsend = objResult.Value.Should().BeOfType<JSend>().Subject;
        jsend.code.Should().Be("422");
        jsend.status.Should().Be("FAIL");
        jsend.data.ToString().Should().Contain("Finalized");
    }
}
