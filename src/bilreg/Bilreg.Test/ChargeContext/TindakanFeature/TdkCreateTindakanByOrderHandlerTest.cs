using Bilreg.Application.AccountingContext.JurnalFeature;
using Bilreg.Application.AccountingContext.JurnalFeature.JkAgg;
using Bilreg.Application.AdmisiContext.JaminanFeature.JaminanAgg;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.AdmisiContext.PpaFeature;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.ChargeContext.TarifFeature;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.ChargeContext.TindakanFeature.UseCases;
using Bilreg.Application.PaymentContext.TrsBillingFeature;
using Bilreg.Domain.AccountingContext.JurnalFeature;
using Bilreg.Domain.AccountingContext.UnitFeature;
using Bilreg.Domain.AdmisiContext.JaminanFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.AdmisiContext.RujukanFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.PaymentContext.TrsBillFeature;
using Bilreg.Domain.PaymentContext.TrsBillingFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.ChargeContext.TindakanFeature;

public class TdkCreateTindakanByOrderHandlerTest
{
    private readonly Mock<ITindakanRepo> _tindakanRepoMock = new();
    private readonly Mock<IOrderTdkRepo> _orderTdkRepoMock = new();
    private readonly Mock<IRegRepo> _regRepoMock = new();
    private readonly Mock<ILayananRepo> _layananRepoMock = new();
    private readonly Mock<INilaiTarifRepo> _nilaiTarifRepoMock = new();
    private readonly Mock<IKomponenRepo> _komponenRepoMock = new();
    private readonly Mock<IPpaRepo> _ppaRepoMock = new();
    private readonly Mock<ITarifRepo> _tarifRepoMock = new();
    private readonly Mock<IJaminanRepo> _jaminanRepoMock = new();
    private readonly Mock<IAddBillAppService> _addBillAppServiceMock = new();
    private readonly Mock<IMapJaminanJkRepo> _mapJaminanJkRepoMock = new();
    private readonly Mock<IJurnalRepo> _jurnalRepoMock = new();
    private readonly Mock<ITglJamProvider> _tglJamProviderMock = new();

    private readonly TdkCreateTindakanByOrderHandler _sut;

    public TdkCreateTindakanByOrderHandlerTest()
    {
        _sut = new TdkCreateTindakanByOrderHandler(
            _tindakanRepoMock.Object,
            _orderTdkRepoMock.Object,
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _nilaiTarifRepoMock.Object,
            _komponenRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _jaminanRepoMock.Object,
            _addBillAppServiceMock.Object,
            _mapJaminanJkRepoMock.Object,
            _jurnalRepoMock.Object,
            _tglJamProviderMock.Object);

        _tglJamProviderMock.Setup(x => x.Now).Returns(new DateTime(2026, 10, 16, 10, 0, 0));
        _mapJaminanJkRepoMock.Setup(x => x.LoadEntity(It.IsAny<IJaminanKey>()))
            .Returns(MayBe<MapJaminanJkType>.None);
    }

    private void SetupBasicMasterData(
        string regId = "REG-01",
        string lynId = "LYN-01",
        string nilaiTarifId = "NT-01",
        string tarifId = "TRF-01",
        string jaminanId = "J01",
        string kompId = "KOMP-01",
        string ppaId = "PPA-01",
        decimal nilaiTarifKomp = 50000m)
    {
        var reg = new RegModel(
            regId,
            new DateOnly(2026, 10, 16),
            new AuditInfoType("USER-01", new DateTime(2026, 10, 16, 8, 0, 0)),
            AuditInfoType.Default,
            AuditInfoType.Default,
            AuditInfoType.Default,
            JenisRegEnum.RegJalan,
            PasienModel.Default.ToReff(),
            new TipeJaminanReff($"{jaminanId}01", "BPJS Kesehatan"),
            PolisModel.Default.ToReff(),
            KelasType.Default.ToReff(),
            CaraMasukDkType.Default,
            RujukanType.Default.ToReff(),
            PpaType.Default.ToReff(),
            LayananType.Default.ToReff(),
            KarcisType.Default.ToReff(),
            RegEligibilityType.Default,
            []);

        var layanan = LayananType.Default with { LayananId = lynId, LayananName = "Poli Umum" };
        var satTugas = new SatTugasType("ST1", "Dokter", ProfesiType.Dokter);
        var komp = new KomponenType(kompId, "Jasa Medis", GroupKomponenType.Default, CoaType.Default, CoaType.Default, [satTugas]);
        var nilaiTarif = new NilaiTarifType(
            nilaiTarifId,
            tarifId,
            "Pemeriksaan Dokter",
            TipeTarifType.Default.ToReff(),
            KelasType.Default.ToReff(),
            nilaiTarifKomp,
            [new NilaiTarifKomponenType(0, new KomponenReff(kompId, "Jasa Medis"), nilaiTarifKomp)]);
        var tarif = TarifType.Default with { TarifId = tarifId, TarifName = "Pemeriksaan Dokter" };
        var jaminan = JaminanType.Default with { JaminanId = jaminanId, JaminanName = "BPJS Kesehatan" };
        var ppa = new PpaType(ppaId, "dr. Budi", "", SmfType.Default, GroupSpesialisType.Default, [], [new PpaSatTugasType(satTugas, true)], []);

        _regRepoMock.Setup(x => x.LoadEntity(It.Is<IRegKey>(k => k.RegId == regId))).Returns(MayBe.From(reg));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == lynId))).Returns(MayBe.From(layanan));
        _nilaiTarifRepoMock.Setup(x => x.LoadEntity(It.Is<INilaiTarifKey>(k => k.NilaiTarifId == nilaiTarifId))).Returns(MayBe.From(nilaiTarif));
        _nilaiTarifRepoMock.Setup(x => x.LoadEntity(It.IsAny<INilaiTarifCompositKey>())).Returns(MayBe.From(nilaiTarif));
        _tarifRepoMock.Setup(x => x.LoadEntity(It.Is<ITarifKey>(k => k.TarifId == tarifId))).Returns(MayBe.From(tarif));
        _jaminanRepoMock.Setup(x => x.LoadEntity(It.Is<IJaminanKey>(k => k.JaminanId == jaminanId))).Returns(MayBe.From(jaminan));
        _komponenRepoMock.Setup(x => x.ListData(It.IsAny<IEnumerable<IKomponenKey>>())).Returns([komp]);
        _ppaRepoMock.Setup(x => x.LoadEntity(It.Is<IPpaKey>(k => k.PpaId == ppaId))).Returns(MayBe.From(ppa));

        _addBillAppServiceMock.Setup(x => x.FromTindakan(
                It.IsAny<TindakanModel>(),
                It.IsAny<RegModel>(),
                It.IsAny<TarifType>(),
                It.IsAny<JaminanType>(),
                It.IsAny<IEnumerable<KomponenType>>(),
                It.IsAny<DateTime>()))
            .Returns((TindakanModel t, RegModel r, TarifType trf, JaminanType jmn, IEnumerable<KomponenType> k, DateTime d) =>
                TrsBillFactory.CreateFromTindakan(t, r, trf, jmn, k, d));
    }

    [Fact]
    public async Task GivenValidOrders_WhenCreateByOrder_ThenExecutesAllOrdersAndReturnsTindakanIds()
    {
        // Arrange
        SetupBasicMasterData();
        const string orderId1 = "ORD-01";
        const string orderId2 = "ORD-02";

        var order1 = new OrderTdkModel(
            orderId1,
            new DateTime(2026, 10, 16, 9, 0, 0),
            PasienModel.Default.ToReff(),
            new RegReff("REG-01", "P01", "Pasien Test"),
            new PpaReff("PPA-01", "dr. Budi"),
            new LayananReff("LYN-01", "Poli Umum"),
            new TarifReff("TRF-01", "Pemeriksaan Dokter"),
            qty: 2,
            freeTextOrder: "Catatan 1",
            chartId: "CHART-01",
            chartOrderId: "CO-01",
            reffId: "KP-01",
            noUrut: 1,
            statusOrder: StatusOrderEnum.Ordered,
            auditTrail: AuditTrailType.Default);

        var order2 = new OrderTdkModel(
            orderId2,
            new DateTime(2026, 10, 16, 9, 0, 0),
            PasienModel.Default.ToReff(),
            new RegReff("REG-01", "P01", "Pasien Test"),
            new PpaReff("PPA-01", "dr. Budi"),
            new LayananReff("LYN-01", "Poli Umum"),
            new TarifReff("TRF-01", "Pemeriksaan Dokter"),
            qty: 1,
            freeTextOrder: "Catatan 2",
            chartId: "CHART-01",
            chartOrderId: "CO-01",
            reffId: "KP-01",
            noUrut: 2,
            statusOrder: StatusOrderEnum.Ordered,
            auditTrail: AuditTrailType.Default);

        _orderTdkRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderTdkKey>(k => k.OrderTdkId == orderId1)))
            .Returns(MayBe.From(order1));
        _orderTdkRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderTdkKey>(k => k.OrderTdkId == orderId2)))
            .Returns(MayBe.From(order2));

        var req = new TdkCreateTindakanByOrderReq("REG-01", "LYN-01", [orderId1, orderId2], "USER-01");

        // Act
        var result = await _sut.Handle(req, CancellationToken.None);

        // Assert
        result.ListTindakanId.Should().HaveCount(2);
        order1.StatusOrder.Should().Be(StatusOrderEnum.Executed);
        order2.StatusOrder.Should().Be(StatusOrderEnum.Executed);

        _orderTdkRepoMock.Verify(x => x.SaveChanges(It.Is<OrderTdkModel>(o => o.OrderTdkId == orderId1)), Times.Once);
        _orderTdkRepoMock.Verify(x => x.SaveChanges(It.Is<OrderTdkModel>(o => o.OrderTdkId == orderId2)), Times.Once);
        _orderTdkRepoMock.Verify(x => x.UpsertChartOrderImple("CHART-01", "KP-01", It.IsAny<string>()), Times.Exactly(2));
        _tindakanRepoMock.Verify(x => x.SaveChanges(It.IsAny<TindakanModel>()), Times.Exactly(2));
    }

    [Fact]
    public async Task GivenOrderAlreadyExecuted_WhenCreateByOrder_ThenThrowsInvalidOperationException()
    {
        // Arrange
        SetupBasicMasterData();
        const string orderId1 = "ORD-01";

        var order1 = new OrderTdkModel(
            orderId1,
            new DateTime(2026, 10, 16, 9, 0, 0),
            PasienModel.Default.ToReff(),
            new RegReff("REG-01", "P01", "Pasien Test"),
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

        _orderTdkRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderTdkKey>(k => k.OrderTdkId == orderId1)))
            .Returns(MayBe.From(order1));

        var req = new TdkCreateTindakanByOrderReq("REG-01", "LYN-01", [orderId1], "USER-01");

        // Act
        var act = () => _sut.Handle(req, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Ordered*");
    }

    [Fact]
    public async Task GivenUserIdExceeds10Characters_WhenCreateByOrder_ThenThrowsArgumentException()
    {
        // Arrange
        var req = new TdkCreateTindakanByOrderReq("REG-01", "LYN-01", ["ORD-01"], "USER_123456");

        // Act
        var act = () => _sut.Handle(req, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*10*");
    }

    [Fact]
    public async Task GivenUserIdExactly10Characters_WhenCreateByOrderWithEmptyOrders_ThenSucceeds()
    {
        // Arrange
        var req = new TdkCreateTindakanByOrderReq("REG-01", "LYN-01", [], "1234567890");

        // Act
        var result = await _sut.Handle(req, CancellationToken.None);

        // Assert
        result.ListTindakanId.Should().BeEmpty();
    }
}
