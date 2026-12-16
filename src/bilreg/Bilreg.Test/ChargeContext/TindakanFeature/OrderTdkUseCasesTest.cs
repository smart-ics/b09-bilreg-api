using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Bilreg.Application.AdmisiContext.JaminanFeature.JaminanAgg;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.AdmisiContext.PpaFeature;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.ChargeContext.TarifFeature;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.ChargeContext.TindakanFeature.UseCases;
using Bilreg.Application.Shared.BillingLockFeature;
using Bilreg.Application.Shared.EmrOrderImpleFeature;
using Bilreg.Domain.AdmisiContext.JaminanFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.AdmisiContext.RujukanFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.ChargeContext.TindakanFeature;

public class OrderTdkUseCasesTest
{
    private readonly Mock<IRegRepo> _regRepoMock = new();
    private readonly Mock<ILayananRepo> _layananRepoMock = new();
    private readonly Mock<IPpaRepo> _ppaRepoMock = new();
    private readonly Mock<ITarifRepo> _tarifRepoMock = new();
    private readonly Mock<IOrderTdkRepo> _orderTdkRepoMock = new();
    private readonly Mock<ITindakanRepo> _tdkRepoMock = new();
    private readonly Mock<IJaminanRepo> _jaminanRepoMock = new();
    private readonly Mock<INilaiTarifRepo> _nilaiTarifRepoMock = new();
    private readonly Mock<IBillingLockValidationService> _billingLockMock = new();
    private readonly Mock<IEmrOrderTdkGateway> _emrOrderTdkGatewayMock = new();
    private readonly Mock<IEmrOrderTdkAutoGenerateService> _autoGenerateServiceMock = new();
    private readonly Mock<ITglJamProvider> _tglJamProviderMock = new();

    public OrderTdkUseCasesTest()
    {
        _tglJamProviderMock.Setup(x => x.Now).Returns(new DateTime(2026, 11, 18, 10, 0, 0));
    }

    private static PpaType CreateTestDokter()
    {
        var satTugasDokter = new SatTugasType("X", "Y", ProfesiType.Dokter);
        var ppaSatTugasType = new PpaSatTugasType(satTugasDokter, true);
        return new PpaType("DOK01", "dr. Spesialis", "1", SmfType.Default, GroupSpesialisType.Default,
            [], [ppaSatTugasType], []);
    }

    private static LayananType CreateTestLayanan() => LayananType.Default;

    private static TarifType CreateTestTarif(string tarifId = "TRF01") =>
        TarifType.Default with { TarifId = tarifId, TarifName = "Pemeriksaan Dokter" };

    private static RegModel CreateTestReg(string regId = "REG01")
    {
        return new RegModel(
            regId,
            new DateOnly(2026, 11, 18),
            new AuditInfoType("tester", new DateTime(2026, 11, 18, 8, 0, 0)),
            AuditInfoType.Default,
            AuditInfoType.Default,
            AuditInfoType.Default,
            JenisRegEnum.RegJalan,
            new PasienReff("PAS01", "Pasien Tes", new DateOnly(1990, 1, 1), "L"),
            new TipeJaminanReff("00000", "Bayar Sendiri"),
            PolisModel.Default.ToReff(),
            KelasType.Default.ToReff(),
            CaraMasukDkType.Default,
            RujukanType.Default.ToReff(),
            new PpaReff("DOK01", "dr. Spesialis"),
            LayananType.Default.ToReff(),
            KarcisType.Default.ToReff(),
            RegEligibilityType.Default,
            []);
    }

    private static RegModel CreateTestNonAktifReg()
    {
        var reg = CreateTestReg("REG01");
        reg.BatalBerobat("TEST_USER", DateTime.Now);
        return reg;
    }

    #region OrderTdkCancelHandler Tests

    [Fact]
    public async Task CancelCmd_WhenOrderIsOrdered_CancelsSuccessfully()
    {
        var sut = new OrderTdkCancelHandler(
            _orderTdkRepoMock.Object,
            _tglJamProviderMock.Object,
            _billingLockMock.Object);

        var reg = CreateTestReg();
        var order = OrderTdkModel.CreateFromEmr(
            reg, CreateTestDokter(), CreateTestLayanan(), CreateTestTarif("TRF01"),
            1, "Item 1", "CH01", "CORD01", "RF01", 1, "U1");

        _orderTdkRepoMock.Setup(x => x.LoadEntity(It.IsAny<IOrderTdkKey>()))
            .Returns(MayBe.From(order));

        var cmd = new OrderTdkCancelCmd(order.OrderTdkId, "Perawat01");

        await sut.Handle(cmd, CancellationToken.None);

        order.StatusOrder.Should().Be(StatusOrderEnum.Cancelled);
        order.AuditTrail.Voided.UserId.Should().Be("Perawat01");
        _billingLockMock.Verify(x => x.EnsureCanModifyBillingAsync(order.Reg.RegId, It.IsAny<CancellationToken>()), Times.Once);
        _orderTdkRepoMock.Verify(x => x.SaveChanges(order), Times.Once);
    }

    [Fact]
    public async Task CancelCmd_WhenOrderIsExecuted_ThrowsInvalidOperationException()
    {
        var sut = new OrderTdkCancelHandler(
            _orderTdkRepoMock.Object,
            _tglJamProviderMock.Object,
            _billingLockMock.Object);

        var reg = CreateTestReg();
        var order = OrderTdkModel.CreateFromEmr(
            reg, CreateTestDokter(), CreateTestLayanan(), CreateTestTarif("TRF01"),
            1, "Item 1", "CH01", "CORD01", "RF01", 1, "U1");
        order.Execute("P1", new DateTime(2026, 11, 18, 9, 30, 0));

        _orderTdkRepoMock.Setup(x => x.LoadEntity(It.IsAny<IOrderTdkKey>()))
            .Returns(MayBe.From(order));

        var cmd = new OrderTdkCancelCmd(order.OrderTdkId, "Perawat01");

        var act = async () => await sut.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Hanya order berstatus Ordered yang dapat dibatalkan*");
        _orderTdkRepoMock.Verify(x => x.SaveChanges(It.IsAny<OrderTdkModel>()), Times.Never);
    }

    [Fact]
    public async Task CancelCmd_WhenOrderNotFound_ThrowsKeyNotFoundException()
    {
        var sut = new OrderTdkCancelHandler(
            _orderTdkRepoMock.Object,
            _tglJamProviderMock.Object,
            _billingLockMock.Object);

        _orderTdkRepoMock.Setup(x => x.LoadEntity(It.IsAny<IOrderTdkKey>()))
            .Returns(MayBe<OrderTdkModel>.None);

        var cmd = new OrderTdkCancelCmd("INVALID_ID", "Perawat01");

        var act = async () => await sut.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<KeyNotFoundException>().WithMessage("*not found*");
    }

    #endregion

    #region OrderTdkListHandler Tests

    [Fact]
    public async Task ListQuery_RunsAutoGenerateFallback_AndReturnsGroupedOrdersWithHasPriorVoid()
    {
        var sut = new OrderTdkListHandler(
            _emrOrderTdkGatewayMock.Object,
            _autoGenerateServiceMock.Object,
            _tdkRepoMock.Object,
            _regRepoMock.Object);

        var reg = CreateTestReg("REG01");
        _regRepoMock.Setup(x => x.LoadEntity(It.IsAny<IRegKey>())).Returns(MayBe.From(reg));

        _autoGenerateServiceMock
            .Setup(x => x.TryAutoGenerateByRegAsync("REG01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkAutoGenerateResult(["CORD01"]));

        var emrOrders = new List<EmrOrderTdkDto>
        {
            new()
            {
                ChartId = "CH01",
                ChartOrderId = "CORD01",
                RegId = "REG01",
                LayananId = "LAY01",
                DokterId = "DOK01",
                DokterName = "dr. Spesialis",
                TglJam = new DateTime(2026, 11, 18, 9, 30, 0),
                Items =
                [
                    new EmrOrderTdkItemDto
                    {
                        ChartOrderItemId = "COI01",
                        TarifId = "TRF01",
                        TarifName = "Pemeriksaan",
                        Qty = 1,
                        Keterangan = "Ket 1",
                        ImpleId = "TDK001"
                    },
                    new EmrOrderTdkItemDto
                    {
                        ChartOrderItemId = "COI02",
                        TarifId = "TRF02",
                        TarifName = "EKG",
                        Qty = 1,
                        Keterangan = "Ket 2",
                        ImpleId = ""
                    }
                ]
            }
        };

        _emrOrderTdkGatewayMock
            .Setup(x => x.ListByRegAsync("REG01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkQueryResult(true, emrOrders));

        _tdkRepoMock
            .Setup(x => x.ListPriorOrderItemIds("REG01"))
            .Returns(["COI02"]);

        var result = await sut.Handle(new OrderTdkListQuery("REG01"), CancellationToken.None);

        result.AutoGeneratedOrderIds.Should().Equal("CORD01");
        result.Orders.Should().HaveCount(1);

        var group = result.Orders[0];
        group.ChartId.Should().Be("CH01");
        group.ChartOrderId.Should().Be("CORD01");
        group.DokterName.Should().Be("dr. Spesialis");
        group.LayananId.Should().Be("LAY01");
        group.TglJam.Should().Be("2026-11-18T09:30:00");
        group.IsAllImplemented.Should().BeFalse();
        group.UnimplementedCount.Should().Be(1);
        group.Items.Should().HaveCount(2);

        group.Items[0].ChartOrderItemId.Should().Be("COI01");
        group.Items[0].ImpleId.Should().Be("TDK001");
        group.Items[0].IsImplemented.Should().BeTrue();
        group.Items[0].HasPriorVoid.Should().BeFalse();

        group.Items[1].ChartOrderItemId.Should().Be("COI02");
        group.Items[1].ImpleId.Should().BeEmpty();
        group.Items[1].IsImplemented.Should().BeFalse();
        group.Items[1].HasPriorVoid.Should().BeTrue();
    }

    [Fact]
    public async Task ListQuery_WhenAutoGenerateThrows_DoesNotFailAndStillReturnsOrders()
    {
        var sut = new OrderTdkListHandler(
            _emrOrderTdkGatewayMock.Object,
            _autoGenerateServiceMock.Object,
            _tdkRepoMock.Object,
            _regRepoMock.Object);

        var reg = CreateTestReg("REG01");
        _regRepoMock.Setup(x => x.LoadEntity(It.IsAny<IRegKey>())).Returns(MayBe.From(reg));

        _autoGenerateServiceMock
            .Setup(x => x.TryAutoGenerateByRegAsync("REG01", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Auto-generate error"));

        var emrOrders = new List<EmrOrderTdkDto>
        {
            new()
            {
                ChartId = "CH01",
                ChartOrderId = "CORD01",
                RegId = "REG01",
                LayananId = "LAY01",
                DokterName = "dr. Spesialis",
                TglJam = new DateTime(2026, 11, 18, 9, 30, 0),
                Items =
                [
                    new EmrOrderTdkItemDto
                    {
                        ChartOrderItemId = "COI01",
                        TarifId = "TRF01",
                        TarifName = "Pemeriksaan",
                        Qty = 1,
                        ImpleId = ""
                    }
                ]
            }
        };

        _emrOrderTdkGatewayMock
            .Setup(x => x.ListByRegAsync("REG01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkQueryResult(true, emrOrders));
        _tdkRepoMock.Setup(x => x.ListPriorOrderItemIds("REG01")).Returns([]);

        var result = await sut.Handle(new OrderTdkListQuery("REG01"), CancellationToken.None);

        result.AutoGeneratedOrderIds.Should().BeEmpty();
        result.Orders.Should().HaveCount(1);
        result.Orders[0].Items[0].IsImplemented.Should().BeFalse();
    }

    [Fact]
    public async Task ListQuery_WhenFilteredByLayanan_ReturnsOnlyMatchingLayananOrders()
    {
        var sut = new OrderTdkListHandler(
            _emrOrderTdkGatewayMock.Object,
            _autoGenerateServiceMock.Object,
            _tdkRepoMock.Object,
            _regRepoMock.Object);

        var reg = CreateTestReg("REG01");
        _regRepoMock.Setup(x => x.LoadEntity(It.IsAny<IRegKey>())).Returns(MayBe.From(reg));

        _autoGenerateServiceMock
            .Setup(x => x.TryAutoGenerateByRegAsync("REG01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkAutoGenerateResult([]));

        var emrOrders = new List<EmrOrderTdkDto>
        {
            new()
            {
                ChartId = "CH01",
                ChartOrderId = "CORD01",
                RegId = "REG01",
                LayananId = "LAY01",
                Items =
                [
                    new EmrOrderTdkItemDto { ChartOrderItemId = "COI01", TarifId = "TRF01", TarifName = "Pemeriksaan", Qty = 1 }
                ]
            }
        };

        _emrOrderTdkGatewayMock
            .Setup(x => x.ListByRegAsync("REG01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkQueryResult(true, emrOrders));
        _tdkRepoMock.Setup(x => x.ListPriorOrderItemIds("REG01")).Returns([]);

        var result = await sut.Handle(new OrderTdkListQuery("REG01", "LYN_OTHER"), CancellationToken.None);

        result.Orders.Should().BeEmpty();
    }

    #endregion
}
