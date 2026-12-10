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

    #region OrderTdkSyncFromEmrHandler Tests

    [Fact]
    public async Task SyncFromEmr_WhenNewItems_InsertsAllAsOrdered()
    {
        var sut = new OrderTdkSyncFromEmrHandler(
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _orderTdkRepoMock.Object,
            _tglJamProviderMock.Object);

        var reg = CreateTestReg();
        _regRepoMock.Setup(x => x.LoadEntity(It.IsAny<IRegKey>())).Returns(MayBe.From(reg));
        _layananRepoMock.Setup(x => x.LoadEntity(It.IsAny<ILayananKey>())).Returns(MayBe.From(CreateTestLayanan()));
        _ppaRepoMock.Setup(x => x.LoadEntity(It.IsAny<IPpaKey>())).Returns(MayBe.From(CreateTestDokter()));
        _tarifRepoMock.Setup(x => x.LoadEntity(It.IsAny<ITarifKey>())).Returns(MayBe.From(CreateTestTarif()));
        _orderTdkRepoMock.Setup(x => x.ListDataByChartOrder("CORD01", "RF01")).Returns(new List<OrderTdkModel>());

        var cmd = new OrderTdkSyncFromEmrCmd(
            ChartId: "CH01",
            ChartOrderId: "CORD01",
            ReffId: "RF01",
            RegId: "REG01",
            LayananId: "LYN01",
            DokterId: "DOK01",
            UserId: "U1",
            Description: "Order SOAP",
            Items: new List<OrderTdkSyncItemInput>
            {
                new(1, "TRF01", "Pemeriksaan Dokter", 1, "Cek rutin"),
                new(2, "TRF02", "EKG 12 Lead", 1, "Skrining jantung")
            });

        var result = await sut.Handle(cmd, CancellationToken.None);

        result.InsertedCount.Should().Be(2);
        result.UpdatedCount.Should().Be(0);
        result.CancelledCount.Should().Be(0);
        result.UnchangedCount.Should().Be(0);
        result.ActiveOrderTdkIds.Should().HaveCount(2);

        _orderTdkRepoMock.Verify(x => x.SaveChanges(It.Is<OrderTdkModel>(o =>
            o.ChartOrderId == "CORD01" &&
            o.ReffId == "RF01" &&
            o.StatusOrder == StatusOrderEnum.Ordered)), Times.Exactly(2));
    }

    [Fact]
    public async Task SyncFromEmr_WhenExistingOrderedItemMatches_UpdatesQtyAndKeterangan()
    {
        var sut = new OrderTdkSyncFromEmrHandler(
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _orderTdkRepoMock.Object,
            _tglJamProviderMock.Object);

        var reg = CreateTestReg();
        _regRepoMock.Setup(x => x.LoadEntity(It.IsAny<IRegKey>())).Returns(MayBe.From(reg));
        _layananRepoMock.Setup(x => x.LoadEntity(It.IsAny<ILayananKey>())).Returns(MayBe.From(CreateTestLayanan()));
        _ppaRepoMock.Setup(x => x.LoadEntity(It.IsAny<IPpaKey>())).Returns(MayBe.From(CreateTestDokter()));

        var existingOrder = OrderTdkModel.CreateFromEmr(
            reg, CreateTestDokter(), CreateTestLayanan(), CreateTestTarif("TRF01"),
            qty: 1, keterangan: "Catatan awal", chartId: "CH01", chartOrderId: "CORD01", reffId: "RF01",
            noUrut: 1, userId: "U1", orderedAt: new DateTime(2026, 11, 18, 9, 0, 0));

        _orderTdkRepoMock.Setup(x => x.ListDataByChartOrder("CORD01", "RF01")).Returns(new List<OrderTdkModel> { existingOrder });

        var cmd = new OrderTdkSyncFromEmrCmd(
            ChartId: "CH01",
            ChartOrderId: "CORD01",
            ReffId: "RF01",
            RegId: "REG01",
            LayananId: "LYN01",
            DokterId: "DOK01",
            UserId: "U2",
            Description: "Order SOAP diedit",
            Items: new List<OrderTdkSyncItemInput>
            {
                new(1, "TRF01", "Pemeriksaan Dokter", 2, "Catatan baru direvisi")
            });

        var result = await sut.Handle(cmd, CancellationToken.None);

        result.InsertedCount.Should().Be(0);
        result.UpdatedCount.Should().Be(1);
        result.CancelledCount.Should().Be(0);
        result.UnchangedCount.Should().Be(0);

        existingOrder.Qty.Should().Be(2);
        existingOrder.FreeTextOrder.Should().Be("Catatan baru direvisi");
        existingOrder.AuditTrail.Modified.UserId.Should().Be("U2");
        _orderTdkRepoMock.Verify(x => x.SaveChanges(existingOrder), Times.Once);
    }

    [Fact]
    public async Task SyncFromEmr_WhenExistingOrderedItemRemovedFromPayload_CancelsOrderedItem()
    {
        var sut = new OrderTdkSyncFromEmrHandler(
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _orderTdkRepoMock.Object,
            _tglJamProviderMock.Object);

        var reg = CreateTestReg();
        _regRepoMock.Setup(x => x.LoadEntity(It.IsAny<IRegKey>())).Returns(MayBe.From(reg));
        _layananRepoMock.Setup(x => x.LoadEntity(It.IsAny<ILayananKey>())).Returns(MayBe.From(CreateTestLayanan()));
        _ppaRepoMock.Setup(x => x.LoadEntity(It.IsAny<IPpaKey>())).Returns(MayBe.From(CreateTestDokter()));

        var order1 = OrderTdkModel.CreateFromEmr(
            reg, CreateTestDokter(), CreateTestLayanan(), CreateTestTarif("TRF01"),
            1, "Item 1", "CH01", "CORD01", "RF01", 1, "U1");
        var order2 = OrderTdkModel.CreateFromEmr(
            reg, CreateTestDokter(), CreateTestLayanan(), CreateTestTarif("TRF02"),
            1, "Item 2 yang dihapus", "CH01", "CORD01", "RF01", 2, "U1");

        _orderTdkRepoMock.Setup(x => x.ListDataByChartOrder("CORD01", "RF01"))
            .Returns(new List<OrderTdkModel> { order1, order2 });

        var cmd = new OrderTdkSyncFromEmrCmd(
            ChartId: "CH01",
            ChartOrderId: "CORD01",
            ReffId: "RF01",
            RegId: "REG01",
            LayananId: "LYN01",
            DokterId: "DOK01",
            UserId: "U1",
            Description: "Order SOAP",
            Items: new List<OrderTdkSyncItemInput>
            {
                new(1, "TRF01", "Pemeriksaan Dokter", 1, "Item 1")
            });

        var result = await sut.Handle(cmd, CancellationToken.None);

        result.UpdatedCount.Should().Be(1);
        result.CancelledCount.Should().Be(1);
        order2.StatusOrder.Should().Be(StatusOrderEnum.Cancelled);
        _orderTdkRepoMock.Verify(x => x.SaveChanges(order2), Times.Once);
    }

    [Fact]
    public async Task SyncFromEmr_WhenExistingItemIsExecuted_PreservesAsIsWithoutOverwriting()
    {
        var sut = new OrderTdkSyncFromEmrHandler(
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _orderTdkRepoMock.Object,
            _tglJamProviderMock.Object);

        var reg = CreateTestReg();
        _regRepoMock.Setup(x => x.LoadEntity(It.IsAny<IRegKey>())).Returns(MayBe.From(reg));
        _layananRepoMock.Setup(x => x.LoadEntity(It.IsAny<ILayananKey>())).Returns(MayBe.From(CreateTestLayanan()));
        _ppaRepoMock.Setup(x => x.LoadEntity(It.IsAny<IPpaKey>())).Returns(MayBe.From(CreateTestDokter()));

        var executedOrder = OrderTdkModel.CreateFromEmr(
            reg, CreateTestDokter(), CreateTestLayanan(), CreateTestTarif("TRF01"),
            1, "Item sudah dieksekusi", "CH01", "CORD01", "RF01", 1, "U1");
        executedOrder.Execute("Perawat01", new DateTime(2026, 11, 18, 9, 30, 0));

        _orderTdkRepoMock.Setup(x => x.ListDataByChartOrder("CORD01", "RF01"))
            .Returns(new List<OrderTdkModel> { executedOrder });

        var cmd = new OrderTdkSyncFromEmrCmd(
            ChartId: "CH01",
            ChartOrderId: "CORD01",
            ReffId: "RF01",
            RegId: "REG01",
            LayananId: "LYN01",
            DokterId: "DOK01",
            UserId: "U1",
            Description: "Order SOAP coba ubah item",
            Items: new List<OrderTdkSyncItemInput>
            {
                new(1, "TRF01", "Pemeriksaan Dokter", 5, "Coba ubah Qty jadi 5")
            });

        var result = await sut.Handle(cmd, CancellationToken.None);

        result.UnchangedCount.Should().Be(1);
        result.UpdatedCount.Should().Be(0);
        result.InsertedCount.Should().Be(0);

        executedOrder.StatusOrder.Should().Be(StatusOrderEnum.Executed);
        executedOrder.Qty.Should().Be(1);
        _orderTdkRepoMock.Verify(x => x.SaveChanges(executedOrder), Times.Never);
    }

    [Fact]
    public async Task SyncFromEmr_WhenRegNotActive_ThrowsArgumentException()
    {
        var sut = new OrderTdkSyncFromEmrHandler(
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _orderTdkRepoMock.Object,
            _tglJamProviderMock.Object);

        var reg = CreateTestNonAktifReg();
        _regRepoMock.Setup(x => x.LoadEntity(It.IsAny<IRegKey>())).Returns(MayBe.From(reg));

        var cmd = new OrderTdkSyncFromEmrCmd(
            "CH01", "CORD01", "RF01", "REG01", "LYN01", "DOK01", "U1", "Desc", []);

        var act = async () => await sut.Handle(cmd, CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*tidak aktif*");
    }

    [Fact]
    public async Task SyncFromEmr_WhenTarifIdReplacedOnSameNoUrut_CancelsOldAndInsertsNew()
    {
        var sut = new OrderTdkSyncFromEmrHandler(
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _orderTdkRepoMock.Object,
            _tglJamProviderMock.Object);

        var reg = CreateTestReg();
        _regRepoMock.Setup(x => x.LoadEntity(It.IsAny<IRegKey>())).Returns(MayBe.From(reg));
        _layananRepoMock.Setup(x => x.LoadEntity(It.IsAny<ILayananKey>())).Returns(MayBe.From(CreateTestLayanan()));
        _ppaRepoMock.Setup(x => x.LoadEntity(It.IsAny<IPpaKey>())).Returns(MayBe.From(CreateTestDokter()));
        _tarifRepoMock.Setup(x => x.LoadEntity(It.Is<ITarifKey>(k => k.TarifId == "TRF02")))
            .Returns(MayBe.From(CreateTestTarif("TRF02") with { TarifName = "EKG 12 Lead" }));

        var oldOrder = OrderTdkModel.CreateFromEmr(
            reg, CreateTestDokter(), CreateTestLayanan(), CreateTestTarif("TRF01"),
            qty: 1, keterangan: "Tarif lama", chartId: "CH01", chartOrderId: "CORD01", reffId: "RF01",
            noUrut: 1, userId: "U1", orderedAt: new DateTime(2026, 11, 18, 9, 0, 0));

        _orderTdkRepoMock.Setup(x => x.ListDataByChartOrder("CORD01", "RF01"))
            .Returns(new List<OrderTdkModel> { oldOrder });

        var cmd = new OrderTdkSyncFromEmrCmd(
            ChartId: "CH01",
            ChartOrderId: "CORD01",
            ReffId: "RF01",
            RegId: "REG01",
            LayananId: "LYN01",
            DokterId: "DOK01",
            UserId: "U2",
            Description: "Ganti tarif pada NoUrut 1",
            Items: new List<OrderTdkSyncItemInput>
            {
                new(1, "TRF02", "EKG 12 Lead", 1, "Tarif pengganti")
            });

        var result = await sut.Handle(cmd, CancellationToken.None);

        result.InsertedCount.Should().Be(1);
        result.UpdatedCount.Should().Be(0);
        result.CancelledCount.Should().Be(1);
        result.UnchangedCount.Should().Be(0);
        result.ActiveOrderTdkIds.Should().HaveCount(1);

        oldOrder.StatusOrder.Should().Be(StatusOrderEnum.Cancelled);
        _orderTdkRepoMock.Verify(x => x.SaveChanges(oldOrder), Times.Once);
        _orderTdkRepoMock.Verify(x => x.SaveChanges(It.Is<OrderTdkModel>(o =>
            o.Tarif.TarifId == "TRF02" &&
            o.NoUrut == 1 &&
            o.StatusOrder == StatusOrderEnum.Ordered)), Times.Once);
    }

    [Fact]
    public async Task SyncFromEmr_WhenTarifIdMatchesCaseInsensitiveWithWhitespace_UpdatesExistingOrderedItem()
    {
        var sut = new OrderTdkSyncFromEmrHandler(
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _orderTdkRepoMock.Object,
            _tglJamProviderMock.Object);

        var reg = CreateTestReg();
        _regRepoMock.Setup(x => x.LoadEntity(It.IsAny<IRegKey>())).Returns(MayBe.From(reg));
        _layananRepoMock.Setup(x => x.LoadEntity(It.IsAny<ILayananKey>())).Returns(MayBe.From(CreateTestLayanan()));
        _ppaRepoMock.Setup(x => x.LoadEntity(It.IsAny<IPpaKey>())).Returns(MayBe.From(CreateTestDokter()));

        var existingOrder = OrderTdkModel.CreateFromEmr(
            reg, CreateTestDokter(), CreateTestLayanan(), CreateTestTarif("TRF01"),
            qty: 1, keterangan: "Awal", chartId: "CH01", chartOrderId: "CORD01", reffId: "RF01",
            noUrut: 1, userId: "U1", orderedAt: new DateTime(2026, 11, 18, 9, 0, 0));

        _orderTdkRepoMock.Setup(x => x.ListDataByChartOrder("CORD01", "RF01"))
            .Returns(new List<OrderTdkModel> { existingOrder });

        var cmd = new OrderTdkSyncFromEmrCmd(
            ChartId: "CH01",
            ChartOrderId: "CORD01",
            ReffId: "RF01",
            RegId: "REG01",
            LayananId: "LYN01",
            DokterId: "DOK01",
            UserId: "U2",
            Description: "Update qty",
            Items: new List<OrderTdkSyncItemInput>
            {
                new(2, " trf01 ", "Pemeriksaan Dokter", 3, "Qty diperbarui")
            });

        var result = await sut.Handle(cmd, CancellationToken.None);

        result.InsertedCount.Should().Be(0);
        result.UpdatedCount.Should().Be(1);
        result.CancelledCount.Should().Be(0);
        existingOrder.Qty.Should().Be(3);
        existingOrder.FreeTextOrder.Should().Be("Qty diperbarui");
    }

    [Fact]
    public async Task SyncFromEmr_WhenExecutedItemHasSameNoUrutAsNewTarifId_PreservesExecutedAndInsertsNew()
    {
        var sut = new OrderTdkSyncFromEmrHandler(
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _orderTdkRepoMock.Object,
            _tglJamProviderMock.Object);

        var reg = CreateTestReg();
        _regRepoMock.Setup(x => x.LoadEntity(It.IsAny<IRegKey>())).Returns(MayBe.From(reg));
        _layananRepoMock.Setup(x => x.LoadEntity(It.IsAny<ILayananKey>())).Returns(MayBe.From(CreateTestLayanan()));
        _ppaRepoMock.Setup(x => x.LoadEntity(It.IsAny<IPpaKey>())).Returns(MayBe.From(CreateTestDokter()));
        _tarifRepoMock.Setup(x => x.LoadEntity(It.Is<ITarifKey>(k => k.TarifId == "TRF02")))
            .Returns(MayBe.From(CreateTestTarif("TRF02") with { TarifName = "EKG 12 Lead" }));

        var executedOrder = OrderTdkModel.CreateFromEmr(
            reg, CreateTestDokter(), CreateTestLayanan(), CreateTestTarif("TRF01"),
            1, "Sudah dieksekusi", "CH01", "CORD01", "RF01", 1, "U1");
        executedOrder.Execute("Perawat01", new DateTime(2026, 11, 18, 9, 30, 0));

        _orderTdkRepoMock.Setup(x => x.ListDataByChartOrder("CORD01", "RF01"))
            .Returns(new List<OrderTdkModel> { executedOrder });

        var cmd = new OrderTdkSyncFromEmrCmd(
            ChartId: "CH01",
            ChartOrderId: "CORD01",
            ReffId: "RF01",
            RegId: "REG01",
            LayananId: "LYN01",
            DokterId: "DOK01",
            UserId: "U2",
            Description: "Tambah tarif baru di NoUrut 1",
            Items: new List<OrderTdkSyncItemInput>
            {
                new(1, "TRF02", "EKG 12 Lead", 1, "Tarif baru")
            });

        var result = await sut.Handle(cmd, CancellationToken.None);

        result.InsertedCount.Should().Be(1);
        result.UnchangedCount.Should().Be(1);
        result.CancelledCount.Should().Be(0);
        executedOrder.StatusOrder.Should().Be(StatusOrderEnum.Executed);
        _orderTdkRepoMock.Verify(x => x.SaveChanges(executedOrder), Times.Never);
    }

    [Fact]
    public async Task SyncFromEmr_WhenTarifNameIsNullAndKeteranganFilled_InsertsUsingKeteranganAsFreeText()
    {
        var sut = new OrderTdkSyncFromEmrHandler(
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _orderTdkRepoMock.Object,
            _tglJamProviderMock.Object);

        var reg = CreateTestReg();
        _regRepoMock.Setup(x => x.LoadEntity(It.IsAny<IRegKey>())).Returns(MayBe.From(reg));
        _layananRepoMock.Setup(x => x.LoadEntity(It.IsAny<ILayananKey>())).Returns(MayBe.From(CreateTestLayanan()));
        _ppaRepoMock.Setup(x => x.LoadEntity(It.IsAny<IPpaKey>())).Returns(MayBe.From(CreateTestDokter()));
        _tarifRepoMock.Setup(x => x.LoadEntity(It.IsAny<ITarifKey>())).Returns(MayBe.From(CreateTestTarif()));
        _orderTdkRepoMock.Setup(x => x.ListDataByChartOrder("CORD01", "RF01")).Returns(new List<OrderTdkModel>());

        var cmd = new OrderTdkSyncFromEmrCmd(
            ChartId: "CH01",
            ChartOrderId: "CORD01",
            ReffId: "RF01",
            RegId: "REG01",
            LayananId: "LYN01",
            DokterId: "DOK01",
            UserId: "U1",
            Description: "Order SOAP",
            Items: new List<OrderTdkSyncItemInput>
            {
                new(1, "TRF01", null, 1, "Cek rutin")
            });

        var result = await sut.Handle(cmd, CancellationToken.None);

        result.InsertedCount.Should().Be(1);
        _orderTdkRepoMock.Verify(x => x.SaveChanges(It.Is<OrderTdkModel>(o =>
            o.Tarif.TarifId == "TRF01" &&
            o.FreeTextOrder == "Cek rutin" &&
            o.StatusOrder == StatusOrderEnum.Ordered)), Times.Once);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task SyncFromEmr_WhenTarifNameIsNullAndKeteranganEmpty_InsertsWithFallbackDash(string? keterangan)
    {
        var sut = new OrderTdkSyncFromEmrHandler(
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _orderTdkRepoMock.Object,
            _tglJamProviderMock.Object);

        var reg = CreateTestReg();
        _regRepoMock.Setup(x => x.LoadEntity(It.IsAny<IRegKey>())).Returns(MayBe.From(reg));
        _layananRepoMock.Setup(x => x.LoadEntity(It.IsAny<ILayananKey>())).Returns(MayBe.From(CreateTestLayanan()));
        _ppaRepoMock.Setup(x => x.LoadEntity(It.IsAny<IPpaKey>())).Returns(MayBe.From(CreateTestDokter()));
        _tarifRepoMock.Setup(x => x.LoadEntity(It.IsAny<ITarifKey>())).Returns(MayBe.From(CreateTestTarif()));
        _orderTdkRepoMock.Setup(x => x.ListDataByChartOrder("CORD01", "RF01")).Returns(new List<OrderTdkModel>());

        var cmd = new OrderTdkSyncFromEmrCmd(
            ChartId: "CH01",
            ChartOrderId: "CORD01",
            ReffId: "RF01",
            RegId: "REG01",
            LayananId: "LYN01",
            DokterId: "DOK01",
            UserId: "U1",
            Description: "Order SOAP",
            Items: new List<OrderTdkSyncItemInput>
            {
                new(1, "TRF01", null, 1, keterangan!)
            });

        var result = await sut.Handle(cmd, CancellationToken.None);

        result.InsertedCount.Should().Be(1);
        _orderTdkRepoMock.Verify(x => x.SaveChanges(It.Is<OrderTdkModel>(o =>
            o.Tarif.TarifId == "TRF01" &&
            o.FreeTextOrder == "-" &&
            o.StatusOrder == StatusOrderEnum.Ordered)), Times.Once);
    }

    [Fact]
    public void OrderTdkSyncItemInput_WhenTarifNameIsNull_DoesNotReportRequiredValidationError()
    {
        var item = new OrderTdkSyncItemInput(1, "TRF01", null, 1, "Cek rutin");
        var validationResults = new List<ValidationResult>();

        var isValid = Validator.TryValidateObject(
            item,
            new ValidationContext(item),
            validationResults,
            validateAllProperties: true);

        isValid.Should().BeTrue();
        validationResults.Should().NotContain(r =>
            r.ErrorMessage != null &&
            r.ErrorMessage.Contains("The TarifName field is required."));

        var tarifNameProp = typeof(OrderTdkSyncItemInput).GetProperty(nameof(OrderTdkSyncItemInput.TarifName))!;
        var nullability = new NullabilityInfoContext().Create(tarifNameProp);
        nullability.ReadState.Should().Be(NullabilityState.Nullable);
    }

    #endregion

    #region OrderTdkCancelByEmrHandler Tests

    [Fact]
    public async Task CancelByEmr_WhenOrdersExist_CancelsOnlyOrderedStatus()
    {
        var sut = new OrderTdkCancelByEmrHandler(_orderTdkRepoMock.Object, _tglJamProviderMock.Object);
        var reg = CreateTestReg();

        var order1 = OrderTdkModel.CreateFromEmr(
            reg, CreateTestDokter(), CreateTestLayanan(), CreateTestTarif("TRF01"),
            1, "Item 1", "CH01", "CORD01", "RF01", 1, "U1");
        var order2 = OrderTdkModel.CreateFromEmr(
            reg, CreateTestDokter(), CreateTestLayanan(), CreateTestTarif("TRF02"),
            1, "Item 2", "CH01", "CORD01", "RF01", 2, "U1");
        order2.Execute("P1", new DateTime(2026, 11, 18, 9, 30, 0));

        _orderTdkRepoMock.Setup(x => x.ListDataByChartOrder("CORD01", "RF01"))
            .Returns(new List<OrderTdkModel> { order1, order2 });

        var cmd = new OrderTdkCancelByEmrCmd("CORD01", "RF01", "Dokter01");

        var result = await sut.Handle(cmd, CancellationToken.None);

        result.CancelledCount.Should().Be(1);
        result.UnchangedCount.Should().Be(1);
        result.CancelledOrderTdkIds.Should().Contain(order1.OrderTdkId);

        order1.StatusOrder.Should().Be(StatusOrderEnum.Cancelled);
        order1.AuditTrail.Voided.UserId.Should().Be("Dokter01");
        order2.StatusOrder.Should().Be(StatusOrderEnum.Executed);

        _orderTdkRepoMock.Verify(x => x.SaveChanges(order1), Times.Once);
        _orderTdkRepoMock.Verify(x => x.SaveChanges(order2), Times.Never);
    }

    [Fact]
    public async Task CancelByEmr_WhenBothKeysEmpty_ThrowsArgumentException()
    {
        var sut = new OrderTdkCancelByEmrHandler(_orderTdkRepoMock.Object, _tglJamProviderMock.Object);
        var cmd = new OrderTdkCancelByEmrCmd("", "", "U1");

        var act = async () => await sut.Handle(cmd, CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*harus diisi*");
    }

    #endregion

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
    public async Task ListQuery_WhenOrdersExist_ReturnsEnrichedListWithNilaiTarifIdAndTindakanId()
    {
        var sut = new OrderTdkListHandler(
            _orderTdkRepoMock.Object,
            _tdkRepoMock.Object,
            _regRepoMock.Object,
            _jaminanRepoMock.Object,
            _nilaiTarifRepoMock.Object);

        var reg = CreateTestReg("REG01");
        _regRepoMock.Setup(x => x.LoadEntity(It.IsAny<IRegKey>())).Returns(MayBe.From(reg));

        var order1 = OrderTdkModel.CreateFromEmr(
            reg, CreateTestDokter(), CreateTestLayanan(), CreateTestTarif("TRF01"),
            1, "Pemeriksaan", "CH01", "CORD01", "RF01", 1, "U1");

        var order2 = OrderTdkModel.CreateFromEmr(
            reg, CreateTestDokter(), CreateTestLayanan(), CreateTestTarif("TRF02"),
            1, "EKG", "CH01", "CORD01", "RF01", 2, "U1");
        order2.Execute("P1", new DateTime(2026, 11, 18, 9, 30, 0));

        _orderTdkRepoMock.Setup(x => x.ListData(It.IsAny<IRegKey>()))
            .Returns(new List<OrderTdkModel> { order1, order2 });

        var tdkView = new TindakanView(
            "TDK001", new DateTime(2026, 11, 18, 9, 30, 0), order2.OrderTdkId,
            reg.ToReff(), LayananType.Default.ToReff(), CreateTestTarif("TRF02").ToReff());

        _tdkRepoMock.Setup(x => x.ListData(It.IsAny<IRegKey>()))
            .Returns(new List<TindakanView> { tdkView });

        _jaminanRepoMock.Setup(x => x.LoadEntity(It.IsAny<IJaminanKey>()))
            .Returns(MayBe.From(JaminanType.Umum));

        var nilaiTarif1 = new NilaiTarifType("NT-01", "TRF01", "Pemeriksaan",
            TipeTarifType.Default.ToReff(), KelasType.Default.ToReff(), 100000m, []);
        _nilaiTarifRepoMock.Setup(x => x.LoadEntity(It.Is<INilaiTarifCompositKey>(k => k.TarifId == "TRF01")))
            .Returns(MayBe.From(nilaiTarif1));

        var query = new OrderTdkListQuery("REG01");

        var result = (await sut.Handle(query, CancellationToken.None)).ToList();

        result.Should().HaveCount(2);

        var res1 = result.First(x => x.OrderTdkId == order1.OrderTdkId);
        res1.StatusOrder.Should().Be(0);
        res1.StatusOrderName.Should().Be("Ordered");
        res1.TindakanId.Should().BeEmpty();
        res1.NilaiTarifId.Should().Be("NT-01");
        res1.ChartOrderId.Should().Be("CORD01");
        res1.ReffId.Should().Be("RF01");

        var res2 = result.First(x => x.OrderTdkId == order2.OrderTdkId);
        res2.StatusOrder.Should().Be(1);
        res2.StatusOrderName.Should().Be("Executed");
        res2.TindakanId.Should().Be("TDK001");
    }

    [Fact]
    public async Task ListQuery_WhenFilteredByLayanan_ReturnsOnlyMatchingLayananOrders()
    {
        var sut = new OrderTdkListHandler(
            _orderTdkRepoMock.Object,
            _tdkRepoMock.Object,
            _regRepoMock.Object,
            _jaminanRepoMock.Object,
            _nilaiTarifRepoMock.Object);

        var reg = CreateTestReg("REG01");
        _regRepoMock.Setup(x => x.LoadEntity(It.IsAny<IRegKey>())).Returns(MayBe.From(reg));

        var order1 = OrderTdkModel.CreateFromEmr(
            reg, CreateTestDokter(), CreateTestLayanan(), CreateTestTarif("TRF01"),
            1, "Pemeriksaan", "CH01", "CORD01", "RF01", 1, "U1");

        _orderTdkRepoMock.Setup(x => x.ListData(It.IsAny<IRegKey>()))
            .Returns(new List<OrderTdkModel> { order1 });
        _tdkRepoMock.Setup(x => x.ListData(It.IsAny<IRegKey>()))
            .Returns(new List<TindakanView>());
        _jaminanRepoMock.Setup(x => x.LoadEntity(It.IsAny<IJaminanKey>()))
            .Returns(MayBe.From(JaminanType.Umum));

        // Query with different LayananId
        var query = new OrderTdkListQuery("REG01", "LYN_OTHER");
        var result = (await sut.Handle(query, CancellationToken.None)).ToList();

        result.Should().BeEmpty();
    }

    #endregion
}
