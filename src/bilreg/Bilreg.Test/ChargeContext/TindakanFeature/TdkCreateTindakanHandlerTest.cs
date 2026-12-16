using Bilreg.Application.AccountingContext.JurnalFeature;
using Bilreg.Application.AccountingContext.JurnalFeature.JkAgg;
using Bilreg.Application.AdmisiContext.JaminanFeature.JaminanAgg;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.AdmisiContext.PpaFeature;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.ChargeContext.TarifFeature;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.ChargeContext.TindakanFeature.UseCases;
using Bilreg.Application.PaymentContext.TrsBillingFeature;
using Bilreg.Application.Shared;
using Bilreg.Application.Shared.BillingLockFeature;
using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.AccountingContext.JurnalFeature;
using Bilreg.Domain.AccountingContext.UnitFeature;
using Bilreg.Domain.AdmisiContext.JaminanFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.AdmisiContext.RujukanFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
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

public class TdkCreateTindakanHandlerTest
{
    private readonly Mock<ITindakanRepo> _tindakanRepoMock = new();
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

    private readonly TindakanCreateHandler _sut;

    public TdkCreateTindakanHandlerTest()
    {
        _sut = new TindakanCreateHandler(
            _tindakanRepoMock.Object,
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
    public async Task GivenValidRequestWithIsDiskonDokterTrue_WhenCreate_ThenTindakanCreatedWithDiskonDokterAndDoctorWaiverApplied()
    {
        // Arrange
        SetupBasicMasterData(nilaiTarifKomp: 50000m);
        var cmd = new TdkCreateTindakanCmd(
            "REG-01",
            "LYN-01",
            "NT-01",
            "USER-01",
            [new TdkCreateTindakanPpaCmd("KOMP-01", "PPA-01")],
            Qty: 3,
            IsDiskonDokter: true);

        TindakanModel? savedTindakan = null;
        _tindakanRepoMock.Setup(x => x.SaveChanges(It.IsAny<TindakanModel>()))
            .Callback<TindakanModel>(t => savedTindakan = t);

        // Act
        var result = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        savedTindakan.Should().NotBeNull();
        savedTindakan!.IsDiskonDokter.Should().BeTrue();
        savedTindakan.DiskonDokter.Should().Be(150000m);
        savedTindakan.Total.Should().Be(0m);
        savedTindakan.ListKomponen.First().Diskon.Should().Be(150000m);
        savedTindakan.ListKomponen.First().SubTotal.Should().Be(0m);
    }

    [Fact]
    public async Task GivenValidRequestWithCustomQty_WhenCreate_ThenTindakanCreatedWithMatchingQtyAndProportionalTotal()
    {
        // Arrange
        SetupBasicMasterData(nilaiTarifKomp: 50000m);
        var cmd = new TdkCreateTindakanCmd(
            "REG-01",
            "LYN-01",
            "NT-01",
            "USER-01",
            [new TdkCreateTindakanPpaCmd("KOMP-01", "PPA-01")],
            Qty: 3);

        TindakanModel? savedTindakan = null;

        _tindakanRepoMock.Setup(x => x.SaveChanges(It.IsAny<TindakanModel>()))
            .Callback<TindakanModel>(t => savedTindakan = t);

        // Act
        var result = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result.TindakanId.Should().NotBeNullOrWhiteSpace();

        savedTindakan.Should().NotBeNull();
        savedTindakan!.Qty.Should().Be(3);
        savedTindakan.Total.Should().Be(150000m);
        savedTindakan.ListKomponen.Should().HaveCount(1);
        savedTindakan.ListKomponen.First().Qty.Should().Be(3);
        savedTindakan.ListKomponen.First().SubTotal.Should().Be(150000m);

        _addBillAppServiceMock.Verify(x => x.FromTindakan(
            It.IsAny<TindakanModel>(),
            It.IsAny<RegModel>(),
            It.IsAny<TarifType>(),
            It.IsAny<JaminanType>(),
            It.IsAny<IEnumerable<KomponenType>>(),
            It.IsAny<DateTime>()), Times.Once);
        _tindakanRepoMock.Verify(x => x.SaveChanges(It.IsAny<TindakanModel>()), Times.Once);
        _jurnalRepoMock.Verify(x => x.SaveChanges(It.IsAny<JurnalType>()), Times.Once);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-5)]
    public async Task GivenValidRequestWithZeroOrNegativeQty_WhenCreate_ThenDefaultsToQty1(int nonPositiveQty)
    {
        // Arrange
        SetupBasicMasterData(nilaiTarifKomp: 50000m);
        var cmd = new TdkCreateTindakanCmd(
            "REG-01",
            "LYN-01",
            "NT-01",
            "USER-01",
            [new TdkCreateTindakanPpaCmd("KOMP-01", "PPA-01")],
            Qty: nonPositiveQty);

        TindakanModel? savedTindakan = null;

        _tindakanRepoMock.Setup(x => x.SaveChanges(It.IsAny<TindakanModel>()))
            .Callback<TindakanModel>(t => savedTindakan = t);

        // Act
        var result = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        savedTindakan.Should().NotBeNull();
        savedTindakan!.Qty.Should().Be(1);
        savedTindakan.Total.Should().Be(50000m);
    }

    [Fact]
    public async Task GivenDefaultConstructor_WhenCreate_ThenDefaultsToQty1()
    {
        // Arrange (backward compatibility check)
        SetupBasicMasterData(nilaiTarifKomp: 50000m);
        var cmd = new TdkCreateTindakanCmd(
            "REG-01",
            "LYN-01",
            "NT-01",
            "USER-01",
            [new TdkCreateTindakanPpaCmd("KOMP-01", "PPA-01")]);

        TindakanModel? savedTindakan = null;
        _tindakanRepoMock.Setup(x => x.SaveChanges(It.IsAny<TindakanModel>()))
            .Callback<TindakanModel>(t => savedTindakan = t);

        // Act
        var result = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        savedTindakan.Should().NotBeNull();
        savedTindakan!.Qty.Should().Be(1);
    }

    [Fact]
    public async Task GivenNullListPpa_WhenCreate_ThenThrowsArgumentException()
    {
        // Arrange
        var cmd = new TdkCreateTindakanCmd("REG-01", "LYN-01", "NT-01", "USER-01", null!, 1);

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*List PPA tidak boleh null*");
    }

    [Fact]
    public async Task GivenAddBillAppServiceThrowsInvalidOperationException_WhenCreate_ThenRollbacksAndDoesNotSaveChanges()
    {
        // Arrange
        SetupBasicMasterData(nilaiTarifKomp: 50000m);
        var cmd = new TdkCreateTindakanCmd(
            "REG-01",
            "LYN-01",
            "NT-01",
            "USER-01",
            [new TdkCreateTindakanPpaCmd("KOMP-01", "PPA-01")],
            Qty: 1);

        _addBillAppServiceMock.Setup(x => x.FromTindakan(
                It.IsAny<TindakanModel>(),
                It.IsAny<RegModel>(),
                It.IsAny<TarifType>(),
                It.IsAny<JaminanType>(),
                It.IsAny<IEnumerable<KomponenType>>(),
                It.IsAny<DateTime>()))
            .Throws(new InvalidOperationException("Operasi bill hanya diizinkan saat TataRekening untuk registrasi 'REG-01' berstatus OPEN."));

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*OPEN*");

        _addBillAppServiceMock.Verify(x => x.FromTindakan(
            It.IsAny<TindakanModel>(),
            It.IsAny<RegModel>(),
            It.IsAny<TarifType>(),
            It.IsAny<JaminanType>(),
            It.IsAny<IEnumerable<KomponenType>>(),
            It.IsAny<DateTime>()), Times.Once);
        _tindakanRepoMock.Verify(x => x.SaveChanges(It.IsAny<TindakanModel>()), Times.Never);
        _jurnalRepoMock.Verify(x => x.SaveChanges(It.IsAny<JurnalType>()), Times.Never);
    }

    [Fact]
    public async Task GivenTarifWithBomChargeBarangFalse_WhenCreate_ThenBomProcessedAndOnlyJasaBillCreated()
    {
        // Arrange
        SetupBasicMasterData(nilaiTarifKomp: 50000m);
        var bomProcessorMock = new Mock<ITindakanBomProcessor>();
        var brgRepoMock = new Mock<IBrgRepo>();
        var groupRekRepoMock = new Mock<IGroupRekRepo>();

        var sut = new TindakanCreateHandler(
            _tindakanRepoMock.Object,
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _nilaiTarifRepoMock.Object,
            _komponenRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _jaminanRepoMock.Object,
            null,
            _addBillAppServiceMock.Object,
            _mapJaminanJkRepoMock.Object,
            _jurnalRepoMock.Object,
            _tglJamProviderMock.Object,
            new NullBillingLockValidationService(),
            bomProcessorMock.Object,
            brgRepoMock.Object,
            groupRekRepoMock.Object);

        var bomItems = new List<TindakanBomItemResult>
        {
            new("BRG-01", "Spuit 3cc", 1, "PCS", 1m, 1m, "PCS", 1m, 1m, 0m, "PK-01", false, 0m, "TBG-01")
        };
        bomProcessorMock.Setup(x => x.Process(It.IsAny<TindakanModel>(), It.IsAny<RegModel>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TindakanBomResult("TDK-01", "PK-01", false, bomItems));

        var cmd = new TdkCreateTindakanCmd(
            "REG-01", "LYN-01", "NT-01", "USER-01",
            [new TdkCreateTindakanPpaCmd("KOMP-01", "PPA-01")], 1);

        // Act
        var result = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        bomProcessorMock.Verify(x => x.Process(It.IsAny<TindakanModel>(), It.IsAny<RegModel>(), "USER-01", It.IsAny<CancellationToken>()), Times.Once);
        _addBillAppServiceMock.Verify(x => x.FromTindakan(It.IsAny<TindakanModel>(), It.IsAny<RegModel>(), It.IsAny<TarifType>(), It.IsAny<JaminanType>(), It.IsAny<IEnumerable<KomponenType>>(), It.IsAny<DateTime>()), Times.Once);
        _addBillAppServiceMock.Verify(x => x.FromTindakanBarang(It.IsAny<TindakanModel>(), It.IsAny<TindakanBarangType>(), It.IsAny<RegModel>(), It.IsAny<JaminanType>(), It.IsAny<GroupRekType>(), It.IsAny<DateTime>()), Times.Never);
        _jurnalRepoMock.Verify(x => x.SaveChanges(It.IsAny<JurnalType>()), Times.Once);
    }

    [Fact]
    public async Task GivenTarifWithBomChargeBarangTrue_WhenCreate_ThenJasaBillAndBarangBillsCreatedWithBIds()
    {
        // Arrange
        SetupBasicMasterData(nilaiTarifKomp: 50000m);
        var bomProcessorMock = new Mock<ITindakanBomProcessor>();
        var brgRepoMock = new Mock<IBrgRepo>();
        var groupRekRepoMock = new Mock<IGroupRekRepo>();

        var sut = new TindakanCreateHandler(
            _tindakanRepoMock.Object,
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _nilaiTarifRepoMock.Object,
            _komponenRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _jaminanRepoMock.Object,
            null,
            _addBillAppServiceMock.Object,
            _mapJaminanJkRepoMock.Object,
            _jurnalRepoMock.Object,
            _tglJamProviderMock.Object,
            new NullBillingLockValidationService(),
            bomProcessorMock.Object,
            brgRepoMock.Object,
            groupRekRepoMock.Object);

        var bomItems = new List<TindakanBomItemResult>
        {
            new("BRG-01", "Obat Anestesi", 1, "AMP", 1m, 1m, "AMP", 1m, 1m, 0m, "PK-01", true, 75000m, "TBG-01"),
            new("BRG-02", "Kasa Steril", 2, "PCS", 2m, 1m, "PCS", 2m, 0m, 2m, "", true, 25000m, "TBG-02")
        };
        bomProcessorMock.Setup(x => x.Process(It.IsAny<TindakanModel>(), It.IsAny<RegModel>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TindakanBomResult("TDK-01", "PK-01", true, bomItems));

        var billCreatedList = new List<TindakanBarangType>();
        _addBillAppServiceMock.Setup(x => x.FromTindakanBarang(
                It.IsAny<TindakanModel>(),
                It.IsAny<TindakanBarangType>(),
                It.IsAny<RegModel>(),
                It.IsAny<JaminanType>(),
                It.IsAny<GroupRekType>(),
                It.IsAny<DateTime>()))
            .Callback<TindakanModel, TindakanBarangType, RegModel, JaminanType, GroupRekType, DateTime>((tdk, brg, r, j, g, dt) => billCreatedList.Add(brg))
            .Returns(TrsBillType.Default);

        var cmd = new TdkCreateTindakanCmd(
            "REG-01", "LYN-01", "NT-01", "USER-01",
            [new TdkCreateTindakanPpaCmd("KOMP-01", "PPA-01")], 1);

        // Act
        var result = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        bomProcessorMock.Verify(x => x.Process(It.IsAny<TindakanModel>(), It.IsAny<RegModel>(), "USER-01", It.IsAny<CancellationToken>()), Times.Once);
        _addBillAppServiceMock.Verify(x => x.FromTindakan(It.IsAny<TindakanModel>(), It.IsAny<RegModel>(), It.IsAny<TarifType>(), It.IsAny<JaminanType>(), It.IsAny<IEnumerable<KomponenType>>(), It.IsAny<DateTime>()), Times.Once);
        _addBillAppServiceMock.Verify(x => x.FromTindakanBarang(It.IsAny<TindakanModel>(), It.IsAny<TindakanBarangType>(), It.IsAny<RegModel>(), It.IsAny<JaminanType>(), It.IsAny<GroupRekType>(), It.IsAny<DateTime>()), Times.Exactly(2));
        _jurnalRepoMock.Verify(x => x.SaveChanges(It.IsAny<JurnalType>()), Times.Exactly(3)); // 1 jasa + 2 barang

        billCreatedList.Should().HaveCount(2);
        billCreatedList[0].TrsBillingId.Should().EndWith("-B01");
        billCreatedList[1].TrsBillingId.Should().EndWith("-B02");
    }

    [Fact]
    public async Task GivenBomProcessorThrowsException_WhenCreate_ThenRollbacksAndRethrows()
    {
        // Arrange
        SetupBasicMasterData(nilaiTarifKomp: 50000m);
        var bomProcessorMock = new Mock<ITindakanBomProcessor>();

        var sut = new TindakanCreateHandler(
            _tindakanRepoMock.Object,
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _nilaiTarifRepoMock.Object,
            _komponenRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _jaminanRepoMock.Object,
            null,
            _addBillAppServiceMock.Object,
            _mapJaminanJkRepoMock.Object,
            _jurnalRepoMock.Object,
            _tglJamProviderMock.Object,
            new NullBillingLockValidationService(),
            bomProcessorMock.Object);

        bomProcessorMock.Setup(x => x.Process(It.IsAny<TindakanModel>(), It.IsAny<RegModel>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("BOM expansion failed"));

        var cmd = new TdkCreateTindakanCmd(
            "REG-01", "LYN-01", "NT-01", "USER-01",
            [new TdkCreateTindakanPpaCmd("KOMP-01", "PPA-01")], 1);

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*BOM expansion failed*");
    }

    [Fact]
    public async Task GivenEmrLabelDependenciesInjected_WhenCreateSucceeds_ThenEnqueuesLabelWithExpectedParameters()
    {
        // Arrange
        SetupBasicMasterData(nilaiTarifKomp: 50000m);
        var enqueueMock = new Mock<IEmrLabelOutboundEnqueueService>();
        var payloadBuilderMock = new Mock<ITindakanEmrLabelPayloadBuilder>();
        payloadBuilderMock
            .Setup(x => x.BuildJson(It.IsAny<TindakanModel>(), "USER-01"))
            .Returns("{\"labelTypeId\":\"09\"}");

        var sut = new TindakanCreateHandler(
            _tindakanRepoMock.Object,
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _nilaiTarifRepoMock.Object,
            _komponenRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _jaminanRepoMock.Object,
            null,
            _addBillAppServiceMock.Object,
            _mapJaminanJkRepoMock.Object,
            _jurnalRepoMock.Object,
            _tglJamProviderMock.Object,
            new NullBillingLockValidationService(),
            emrLabelEnqueueService: enqueueMock.Object,
            emrLabelPayloadBuilder: payloadBuilderMock.Object);

        var cmd = new TdkCreateTindakanCmd(
            "REG-01", "LYN-01", "NT-01", "USER-01",
            [new TdkCreateTindakanPpaCmd("KOMP-01", "PPA-01")], 1);

        // Act
        var result = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        payloadBuilderMock.Verify(
            x => x.BuildJson(It.Is<TindakanModel>(t => t.TindakanId == result.TindakanId), "USER-01"),
            Times.Once);
        enqueueMock.Verify(
            x => x.EnqueueOrUpdate(
                "REG-01",
                result.TindakanId,
                "09",
                "Charge.Tindakan",
                "{\"labelTypeId\":\"09\"}",
                null,
                new DateTime(2026, 10, 16, 10, 0, 0)),
            Times.Once);
    }

    [Fact]
    public async Task GivenEmrLabelDependenciesInjected_WhenValidationOrGuardFails_ThenDoesNotEnqueueLabel()
    {
        // Arrange
        SetupBasicMasterData(nilaiTarifKomp: 50000m);
        var enqueueMock = new Mock<IEmrLabelOutboundEnqueueService>();
        var payloadBuilderMock = new Mock<ITindakanEmrLabelPayloadBuilder>();

        var sut = new TindakanCreateHandler(
            _tindakanRepoMock.Object,
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _nilaiTarifRepoMock.Object,
            _komponenRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _jaminanRepoMock.Object,
            null,
            _addBillAppServiceMock.Object,
            _mapJaminanJkRepoMock.Object,
            _jurnalRepoMock.Object,
            _tglJamProviderMock.Object,
            new NullBillingLockValidationService(),
            emrLabelEnqueueService: enqueueMock.Object,
            emrLabelPayloadBuilder: payloadBuilderMock.Object);

        _addBillAppServiceMock.Setup(x => x.FromTindakan(
                It.IsAny<TindakanModel>(),
                It.IsAny<RegModel>(),
                It.IsAny<TarifType>(),
                It.IsAny<JaminanType>(),
                It.IsAny<IEnumerable<KomponenType>>(),
                It.IsAny<DateTime>()))
            .Throws(new InvalidOperationException("TataRekening closed"));

        var cmd = new TdkCreateTindakanCmd(
            "REG-01", "LYN-01", "NT-01", "USER-01",
            [new TdkCreateTindakanPpaCmd("KOMP-01", "PPA-01")], 1);

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
        payloadBuilderMock.Verify(x => x.BuildJson(It.IsAny<TindakanModel>(), It.IsAny<string>()), Times.Never);
        enqueueMock.Verify(
            x => x.EnqueueOrUpdate(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<DateTime>()),
            Times.Never);
    }

    [Fact]
    public async Task GivenCurrentUserContextWithUserName_WhenCreateSucceeds_ThenUsesActorUserNameForLabelAndKeepsAuditUserId()
    {
        // Arrange
        SetupBasicMasterData(nilaiTarifKomp: 50000m);
        var enqueueMock = new Mock<IEmrLabelOutboundEnqueueService>();
        var payloadBuilderMock = new Mock<ITindakanEmrLabelPayloadBuilder>();
        var currentUserMock = new Mock<ICurrentUserContext>();
        currentUserMock.Setup(x => x.TryGetActorUserName()).Returns("dr.budi");
        payloadBuilderMock
            .Setup(x => x.BuildJson(It.IsAny<TindakanModel>(), "dr.budi"))
            .Returns("{\"labelTypeId\":\"09\"}");

        TindakanModel? savedTindakan = null;
        _tindakanRepoMock.Setup(x => x.SaveChanges(It.IsAny<TindakanModel>()))
            .Callback<TindakanModel>(t => savedTindakan = t);

        var sut = new TindakanCreateHandler(
            _tindakanRepoMock.Object,
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _nilaiTarifRepoMock.Object,
            _komponenRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _jaminanRepoMock.Object,
            null,
            _addBillAppServiceMock.Object,
            _mapJaminanJkRepoMock.Object,
            _jurnalRepoMock.Object,
            _tglJamProviderMock.Object,
            new NullBillingLockValidationService(),
            emrLabelEnqueueService: enqueueMock.Object,
            emrLabelPayloadBuilder: payloadBuilderMock.Object,
            currentUserContext: currentUserMock.Object);

        var cmd = new TdkCreateTindakanCmd(
            "REG-01", "LYN-01", "NT-01", "PEG-001",
            [new TdkCreateTindakanPpaCmd("KOMP-01", "PPA-01")], 1);

        // Act
        var result = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        savedTindakan.Should().NotBeNull();
        savedTindakan!.AuditTrail.Created.UserId.Should().Be("PEG-001");
        payloadBuilderMock.Verify(
            x => x.BuildJson(It.Is<TindakanModel>(t => t.TindakanId == result.TindakanId), "dr.budi"),
            Times.Once);
    }

    [Fact]
    public async Task GivenCurrentUserContextReturnsNull_WhenCreateSucceeds_ThenFallsBackToRequestUserIdForLabel()
    {
        // Arrange
        SetupBasicMasterData(nilaiTarifKomp: 50000m);
        var enqueueMock = new Mock<IEmrLabelOutboundEnqueueService>();
        var payloadBuilderMock = new Mock<ITindakanEmrLabelPayloadBuilder>();
        var currentUserMock = new Mock<ICurrentUserContext>();
        currentUserMock.Setup(x => x.TryGetActorUserName()).Returns((string?)null);
        payloadBuilderMock
            .Setup(x => x.BuildJson(It.IsAny<TindakanModel>(), "PEG-001"))
            .Returns("{\"labelTypeId\":\"09\"}");

        var sut = new TindakanCreateHandler(
            _tindakanRepoMock.Object,
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _nilaiTarifRepoMock.Object,
            _komponenRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _jaminanRepoMock.Object,
            null,
            _addBillAppServiceMock.Object,
            _mapJaminanJkRepoMock.Object,
            _jurnalRepoMock.Object,
            _tglJamProviderMock.Object,
            new NullBillingLockValidationService(),
            emrLabelEnqueueService: enqueueMock.Object,
            emrLabelPayloadBuilder: payloadBuilderMock.Object,
            currentUserContext: currentUserMock.Object);

        var cmd = new TdkCreateTindakanCmd(
            "REG-01", "LYN-01", "NT-01", "PEG-001",
            [new TdkCreateTindakanPpaCmd("KOMP-01", "PPA-01")], 1);

        // Act
        var result = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        payloadBuilderMock.Verify(
            x => x.BuildJson(It.Is<TindakanModel>(t => t.TindakanId == result.TindakanId), "PEG-001"),
            Times.Once);
    }

    [Fact]
    public async Task GivenOrderTdkId_WhenCreate_ThenBindsOrderReffExecutesOrderAndUpsertsChartOrderImple()
    {
        // Arrange
        SetupBasicMasterData(nilaiTarifKomp: 50000m);
        var orderTdkRepoMock = new Mock<IOrderTdkRepo>();
        var sutWithOrder = new TindakanCreateHandler(
            _tindakanRepoMock.Object,
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _nilaiTarifRepoMock.Object,
            _komponenRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _jaminanRepoMock.Object,
            trsBillingRepo: null,
            _addBillAppServiceMock.Object,
            _mapJaminanJkRepoMock.Object,
            _jurnalRepoMock.Object,
            _tglJamProviderMock.Object,
            new Bilreg.Application.Shared.BillingLockFeature.NullBillingLockValidationService(),
            orderTdkRepo: orderTdkRepoMock.Object);

        var order = new OrderTdkModel(
            "ORD-01",
            new DateTime(2026, 10, 16, 9, 0, 0),
            PasienModel.Default.ToReff(),
            new RegReff("REG-01", "P01", "Pasien Test"),
            new PpaReff("PPA-01", "dr. Budi"),
            new LayananReff("LYN-01", "Poli Umum"),
            new TarifReff("TRF-01", "Pemeriksaan Dokter"),
            qty: 1,
            freeTextOrder: "Catatan klinis",
            chartId: "CHART-01",
            chartOrderId: "CO-01",
            reffId: "KP-01",
            noUrut: 1,
            statusOrder: StatusOrderEnum.Ordered,
            auditTrail: AuditTrailType.Default);

        orderTdkRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderTdkKey>(k => k.OrderTdkId == "ORD-01")))
            .Returns(MayBe.From(order));

        var cmd = new TdkCreateTindakanCmd(
            "REG-01",
            "LYN-01",
            "NT-01",
            "USER-01",
            [new TdkCreateTindakanPpaCmd("KOMP-01", "PPA-01")],
            PakaiBedId: "",
            Qty: 1,
            IsDiskonDokter: false,
            ListKomponenDiskon: null,
            OrderTdkId: "ORD-01");

        // Act
        var result = await sutWithOrder.Handle(cmd, CancellationToken.None);

        // Assert
        result.TindakanId.Should().NotBeNullOrWhiteSpace();
        order.StatusOrder.Should().Be(StatusOrderEnum.Executed);
        orderTdkRepoMock.Verify(x => x.SaveChanges(It.Is<OrderTdkModel>(o => o.OrderTdkId == "ORD-01")), Times.Once);
        _tindakanRepoMock.Verify(x => x.SaveChanges(It.Is<TindakanModel>(t => t.OrderTindakanId == "ORD-01")), Times.Once);
    }

    [Fact]
    public async Task GivenOrderTdkNotOrdered_WhenCreate_ThenThrowsInvalidOperationException()
    {
        // Arrange
        SetupBasicMasterData(nilaiTarifKomp: 50000m);
        var orderTdkRepoMock = new Mock<IOrderTdkRepo>();
        var sutWithOrder = new TindakanCreateHandler(
            _tindakanRepoMock.Object,
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _nilaiTarifRepoMock.Object,
            _komponenRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _jaminanRepoMock.Object,
            trsBillingRepo: null,
            _addBillAppServiceMock.Object,
            _mapJaminanJkRepoMock.Object,
            _jurnalRepoMock.Object,
            _tglJamProviderMock.Object,
            new Bilreg.Application.Shared.BillingLockFeature.NullBillingLockValidationService(),
            orderTdkRepo: orderTdkRepoMock.Object);

        var order = new OrderTdkModel(
            "ORD-01",
            new DateTime(2026, 10, 16, 9, 0, 0),
            PasienModel.Default.ToReff(),
            new RegReff("REG-01", "P01", "Pasien Test"),
            new PpaReff("PPA-01", "dr. Budi"),
            new LayananReff("LYN-01", "Poli Umum"),
            new TarifReff("TRF-01", "Pemeriksaan Dokter"),
            qty: 1,
            freeTextOrder: "Catatan klinis",
            chartId: "CHART-01",
            chartOrderId: "CO-01",
            reffId: "KP-01",
            noUrut: 1,
            statusOrder: StatusOrderEnum.Executed,
            auditTrail: AuditTrailType.Default);

        orderTdkRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderTdkKey>(k => k.OrderTdkId == "ORD-01")))
            .Returns(MayBe.From(order));

        var cmd = new TdkCreateTindakanCmd(
            "REG-01",
            "LYN-01",
            "NT-01",
            "USER-01",
            [new TdkCreateTindakanPpaCmd("KOMP-01", "PPA-01")],
            OrderTdkId: "ORD-01");

        // Act
        var act = () => sutWithOrder.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Ordered*");
        _tindakanRepoMock.Verify(x => x.SaveChanges(It.IsAny<TindakanModel>()), Times.Never);
    }

    [Fact]
    public async Task GivenManualTindakanCommitted_WhenCreate_ThenPublishesTimelineRefreshHint()
    {
        // Arrange
        SetupBasicMasterData();
        var publisherMock = new Mock<ITindakanTimelineRefreshPublisher>();
        var sutWithPublisher = new TindakanCreateHandler(
            _tindakanRepoMock.Object,
            _regRepoMock.Object,
            _layananRepoMock.Object,
            _nilaiTarifRepoMock.Object,
            _komponenRepoMock.Object,
            _ppaRepoMock.Object,
            _tarifRepoMock.Object,
            _jaminanRepoMock.Object,
            null,
            _addBillAppServiceMock.Object,
            _mapJaminanJkRepoMock.Object,
            _jurnalRepoMock.Object,
            _tglJamProviderMock.Object,
            new NullBillingLockValidationService(),
            timelineRefreshPublisher: publisherMock.Object);

        var cmd = new TdkCreateTindakanCmd(
            "REG-01",
            "LYN-01",
            "NT-01",
            "USER-01",
            [new TdkCreateTindakanPpaCmd("KOMP-01", "PPA-01")]);

        // Act
        await sutWithPublisher.Handle(cmd, CancellationToken.None);

        // Assert
        publisherMock.Verify(
            x => x.PublishRefreshHint("REG-01", "LYN-01", "TindakanCreated", It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
