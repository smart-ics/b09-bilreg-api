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
using Bilreg.Application.Shared.BillingLockFeature;
using Bilreg.Application.Shared.EmrOrderImpleFeature;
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
using Bilreg.Domain.Shared.EmrOrderImpleFeature;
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
    private readonly Mock<IEmrOrderTdkGateway> _emrOrderTdkGatewayMock = new();
    private readonly Mock<IEmrOrderImpleOutboundEnqueueService> _emrOrderImpleEnqueueMock = new();
    private readonly Mock<IRegRepo> _regRepoMock = new();
    private readonly Mock<ILayananRepo> _layananRepoMock = new();
    private readonly Mock<INilaiTarifRepo> _nilaiTarifRepoMock = new();
    private readonly Mock<IKomponenRepo> _komponenRepoMock = new();
    private readonly Mock<IPpaRepo> _ppaRepoMock = new();
    private readonly Mock<ITarifRepo> _tarifRepoMock = new();
    private readonly Mock<IJaminanRepo> _jaminanRepoMock = new();
    private readonly Mock<ITrsBillingRepo> _trsBillingRepoMock = new();
    private readonly Mock<IAddBillAppService> _addBillAppServiceMock = new();
    private readonly Mock<IMapJaminanJkRepo> _mapJaminanJkRepoMock = new();
    private readonly Mock<IJurnalRepo> _jurnalRepoMock = new();
    private readonly Mock<ITglJamProvider> _tglJamProviderMock = new();
    private readonly Mock<IOrderTdkExecutionLock> _orderTdkExecutionLockMock = new();
    private readonly Mock<IAsyncDisposable> _lockHandleMock = new();

    private readonly TdkCreateTindakanByOrderHandler _sut;

    public TdkCreateTindakanByOrderHandlerTest()
    {
        _orderTdkExecutionLockMock
            .Setup(x => x.TryAcquireAsync(It.IsAny<string>(), It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(_lockHandleMock.Object);

        _tindakanRepoMock
            .Setup(x => x.ListActiveOrderItemIds(It.IsAny<string>()))
            .Returns([]);

        _sut = new TdkCreateTindakanByOrderHandler(
            _tindakanRepoMock.Object,
            _emrOrderTdkGatewayMock.Object,
            _emrOrderImpleEnqueueMock.Object,
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _nilaiTarifRepoMock.Object,
            _komponenRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _jaminanRepoMock.Object,
            _trsBillingRepoMock.Object,
            _addBillAppServiceMock.Object,
            _mapJaminanJkRepoMock.Object,
            _jurnalRepoMock.Object,
            _tglJamProviderMock.Object,
            new NullBillingLockValidationService(),
            orderTdkExecutionLock: _orderTdkExecutionLockMock.Object);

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
        _nilaiTarifRepoMock.Setup(x => x.LoadEntity(It.Is<INilaiTarifKey>(k => k.NilaiTarifId == nilaiTarifId)))
            .Returns(MayBe.From(nilaiTarif));
        _nilaiTarifRepoMock.Setup(x => x.LoadFirstActiveRate(It.Is<ITarifKey>(k => k.TarifId == tarifId)))
            .Returns(MayBe.From(nilaiTarif));
        _tarifRepoMock.Setup(x => x.LoadEntity(It.Is<ITarifKey>(k => k.TarifId == tarifId))).Returns(MayBe.From(tarif));
        _jaminanRepoMock.Setup(x => x.LoadEntity(It.Is<IJaminanKey>(k => k.JaminanId == jaminanId))).Returns(MayBe.From(jaminan));
        _komponenRepoMock.Setup(x => x.ListData(It.IsAny<IEnumerable<IKomponenKey>>())).Returns([komp]);
        _ppaRepoMock.Setup(x => x.LoadEntity(It.Is<IPpaKey>(k => k.PpaId == ppaId))).Returns(MayBe.From(ppa));

        _addBillAppServiceMock
            .Setup(x => x.FromTindakan(
                It.IsAny<TindakanModel>(),
                It.IsAny<RegModel>(),
                It.IsAny<TarifType>(),
                It.IsAny<JaminanType>(),
                It.IsAny<IEnumerable<KomponenType>>(),
                It.IsAny<DateTime>()))
            .Returns((TindakanModel tdk, RegModel _, TarifType _, JaminanType _, IEnumerable<KomponenType> _, DateTime _) =>
                TrsBillType.Default with { TrsBillingId = tdk.TindakanId });
    }

    private static EmrOrderTdkDto CreateEmrOrder(
        string chartId = "CH-01",
        string chartOrderId = "CO-01",
        string regId = "REG-01",
        string lynId = "LYN-01",
        string ppaId = "PPA-01",
        params EmrOrderTdkItemDto[] items) => new()
        {
            ChartId = chartId,
            ChartOrderId = chartOrderId,
            RegId = regId,
            LayananId = lynId,
            DokterId = ppaId,
            DokterName = "dr. Budi",
            TglJam = new DateTime(2026, 10, 16, 9, 30, 0),
            Items = items.ToList()
        };

    [Fact]
    public async Task GivenValidOrderWithPendingItems_WhenExecute_ThenClaimsSynchronouslyAndSavesTindakanWithOrderTdkId()
    {
        // Arrange
        SetupBasicMasterData();
        var order = CreateEmrOrder(items:
        [
            new EmrOrderTdkItemDto { ChartOrderItemId = "COI-01", TarifId = "TRF-01", TarifName = "Pemeriksaan Dokter", Qty = 1, ImpleId = "" },
            new EmrOrderTdkItemDto { ChartOrderItemId = "COI-02", TarifId = "TRF-01", TarifName = "Pemeriksaan Dokter", Qty = 2, ImpleId = "TDK-EXISTING" }
        ]);

        _emrOrderTdkGatewayMock
            .Setup(x => x.GetByChartAsync("CH-01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkQueryResult(true, [order]));

        IReadOnlyCollection<EmrOrderTdkClaimItemReq>? capturedClaimItems = null;
        _emrOrderTdkGatewayMock
            .Setup(x => x.ClaimAsync("CH-01", "CO-01", It.IsAny<IReadOnlyCollection<EmrOrderTdkClaimItemReq>>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, IReadOnlyCollection<EmrOrderTdkClaimItemReq>, CancellationToken>((_, _, items, _) => capturedClaimItems = items)
            .ReturnsAsync(new EmrOrderTdkClaimResult(EmrOrderTdkClaimStatus.Success));

        var req = new TdkCreateTindakanByOrderReq("REG-01", "LYN-01", "CH-01", "CO-01", "USER-01");

        // Act
        var result = await _sut.Handle(req, CancellationToken.None);

        // Assert
        var createdIds = result.ListTindakanId.ToList();
        createdIds.Should().HaveCount(1);
        createdIds[0].Length.Should().BeLessThanOrEqualTo(10);

        capturedClaimItems.Should().NotBeNull();
        capturedClaimItems!.Should().HaveCount(1);
        capturedClaimItems.Single().ChartOrderItemId.Should().Be("COI-01");
        capturedClaimItems.Single().ImpleId.Should().Be(createdIds[0]);

        _tindakanRepoMock.Verify(x => x.SaveChanges(It.Is<TindakanModel>(t =>
            t.TindakanId == createdIds[0] &&
            t.OrderTindakanId == "COI-01" &&
            t.Qty == 1)), Times.Once);
        _trsBillingRepoMock.Verify(x => x.SaveChanges(It.IsAny<TrsBillType>()), Times.Once);
        _jurnalRepoMock.Verify(x => x.SaveChanges(It.IsAny<JurnalType>()), Times.Once);
    }

    [Fact]
    public async Task GivenAllItemsAlreadyImplemented_WhenExecute_ThenReturnsEmptyWithoutClaimOrBilling()
    {
        // Arrange
        SetupBasicMasterData();
        var order = CreateEmrOrder(items:
        [
            new EmrOrderTdkItemDto { ChartOrderItemId = "COI-01", TarifId = "TRF-01", TarifName = "Pemeriksaan Dokter", Qty = 1, ImpleId = "TDK-001" }
        ]);

        _emrOrderTdkGatewayMock
            .Setup(x => x.GetByChartAsync("CH-01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkQueryResult(true, [order]));

        var req = new TdkCreateTindakanByOrderReq("REG-01", "LYN-01", "CH-01", "CO-01", "USER-01");

        // Act
        var result = await _sut.Handle(req, CancellationToken.None);

        // Assert
        result.ListTindakanId.Should().BeEmpty();
        _emrOrderTdkGatewayMock.Verify(x => x.ClaimAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IReadOnlyCollection<EmrOrderTdkClaimItemReq>>(), It.IsAny<CancellationToken>()), Times.Never);
        _tindakanRepoMock.Verify(x => x.SaveChanges(It.IsAny<TindakanModel>()), Times.Never);
        _trsBillingRepoMock.Verify(x => x.SaveChanges(It.IsAny<TrsBillType>()), Times.Never);
    }

    [Theory]
    [InlineData(EmrOrderTdkClaimStatus.Conflict)]
    [InlineData(EmrOrderTdkClaimStatus.NetworkOrTimeoutError)]
    public async Task GivenEmr25ClaimFails_WhenExecute_ThenAbortsWithoutWritingTindakanOrBilling(EmrOrderTdkClaimStatus status)
    {
        // Arrange
        SetupBasicMasterData();
        var order = CreateEmrOrder(items:
        [
            new EmrOrderTdkItemDto { ChartOrderItemId = "COI-01", TarifId = "TRF-01", TarifName = "Pemeriksaan Dokter", Qty = 1, ImpleId = "" }
        ]);

        _emrOrderTdkGatewayMock
            .Setup(x => x.GetByChartAsync("CH-01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkQueryResult(true, [order]));

        _emrOrderTdkGatewayMock
            .Setup(x => x.ClaimAsync("CH-01", "CO-01", It.IsAny<IReadOnlyCollection<EmrOrderTdkClaimItemReq>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkClaimResult(status, "EMR25 error"));

        var req = new TdkCreateTindakanByOrderReq("REG-01", "LYN-01", "CH-01", "CO-01", "USER-01");

        // Act
        var act = () => _sut.Handle(req, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
        _tindakanRepoMock.Verify(x => x.SaveChanges(It.IsAny<TindakanModel>()), Times.Never);
        _trsBillingRepoMock.Verify(x => x.SaveChanges(It.IsAny<TrsBillType>()), Times.Never);
        _jurnalRepoMock.Verify(x => x.SaveChanges(It.IsAny<JurnalType>()), Times.Never);
    }

    [Fact]
    public async Task GivenBilregDbFailurePostClaim_WhenSyncCompensationSucceeds_ThenCallsDeleteImplementationAndDoesNotEnqueue()
    {
        // Arrange
        SetupBasicMasterData();
        var order = CreateEmrOrder(items:
        [
            new EmrOrderTdkItemDto { ChartOrderItemId = "COI-01", TarifId = "TRF-01", TarifName = "Pemeriksaan Dokter", Qty = 1, ImpleId = "" }
        ]);

        _emrOrderTdkGatewayMock
            .Setup(x => x.GetByChartAsync("CH-01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkQueryResult(true, [order]));

        _emrOrderTdkGatewayMock
            .Setup(x => x.ClaimAsync("CH-01", "CO-01", It.IsAny<IReadOnlyCollection<EmrOrderTdkClaimItemReq>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkClaimResult(EmrOrderTdkClaimStatus.Success));

        _tindakanRepoMock
            .Setup(x => x.SaveChanges(It.IsAny<TindakanModel>()))
            .Throws(new InvalidOperationException("SQL deadlock"));

        _emrOrderTdkGatewayMock
            .Setup(x => x.DeleteImplementationAsync(It.IsAny<string>(), "COI-01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkDeleteResult(true));

        var req = new TdkCreateTindakanByOrderReq("REG-01", "LYN-01", "CH-01", "CO-01", "USER-01");

        // Act
        var act = () => _sut.Handle(req, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("SQL deadlock");
        _emrOrderTdkGatewayMock.Verify(x => x.DeleteImplementationAsync(It.Is<string>(id => id.Length <= 10), "COI-01", It.IsAny<CancellationToken>()), Times.Once);
        _emrOrderImpleEnqueueMock.Verify(x => x.EnqueueDelete(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task GivenBilregDbFailurePostClaim_WhenSyncCompensationFails_ThenEnqueuesDeleteToOutboundQueue()
    {
        // Arrange
        SetupBasicMasterData();
        var order = CreateEmrOrder(items:
        [
            new EmrOrderTdkItemDto { ChartOrderItemId = "COI-01", TarifId = "TRF-01", TarifName = "Pemeriksaan Dokter", Qty = 1, ImpleId = "" }
        ]);

        _emrOrderTdkGatewayMock
            .Setup(x => x.GetByChartAsync("CH-01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkQueryResult(true, [order]));

        _emrOrderTdkGatewayMock
            .Setup(x => x.ClaimAsync("CH-01", "CO-01", It.IsAny<IReadOnlyCollection<EmrOrderTdkClaimItemReq>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkClaimResult(EmrOrderTdkClaimStatus.Success));

        _tindakanRepoMock
            .Setup(x => x.SaveChanges(It.IsAny<TindakanModel>()))
            .Throws(new InvalidOperationException("SQL timeout"));

        _emrOrderTdkGatewayMock
            .Setup(x => x.DeleteImplementationAsync(It.IsAny<string>(), "COI-01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkDeleteResult(false, "EMR25 unreachable"));

        var req = new TdkCreateTindakanByOrderReq("REG-01", "LYN-01", "CH-01", "CO-01", "USER-01");

        // Act
        var act = () => _sut.Handle(req, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("SQL timeout");
        _emrOrderTdkGatewayMock.Verify(x => x.DeleteImplementationAsync(It.IsAny<string>(), "COI-01", It.IsAny<CancellationToken>()), Times.Once);
        _emrOrderImpleEnqueueMock.Verify(x => x.EnqueueDelete("REG-01", "COI-01", It.Is<string>(id => id.Length <= 10), EmrOrderImpleOutboundQueueModel.DefaultMaxRetryCount, It.IsAny<DateTime>()), Times.Once);
    }

    [Fact]
    public async Task GivenOrderCommitted_WhenExecute_ThenPublishesTimelineRefreshHint()
    {
        // Arrange
        SetupBasicMasterData();
        var order = CreateEmrOrder(items:
        [
            new EmrOrderTdkItemDto { ChartOrderItemId = "COI-01", TarifId = "TRF-01", TarifName = "Pemeriksaan Dokter", Qty = 1, ImpleId = "" }
        ]);

        _emrOrderTdkGatewayMock
            .Setup(x => x.GetByChartAsync("CH-01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkQueryResult(true, [order]));

        _emrOrderTdkGatewayMock
            .Setup(x => x.ClaimAsync("CH-01", "CO-01", It.IsAny<IReadOnlyCollection<EmrOrderTdkClaimItemReq>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkClaimResult(EmrOrderTdkClaimStatus.Success));

        var publisherMock = new Mock<ITindakanTimelineRefreshPublisher>();
        var sutWithPublisher = new TdkCreateTindakanByOrderHandler(
            _tindakanRepoMock.Object,
            _emrOrderTdkGatewayMock.Object,
            _emrOrderImpleEnqueueMock.Object,
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _nilaiTarifRepoMock.Object,
            _komponenRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _jaminanRepoMock.Object,
            _trsBillingRepoMock.Object,
            _addBillAppServiceMock.Object,
            _mapJaminanJkRepoMock.Object,
            _jurnalRepoMock.Object,
            _tglJamProviderMock.Object,
            new NullBillingLockValidationService(),
            timelineRefreshPublisher: publisherMock.Object);

        var req = new TdkCreateTindakanByOrderReq("REG-01", "LYN-01", "CH-01", "CO-01", "USER-01");

        // Act
        await sutWithPublisher.Handle(req, CancellationToken.None);

        // Assert
        publisherMock.Verify(
            x => x.PublishRefreshHint("REG-01", "LYN-01", "OrderExecuted", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GivenItemAlreadyActiveInBilreg_WhenExecute_ThenSkipsClaimAndSaveChangesAndReleasesLock()
    {
        // Arrange
        SetupBasicMasterData();
        var order = CreateEmrOrder(items:
        [
            new EmrOrderTdkItemDto { ChartOrderItemId = "COI-01", TarifId = "TRF-01", TarifName = "Pemeriksaan Dokter", Qty = 1, ImpleId = "" }
        ]);

        _emrOrderTdkGatewayMock
            .Setup(x => x.GetByChartAsync("CH-01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkQueryResult(true, [order]));

        _tindakanRepoMock
            .Setup(x => x.ListActiveOrderItemIds("REG-01"))
            .Returns(["COI-01"]);

        var req = new TdkCreateTindakanByOrderReq("REG-01", "LYN-01", "CH-01", "CO-01", "USER-01");

        // Act
        var resp = await _sut.Handle(req, CancellationToken.None);

        // Assert
        resp.ListTindakanId.Should().BeEmpty();
        _orderTdkExecutionLockMock.Verify(
            x => x.TryAcquireAsync("CO-01", It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()),
            Times.Once);
        _lockHandleMock.Verify(x => x.DisposeAsync(), Times.Once);
        _emrOrderTdkGatewayMock.Verify(
            x => x.ClaimAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IReadOnlyCollection<EmrOrderTdkClaimItemReq>>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _tindakanRepoMock.Verify(x => x.SaveChanges(It.IsAny<TindakanModel>()), Times.Never);
        _trsBillingRepoMock.Verify(x => x.SaveChanges(It.IsAny<TrsBillType>()), Times.Never);
        _jurnalRepoMock.Verify(x => x.SaveChanges(It.IsAny<JurnalType>()), Times.Never);
    }

    [Fact]
    public async Task GivenVoidedItemOnly_WhenManualExecute_ThenClaimsAndSavesTindakan()
    {
        // Arrange
        SetupBasicMasterData();
        var order = CreateEmrOrder(items:
        [
            new EmrOrderTdkItemDto { ChartOrderItemId = "COI-VOID", TarifId = "TRF-01", TarifName = "Pemeriksaan Dokter", Qty = 1, ImpleId = "" }
        ]);

        _emrOrderTdkGatewayMock
            .Setup(x => x.GetByChartAsync("CH-01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkQueryResult(true, [order]));

        // ListPriorOrderItemIds includes voided items, but ListActiveOrderItemIds returns empty.
        _tindakanRepoMock
            .Setup(x => x.ListPriorOrderItemIds("REG-01"))
            .Returns(["COI-VOID"]);
        _tindakanRepoMock
            .Setup(x => x.ListActiveOrderItemIds("REG-01"))
            .Returns([]);

        _emrOrderTdkGatewayMock
            .Setup(x => x.ClaimAsync("CH-01", "CO-01", It.IsAny<IReadOnlyCollection<EmrOrderTdkClaimItemReq>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkClaimResult(EmrOrderTdkClaimStatus.Success));

        var req = new TdkCreateTindakanByOrderReq("REG-01", "LYN-01", "CH-01", "CO-01", "USER-01");

        // Act
        var resp = await _sut.Handle(req, CancellationToken.None);

        // Assert
        resp.ListTindakanId.Should().HaveCount(1);
        _emrOrderTdkGatewayMock.Verify(
            x => x.ClaimAsync("CH-01", "CO-01", It.Is<IReadOnlyCollection<EmrOrderTdkClaimItemReq>>(c => c.Count == 1), It.IsAny<CancellationToken>()),
            Times.Once);
        _tindakanRepoMock.Verify(x => x.SaveChanges(It.IsAny<TindakanModel>()), Times.Once);
        _lockHandleMock.Verify(x => x.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task GivenExecutionLockTimeout_WhenExecute_ThenThrowsTimeoutExceptionWithoutCallingGatewayOrRepo()
    {
        // Arrange
        _orderTdkExecutionLockMock
            .Setup(x => x.TryAcquireAsync("CO-01", It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IAsyncDisposable?)null);

        var req = new TdkCreateTindakanByOrderReq("REG-01", "LYN-01", "CH-01", "CO-01", "USER-01");

        // Act
        var act = () => _sut.Handle(req, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<TimeoutException>();
        _emrOrderTdkGatewayMock.Verify(x => x.GetByChartAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _emrOrderTdkGatewayMock.Verify(
            x => x.ClaimAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IReadOnlyCollection<EmrOrderTdkClaimItemReq>>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _tindakanRepoMock.Verify(x => x.SaveChanges(It.IsAny<TindakanModel>()), Times.Never);
    }
}
