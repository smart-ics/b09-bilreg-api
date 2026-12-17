using Bilreg.Application.ApotekContext.PenjualanFeature;
using Bilreg.Application.ApotekContext.PenjualanFeature.UseCases;
using Bilreg.Application.ChargeContext.PricingBarangFeature;
using Bilreg.Domain.AdmisiContext.JaminanFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.AdmisiContext.RujukanFeature;
using Bilreg.Domain.ApotekContext.PenjualanFeature;
using Bilreg.Domain.ApotekContext.QueueFeature;
using Bilreg.Domain.ApotekContext.Shared;
using Bilreg.Domain.ApotekContext.TelaahResepFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.SalesContext.ResepFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Test.ApotekContext.Support;
using FluentAssertions;
using Moq;
using Nuna.Lib.ValidationHelper;
using TipeBrgType = Bilreg.Domain.BrgContext.PricingPolicyFeature.TipeBrgType;

namespace Bilreg.Test.ApotekContext.PenjualanFeature;

public class PenjualanPreviewResepHandlerTest
{
    private readonly InMemoryResepRepo _resepRepo = new();
    private readonly InMemoryPenjualanRepo _penjualanRepo = new();
    private readonly InMemoryTelaahRepo _telaahRepo = new();
    private readonly InMemoryQueueMappingRepo _mappingRepo = new();
    private readonly FakeRegRepo _regRepo = new();
    private readonly FakeTrkTarifPricingPort _pricingPort = new();
    private readonly FakeFornasCheckPort _fornasCheckPort = new();
    private readonly Mock<ITglJamProvider> _tglJamProvider = new();
    private readonly PenjualanPreviewResepHandler _sut;

    public PenjualanPreviewResepHandlerTest()
    {
        _tglJamProvider.Setup(x => x.Now).Returns(new DateTime(2026, 12, 11, 10, 0, 0));
        _sut = new PenjualanPreviewResepHandler(
            _resepRepo,
            _penjualanRepo,
            _telaahRepo,
            _mappingRepo,
            _regRepo,
            _pricingPort,
            _fornasCheckPort,
            _tglJamProvider.Object);
    }

    [Fact]
    public async Task Handle_when_resep_not_found_throws_KeyNotFoundException()
    {
        var act = () => _sut.Handle(new PenjualanPreviewResepQry("RSP-MISSING"), default);

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task Handle_returns_priced_items_racik_components_and_fornas_flags()
    {
        // Arrange
        var reg = SeedReg("REG-PV-01", "JKN00", "BPJS Kesehatan", "2", isRanap: true);
        var resep = SeedResepWithRegularAndRacik("RSP-PV-01", reg);
        SeedTelaahApproved("RSP-PV-01", reg.RegId);
        _fornasCheckPort.NonFornasItemIds.Add("BRG-NONFORNAS");
        _fornasCheckPort.NonFornasItemIds.Add("COMP-02");

        // Act
        var result = await _sut.Handle(new PenjualanPreviewResepQry("RSP-PV-01"), default);

        // Assert header
        result.ResepId.Should().Be("RSP-PV-01");
        result.RegId.Should().Be("REG-PV-01");
        result.TipeJaminanId.Should().Be("JKN00");
        result.TipeJaminanName.Should().Be("BPJS Kesehatan");
        result.KelasId.Should().Be("2");
        result.IsRanap.Should().BeTrue();
        result.LayananStokId.Should().Be("APT01");
        result.LayananStokName.Should().Be("Depo Farmasi");
        result.CanEstablishSalesOrder.Should().BeTrue();
        result.IsBilled.Should().BeFalse();
        result.BiayaPerResep_R.Should().Be(3000m);

        // Assert regular items
        result.Items.Should().HaveCount(3);
        var item1 = result.Items[0];
        item1.AcceptedBrgId.Should().Be("BRG-FORNAS");
        item1.HargaSatuan.Should().Be(15000m);
        item1.BiayaPerObat_r.Should().Be(1000m);
        item1.IsFornas.Should().BeTrue();

        var item2 = result.Items[1];
        item2.AcceptedBrgId.Should().Be("BRG-NONFORNAS");
        item2.HargaSatuan.Should().Be(15000m);
        item2.IsFornas.Should().BeFalse();

        // Assert racik item + components
        var racik = result.Items[2];
        racik.IsRacik.Should().BeTrue();
        racik.HargaSatuan.Should().BeNull();
        racik.BiayaPerResep_R.Should().Be(3000m);
        racik.IsFornas.Should().BeFalse(); // COMP-02 is non-fornas
        racik.ListItemRacik.Should().HaveCount(2);
        racik.ListItemRacik[0].BrgId.Should().Be("COMP-01");
        racik.ListItemRacik[0].HargaSatuan.Should().Be(15000m);
        racik.ListItemRacik[0].IsFornas.Should().BeTrue();
        racik.ListItemRacik[1].BrgId.Should().Be("COMP-02");
        racik.ListItemRacik[1].HargaSatuan.Should().Be(15000m);
        racik.ListItemRacik[1].IsFornas.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_maps_HnaNotFoundException_and_KeyNotFoundException_to_null_HargaSatuan()
    {
        // Arrange
        var reg = SeedReg("REG-PV-02", "00000", "Umum", "3", isRanap: false);
        var resep = SeedResepWithRegularAndRacik("RSP-PV-02", reg);

        var mockPricing = new Mock<ITrkTarifPricingPort>();
        mockPricing.Setup(x => x.GetBiayaPerResepR("00000", false)).Returns(2500m);
        mockPricing.Setup(x => x.CalculateItemPrice(It.Is<TrkTarifItemPricingRequest>(r => r.BrgId == "BRG-FORNAS")))
            .Throws(new HnaNotFoundException("BRG-FORNAS"));
        mockPricing.Setup(x => x.CalculateItemPrice(It.Is<TrkTarifItemPricingRequest>(r => r.BrgId == "BRG-NONFORNAS")))
            .Throws(new KeyNotFoundException("Missing key"));
        mockPricing.Setup(x => x.CalculateItemPrice(It.Is<TrkTarifItemPricingRequest>(r => r.BrgId == "COMP-01")))
            .Throws(new HnaNotFoundException("COMP-01"));
        mockPricing.Setup(x => x.CalculateItemPrice(It.Is<TrkTarifItemPricingRequest>(r => r.BrgId == "COMP-02")))
            .Returns(new TrkTarifItemPricingResult("COMP-02", "00000", 4500m, 0m, 0m, 0m, 0m, 0m, false, false, 0m));

        var sut = new PenjualanPreviewResepHandler(
            _resepRepo, _penjualanRepo, _telaahRepo, _mappingRepo, _regRepo,
            mockPricing.Object, _fornasCheckPort, _tglJamProvider.Object);

        // Act
        var result = await sut.Handle(new PenjualanPreviewResepQry("RSP-PV-02"), default);

        // Assert: HargaSatuan is null (never 0) when HNA/key missing
        result.Items[0].HargaSatuan.Should().BeNull();
        result.Items[1].HargaSatuan.Should().BeNull();
        result.Items[2].ListItemRacik[0].HargaSatuan.Should().BeNull();
        result.Items[2].ListItemRacik[1].HargaSatuan.Should().Be(4500m);
    }

    [Theory]
    [InlineData(JenisRegEnum.RegJalan, false)]
    [InlineData(JenisRegEnum.RegInap, true)]
    [InlineData(JenisRegEnum.External, false)]
    [InlineData(JenisRegEnum.Darurat, false)]
    [InlineData(JenisRegEnum.ExternalInap, true)]
    public async Task Handle_detects_IsRanap_correctly_for_each_JenisReg(JenisRegEnum jenisReg, bool expectedIsRanap)
    {
        var reg = SeedReg("REG-PV-JNS", "00000", "Umum", "3", jenisReg);
        SeedResepWithRegularAndRacik("RSP-PV-JNS", reg);

        var result = await _sut.Handle(new PenjualanPreviewResepQry("RSP-PV-JNS"), default);

        result.IsRanap.Should().Be(expectedIsRanap);
    }

    private RegModel SeedReg(string regId, string tipeJaminanId, string tipeJaminanName, string kelasId, bool isRanap)
        => SeedReg(regId, tipeJaminanId, tipeJaminanName, kelasId, isRanap ? JenisRegEnum.RegInap : JenisRegEnum.RegJalan);

    private RegModel SeedReg(string regId, string tipeJaminanId, string tipeJaminanName, string kelasId, JenisRegEnum jenisReg)
    {
        var reg = new RegModel(
            regId,
            DateOnly.FromDateTime(DateTime.Today),
            new AuditInfoType("tester", DateTime.Today),
            AuditInfoType.Default,
            AuditInfoType.Default,
            AuditInfoType.Default,
            jenisReg,
            new PasienReff("MR001", "Pasien Preview", new DateOnly(1990, 1, 1), "L"),
            new TipeJaminanReff(tipeJaminanId, tipeJaminanName),
            PolisModel.Default.ToReff(),
            new KelasReff(kelasId, $"Kelas {kelasId}"),
            CaraMasukDkType.Default,
            RujukanType.Default.ToReff(),
            new PpaReff("DOK01", "dr. Test"),
            new LayananReff("POLI01", "Poli Dalam"),
            KarcisType.Default.ToReff(),
            RegEligibilityType.Default,
            []);
        _regRepo.SaveChanges(reg);
        return reg;
    }

    private ResepModel SeedResepWithRegularAndRacik(string resepId, RegModel reg)
    {
        var resep = new ResepModel(
            resepId: resepId,
            reg: reg.ToReff(),
            bodyMetric: BodyMetricType.Default(),
            dokter: new DokterReff(reg.Dokter.PpaId, reg.Dokter.PpaName),
            layanan: new LayananReff(reg.Layanan.LayananId, reg.Layanan.LayananName),
            layananStok: new LayananReff("APT01", "Depo Farmasi"),
            urgenitas: UrgenitasType.Default,
            tipeBrg: TipeBrgType.Default.ToReff(),
            iter: 0,
            description: "Preview test",
            tglRencanaPeriksa: DateTime.Today,
            resepAsalReffId: AppConst.DASH,
            voidReason: AppConst.DASH,
            auditTrail: AuditTrailType.Create("doctor", DateTime.Now),
            listObat: []);

        var satuanTab = new SatuanType("TAB", "Tablet");
        resep.AddObat(BrgObatType.Default with { BrgId = "BRG-FORNAS", BrgName = "Obat Fornas" }, satuanTab, 10m, 0, "3x1", "Sesudah makan", "");
        resep.AddObat(BrgObatType.Default with { BrgId = "BRG-NONFORNAS", BrgName = "Obat Non-Fornas" }, satuanTab, 5m, 0, "1x1", "Pagi", "");
        resep.AddObat(BrgObatType.Default with { BrgId = "RACIK-1", BrgName = "Puyer Batuk" }, new SatuanType("BKS", "Bungkus"), 10m, 0, "3x1", "Sesudah makan", "");

        var racikObat = resep.ListObat.Last();
        racikObat.AddItemRacik(BrgObatType.Default with { BrgId = "COMP-01", BrgName = "Komponen Fornas" }, satuanTab, 5m, 250m, "250mg");
        racikObat.AddItemRacik(BrgObatType.Default with { BrgId = "COMP-02", BrgName = "Komponen Non-Fornas" }, satuanTab, 5m, 100m, "100mg");

        _resepRepo.SaveChanges(resep);
        return resep;
    }

    private void SeedTelaahApproved(string resepId, string regId)
    {
        var telaah = TelaahResepModel.Open(
            resepId,
            regId,
            [
                new TelaahResepItemModel(1, 1, "BRG-FORNAS", "Obat Fornas", 10m, TelaahDispositionEnum.AcceptedAsPrescribed, "BRG-FORNAS", "Obat Fornas", 10m, "", "pharm"),
                new TelaahResepItemModel(2, 2, "BRG-NONFORNAS", "Obat Non-Fornas", 5m, TelaahDispositionEnum.AcceptedAsPrescribed, "BRG-NONFORNAS", "Obat Non-Fornas", 5m, "", "pharm"),
                new TelaahResepItemModel(3, 3, "RACIK-1", "Puyer Batuk", 10m, TelaahDispositionEnum.AcceptedAsPrescribed, "RACIK-1", "Puyer Batuk", 10m, "", "pharm")
            ]);
        telaah.Start("pharm", DateTime.Now);
        telaah.Complete(DateTime.Now);
        _telaahRepo.SaveChanges(telaah);
    }
}
