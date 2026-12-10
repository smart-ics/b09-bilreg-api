using Bilreg.Application.AccountingContext.JurnalFeature;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.ChargeContext.TindakanFeature.UseCases;
using Bilreg.Application.PaymentContext.TataRekeningFeature;
using Bilreg.Application.PaymentContext.TrsBillingFeature;
using Bilreg.Application.Shared.AuditLogFeature;
using Bilreg.Domain.AccountingContext.JurnalFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.PaymentContext.TataRekeningFeature;
using Bilreg.Domain.PaymentContext.TrsBillFeature;
using Bilreg.Domain.Shared.AuditLogFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Test.PaymentContext.TataRekeningFeature;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.ChargeContext.TindakanFeature;

public class TindakanVoidHandlerTest
{
    private readonly Mock<ITindakanRepo> _tdkRepoMock = new();
    private readonly Mock<IAuditRepo> _auditRepoMock = new();
    private readonly Mock<ITglJamProvider> _tglJamProviderMock = new();
    private readonly Mock<ITrsBillingRepo> _trsBillingRepoMock = new();
    private readonly Mock<IJurnalRepo> _jurnalRepoMock = new();
    private readonly Mock<ITataRekeningRepo> _tataRekeningRepoMock = new();
    private readonly TindakanVoidHandler _sut;

    public TindakanVoidHandlerTest()
    {
        _sut = new TindakanVoidHandler(
            _tdkRepoMock.Object,
            _auditRepoMock.Object,
            _tglJamProviderMock.Object,
            _trsBillingRepoMock.Object,
            _jurnalRepoMock.Object,
            _tataRekeningRepoMock.Object);

        _tglJamProviderMock.Setup(x => x.Now).Returns(new DateTime(2026, 10, 16, 10, 0, 0));
    }

    private static TindakanModel CreateTindakan(string tindakanId, string regId) =>
        new(
            tindakanId,
            new DateTime(2026, 10, 16, 9, 0, 0),
            orderTindakanId: string.Empty,
            new RegReff(regId, "PAS-01", "Pasien Test"),
            LayananType.Default.ToReff(),
            KelasType.Default.ToReff(),
            TipeTarifType.Default.ToReff(),
            TarifType.Default.ToReff(),
            [],
            AuditTrailType.Default);

    [Fact]
    public async Task GivenBillingInOpenedStatus_WhenVoid_ThenSucceedsAndBillDeletedFromTataRekening()
    {
        // Arrange
        const string tindakanId = "TDK-01";
        const string regId = "REG-01";
        var cmd = new TindakanVoidCmd(tindakanId, "USER-01", "Salah input", "127.0.0.1", "TestAgent");
        var tindakan = CreateTindakan(tindakanId, regId);
        var bill = TataRekeningTestDataBuilder.CreateBill(tindakanId, regId, 50000m);
        var tataRekening = TataRekeningTestDataBuilder.Hydrate(regId, TataRekeningStatusEnum.Opened, bill);

        _tdkRepoMock.Setup(x => x.LoadEntity(cmd))
            .Returns(MayBe.From(tindakan));
        _tataRekeningRepoMock.Setup(x => x.LoadEntity(It.Is<IRegKey>(k => k.RegId == regId)))
            .Returns(MayBe.From(tataRekening));

        // Act
        await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        tataRekening.ListTrsBill.Should().NotContain(x => x.TrsBillingId == tindakanId);
        tindakan.AuditTrail.IsVoided.Should().BeTrue();

        _tdkRepoMock.Verify(x => x.SaveChanges(tindakan), Times.Once);
        _tataRekeningRepoMock.Verify(x => x.SaveChanges(tataRekening), Times.Once);
        _trsBillingRepoMock.Verify(x => x.DeleteEntity(It.Is<ITrsBillingKey>(k => k.TrsBillingId == tindakanId)), Times.Once);
        _jurnalRepoMock.Verify(x => x.DeleteEntity(It.Is<IJurnalKey>(k => k.JurnalId == tindakanId)), Times.Once);
        _auditRepoMock.Verify(x => x.SaveChanges(It.IsAny<AuditLog>()), Times.Once);
    }

    [Fact]
    public async Task GivenBillingInClosedStatus_WhenVoid_ThenThrowsInvalidOperationExceptionAndBubbles()
    {
        // Arrange
        const string tindakanId = "TDK-01";
        const string regId = "REG-01";
        var cmd = new TindakanVoidCmd(tindakanId, "USER-01", "Salah input", "127.0.0.1", "TestAgent");
        var tindakan = CreateTindakan(tindakanId, regId);
        var bill = TataRekeningTestDataBuilder.CreateBill(tindakanId, regId, 50000m);
        var tataRekening = TataRekeningTestDataBuilder.Hydrate(regId, TataRekeningStatusEnum.Closed, bill);

        _tdkRepoMock.Setup(x => x.LoadEntity(cmd))
            .Returns(MayBe.From(tindakan));
        _tataRekeningRepoMock.Setup(x => x.LoadEntity(It.Is<IRegKey>(k => k.RegId == regId)))
            .Returns(MayBe.From(tataRekening));

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*OPEN*");

        _tdkRepoMock.Verify(x => x.SaveChanges(It.IsAny<TindakanModel>()), Times.Never);
        _tataRekeningRepoMock.Verify(x => x.SaveChanges(It.IsAny<TataRekeningModel>()), Times.Never);
        _trsBillingRepoMock.Verify(x => x.DeleteEntity(It.IsAny<ITrsBillingKey>()), Times.Never);
        _jurnalRepoMock.Verify(x => x.DeleteEntity(It.IsAny<IJurnalKey>()), Times.Never);
        _auditRepoMock.Verify(x => x.SaveChanges(It.IsAny<AuditLog>()), Times.Never);
    }

    [Fact]
    public async Task GivenBillingInFinalizedStatus_WhenVoid_ThenThrowsInvalidOperationExceptionAndBubbles()
    {
        // Arrange
        const string tindakanId = "TDK-01";
        const string regId = "REG-01";
        var cmd = new TindakanVoidCmd(tindakanId, "USER-01", "Salah input", "127.0.0.1", "TestAgent");
        var tindakan = CreateTindakan(tindakanId, regId);
        var bill = TataRekeningTestDataBuilder.CreateBill(tindakanId, regId, 50000m);
        var tataRekening = TataRekeningTestDataBuilder.Hydrate(regId, TataRekeningStatusEnum.Finalized, bill);

        _tdkRepoMock.Setup(x => x.LoadEntity(cmd))
            .Returns(MayBe.From(tindakan));
        _tataRekeningRepoMock.Setup(x => x.LoadEntity(It.Is<IRegKey>(k => k.RegId == regId)))
            .Returns(MayBe.From(tataRekening));

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*OPEN*");

        _tdkRepoMock.Verify(x => x.SaveChanges(It.IsAny<TindakanModel>()), Times.Never);
        _tataRekeningRepoMock.Verify(x => x.SaveChanges(It.IsAny<TataRekeningModel>()), Times.Never);
        _trsBillingRepoMock.Verify(x => x.DeleteEntity(It.IsAny<ITrsBillingKey>()), Times.Never);
        _jurnalRepoMock.Verify(x => x.DeleteEntity(It.IsAny<IJurnalKey>()), Times.Never);
        _auditRepoMock.Verify(x => x.SaveChanges(It.IsAny<AuditLog>()), Times.Never);
    }

    [Fact]
    public async Task GivenBillingInLunasStatus_WhenVoid_ThenThrowsInvalidOperationExceptionAndBubbles()
    {
        // Arrange
        const string tindakanId = "TDK-01";
        const string regId = "REG-01";
        var cmd = new TindakanVoidCmd(tindakanId, "USER-01", "Salah input", "127.0.0.1", "TestAgent");
        var tindakan = CreateTindakan(tindakanId, regId);
        var bill = TataRekeningTestDataBuilder.CreateBill(tindakanId, regId, 50000m);
        var tataRekening = TataRekeningTestDataBuilder.Hydrate(regId, TataRekeningStatusEnum.Lunas, bill);

        _tdkRepoMock.Setup(x => x.LoadEntity(cmd))
            .Returns(MayBe.From(tindakan));
        _tataRekeningRepoMock.Setup(x => x.LoadEntity(It.Is<IRegKey>(k => k.RegId == regId)))
            .Returns(MayBe.From(tataRekening));

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();

        _tdkRepoMock.Verify(x => x.SaveChanges(It.IsAny<TindakanModel>()), Times.Never);
        _tataRekeningRepoMock.Verify(x => x.SaveChanges(It.IsAny<TataRekeningModel>()), Times.Never);
        _trsBillingRepoMock.Verify(x => x.DeleteEntity(It.IsAny<ITrsBillingKey>()), Times.Never);
        _jurnalRepoMock.Verify(x => x.DeleteEntity(It.IsAny<IJurnalKey>()), Times.Never);
        _auditRepoMock.Verify(x => x.SaveChanges(It.IsAny<AuditLog>()), Times.Never);
    }

    [Fact]
    public async Task GivenTataRekeningNotFound_WhenVoid_ThenProceedsGracefullyWithoutSavingTataRekening()
    {
        // Arrange
        const string tindakanId = "TDK-01";
        const string regId = "REG-01";
        var cmd = new TindakanVoidCmd(tindakanId, "USER-01", "Salah input", "127.0.0.1", "TestAgent");
        var tindakan = CreateTindakan(tindakanId, regId);

        _tdkRepoMock.Setup(x => x.LoadEntity(cmd))
            .Returns(MayBe.From(tindakan));
        _tataRekeningRepoMock.Setup(x => x.LoadEntity(It.IsAny<IRegKey>()))
            .Returns(MayBe<TataRekeningModel>.None);

        // Act
        await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        tindakan.AuditTrail.IsVoided.Should().BeTrue();
        _tdkRepoMock.Verify(x => x.SaveChanges(tindakan), Times.Once);
        _tataRekeningRepoMock.Verify(x => x.SaveChanges(It.IsAny<TataRekeningModel>()), Times.Never);
        _trsBillingRepoMock.Verify(x => x.DeleteEntity(It.Is<ITrsBillingKey>(k => k.TrsBillingId == tindakanId)), Times.Once);
        _jurnalRepoMock.Verify(x => x.DeleteEntity(It.Is<IJurnalKey>(k => k.JurnalId == tindakanId)), Times.Once);
        _auditRepoMock.Verify(x => x.SaveChanges(It.IsAny<AuditLog>()), Times.Once);
    }

    [Fact]
    public async Task GivenTindakanNotFound_WhenVoid_ThenThrowsKeyNotFoundException()
    {
        // Arrange
        var cmd = new TindakanVoidCmd("TDK-NONEXISTENT", "USER-01", "Salah input", "127.0.0.1", "TestAgent");
        _tdkRepoMock.Setup(x => x.LoadEntity(cmd))
            .Returns(MayBe<TindakanModel>.None);

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("*TDK-NONEXISTENT*");

        _tataRekeningRepoMock.Verify(x => x.LoadEntity(It.IsAny<IRegKey>()), Times.Never);
    }

    [Fact]
    public async Task GivenTindakanWithOrderTdk_WhenVoid_AndNoRemainingExecuted_ThenReopensOrderAndDeletesChartOrderImple()
    {
        // Arrange
        const string tindakanId = "TDK-01";
        const string regId = "REG-01";
        const string orderId = "ORD-01";
        var cmd = new TindakanVoidCmd(tindakanId, "USER-01", "Salah input", "127.0.0.1", "TestAgent");
        var tindakan = new TindakanModel(
            tindakanId,
            new DateTime(2026, 10, 16, 9, 0, 0),
            orderTindakanId: orderId,
            new RegReff(regId, "PAS-01", "Pasien Test"),
            LayananType.Default.ToReff(),
            KelasType.Default.ToReff(),
            TipeTarifType.Default.ToReff(),
            TarifType.Default.ToReff(),
            [],
            AuditTrailType.Default);

        var order = new OrderTdkModel(
            orderId,
            new DateTime(2026, 10, 16, 9, 0, 0),
            PasienModel.Default.ToReff(),
            new RegReff(regId, "PAS-01", "Pasien Test"),
            new PpaReff("PPA-01", "dr. Budi"),
            new LayananReff("LYN-01", "Poli Umum"),
            new TarifReff("TRF-01", "Pemeriksaan Dokter"),
            qty: 1,
            freeTextOrder: "Catatan",
            chartId: "CHART-01",
            chartOrderId: "CO-01",
            reffId: "KP-01",
            noUrut: 1,
            statusOrder: StatusOrderEnum.Executed,
            auditTrail: AuditTrailType.Default);

        var orderTdkRepoMock = new Mock<IOrderTdkRepo>();
        orderTdkRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderTdkKey>(k => k.OrderTdkId == orderId)))
            .Returns(MayBe.From(order));
        orderTdkRepoMock.Setup(x => x.ListDataByChartOrder("CO-01", "KP-01"))
            .Returns(new List<OrderTdkModel> { order });

        _tdkRepoMock.Setup(x => x.LoadEntity(cmd)).Returns(MayBe.From(tindakan));
        _tataRekeningRepoMock.Setup(x => x.LoadEntity(It.IsAny<IRegKey>())).Returns(MayBe<TataRekeningModel>.None);

        var sutWithOrder = new TindakanVoidHandler(
            _tdkRepoMock.Object,
            _tataRekeningRepoMock.Object,
            _auditRepoMock.Object,
            _tglJamProviderMock.Object,
            _trsBillingRepoMock.Object,
            _jurnalRepoMock.Object,
            new Bilreg.Application.Shared.BillingLockFeature.NullBillingLockValidationService(),
            orderTdkRepoMock.Object);

        // Act
        await sutWithOrder.Handle(cmd, CancellationToken.None);

        // Assert
        order.StatusOrder.Should().Be(StatusOrderEnum.Ordered);
        orderTdkRepoMock.Verify(x => x.SaveChanges(It.Is<OrderTdkModel>(o => o.OrderTdkId == orderId)), Times.Once);
        orderTdkRepoMock.Verify(x => x.DeleteChartOrderImple("CHART-01", "KP-01"), Times.Once);
    }

    [Fact]
    public async Task GivenTindakanWithOrderTdk_WhenVoid_AndRemainingExecutedExists_ThenReopensOrderAndUpsertsChartOrderImpleWithRemaining()
    {
        // Arrange
        const string tindakanId = "TDK-01";
        const string regId = "REG-01";
        const string orderId = "ORD-01";
        const string peerOrderId = "ORD-02";
        const string peerTindakanId = "TDK-02";

        var cmd = new TindakanVoidCmd(tindakanId, "USER-01", "Salah input", "127.0.0.1", "TestAgent");
        var tindakan = new TindakanModel(
            tindakanId,
            new DateTime(2026, 10, 16, 9, 0, 0),
            orderTindakanId: orderId,
            new RegReff(regId, "PAS-01", "Pasien Test"),
            LayananType.Default.ToReff(),
            KelasType.Default.ToReff(),
            TipeTarifType.Default.ToReff(),
            TarifType.Default.ToReff(),
            [],
            AuditTrailType.Default);

        var order1 = new OrderTdkModel(
            orderId,
            new DateTime(2026, 10, 16, 9, 0, 0),
            PasienModel.Default.ToReff(),
            new RegReff(regId, "PAS-01", "Pasien Test"),
            new PpaReff("PPA-01", "dr. Budi"),
            new LayananReff("LYN-01", "Poli Umum"),
            new TarifReff("TRF-01", "Pemeriksaan Dokter"),
            qty: 1,
            freeTextOrder: "Catatan",
            chartId: "CHART-01",
            chartOrderId: "CO-01",
            reffId: "KP-01",
            noUrut: 1,
            statusOrder: StatusOrderEnum.Executed,
            auditTrail: AuditTrailType.Default);

        var peerOrder = new OrderTdkModel(
            peerOrderId,
            new DateTime(2026, 10, 16, 9, 0, 0),
            PasienModel.Default.ToReff(),
            new RegReff(regId, "PAS-01", "Pasien Test"),
            new PpaReff("PPA-01", "dr. Budi"),
            new LayananReff("LYN-01", "Poli Umum"),
            new TarifReff("TRF-02", "Tindakan Lain"),
            qty: 1,
            freeTextOrder: "Catatan 2",
            chartId: "CHART-01",
            chartOrderId: "CO-01",
            reffId: "KP-01",
            noUrut: 2,
            statusOrder: StatusOrderEnum.Executed,
            auditTrail: AuditTrailType.Default);

        var peerTdkView = new TindakanView(peerTindakanId, new DateTime(2026, 10, 16, 9, 5, 0), peerOrderId,
            new RegReff(regId, "PAS-01", "Pasien Test"), LayananType.Default.ToReff(), TarifType.Default.ToReff());

        var orderTdkRepoMock = new Mock<IOrderTdkRepo>();
        orderTdkRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderTdkKey>(k => k.OrderTdkId == orderId)))
            .Returns(MayBe.From(order1));
        orderTdkRepoMock.Setup(x => x.ListDataByChartOrder("CO-01", "KP-01"))
            .Returns(new List<OrderTdkModel> { order1, peerOrder });

        _tdkRepoMock.Setup(x => x.LoadEntity(cmd)).Returns(MayBe.From(tindakan));
        _tdkRepoMock.Setup(x => x.ListData(It.Is<IRegKey>(k => k.RegId == regId)))
            .Returns(new List<TindakanView> { peerTdkView });
        _tataRekeningRepoMock.Setup(x => x.LoadEntity(It.IsAny<IRegKey>())).Returns(MayBe<TataRekeningModel>.None);

        var sutWithOrder = new TindakanVoidHandler(
            _tdkRepoMock.Object,
            _tataRekeningRepoMock.Object,
            _auditRepoMock.Object,
            _tglJamProviderMock.Object,
            _trsBillingRepoMock.Object,
            _jurnalRepoMock.Object,
            new Bilreg.Application.Shared.BillingLockFeature.NullBillingLockValidationService(),
            orderTdkRepoMock.Object);

        // Act
        await sutWithOrder.Handle(cmd, CancellationToken.None);

        // Assert
        order1.StatusOrder.Should().Be(StatusOrderEnum.Ordered);
        orderTdkRepoMock.Verify(x => x.SaveChanges(It.Is<OrderTdkModel>(o => o.OrderTdkId == orderId)), Times.Once);
        orderTdkRepoMock.Verify(x => x.UpsertChartOrderImple("CHART-01", "KP-01", peerTindakanId), Times.Once);
        orderTdkRepoMock.Verify(x => x.DeleteChartOrderImple(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }
}
