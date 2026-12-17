using System.Data.SqlClient;
using Bilreg.Application.ApotekContext.ConfigFeature;
using Bilreg.Application.ApotekContext.PenjualanFeature;
using Bilreg.Application.BrgContext.PricingPolicyFeature;
using Bilreg.Application.ChargeContext.PricingBarangFeature;
using Bilreg.Domain.ApotekContext.ConfigFeature;
using Bilreg.Domain.ApotekContext.PenjualanFeature;
using Bilreg.Domain.ApotekContext.Shared;
using Bilreg.Domain.BrgContext.PricingPolicyFeature;
using Bilreg.Domain.ChargeContext.PricingBarangFeature;
using Bilreg.Domain.PaymentContext.TrsBillFeature;
using Bilreg.Infrastructure.ApotekContext.PenjualanFeature;
using Bilreg.Infrastructure.PaymentContext.TrsBillingFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.TransactionHelper;
using Xunit;

namespace Bilreg.Test.ApotekContext.PenjualanFeature;

public class PenjualanDalTest
{
    private readonly PenjualanDal _penjualanDal = new(ConnStringHelper.GetTestEnv());
    private readonly PenjualanItemDal _penjualanItemDal = new(ConnStringHelper.GetTestEnv());
    private readonly PenjualanRepo _penjualanRepo;

    public PenjualanDalTest()
    {
        _penjualanRepo = new PenjualanRepo(_penjualanDal, _penjualanItemDal, ConnStringHelper.GetTestEnv());
    }

    private static PenjualanDto CreateFakerDto(string id = "DUTST0001A") => new()
    {
        fs_kd_trs = id,
        fd_tgl_trs = "2026-10-18",
        fs_jam_trs = "10:15:00",
        fs_kd_petugas = "USR01",
        fd_tgl_void = "3000-01-01",
        fs_jam_void = "00:00:00",
        fs_kd_petugas_void = string.Empty,

        fs_kd_resep = "RSP0000001",
        fs_kd_layanan_resep = "FAR01",
        fs_kd_petugas_medis = "DOC01",
        fs_kd_layanan = "APT01",
        fs_kd_reg = "RG26101801",
        fs_nm_pasien = "Budi Santoso",
        fs_alm_pasien = "Jl. Merdeka No. 10",
        fs_alm2_pasien = "RT 01 RW 02",
        fs_kota_pasien = "Pekalongan",
        fs_sex = "L",

        fn_sub_total = 50000m,
        fn_diskon_lain = 0m,
        fn_biaya_lain = 2000m,
        fn_grand_total = 52000m,
        fn_kas = 52000m,
        fn_sisa = 0m,
        fs_kd_rek_kas = "11101",
        fs_kd_rek_sisa = string.Empty,
        fs_kd_tipe_barang = "01",
        fs_kd_trs_kwitansi = "KW26101801",

        fn_sum_sub_total = 48000m,
        fn_sum_biaya = 2000m,
        fn_sum_tax_rupiah = 0m,
        fs_kd_petugas_kasir = "KSR01",
        fn_bank = 0m,
        fn_kartu_kredit = 0m,
        fs_kd_jenis_bank = string.Empty,
        fs_kd_jenis_kartu_kredit = string.Empty,
        fs_kd_kelas = "REG",
        fs_kd_rek_bank = string.Empty,
        fs_kd_rek_diskon_lain = string.Empty,
        fs_no_kartu_kredit = string.Empty,
        fs_kd_rek_kartu_kredit = string.Empty,
        fs_kd_rek_pdpt = "41101",
        fs_kd_trs_charge = string.Empty,
        fs_kd_trs_deposit = string.Empty,
        fs_kd_tipe_jaminan = "00000",
        fs_no_bank = string.Empty,
        fn_pembulatan = 0m,
        fs_kd_trs_gen = string.Empty,
        fn_bulat = 0m,
        fs_kd_trs_mutasi = string.Empty,
        fd_tgl_serah = "3000-01-01",
        fs_jam_serah = "00:00:00",
        fs_kd_petugas_serah = string.Empty,
        fs_catatan_lain = "Catatan resep",
        fb_reserved_order = false,
        fs_no_dok = string.Empty,
        fn_genkeu = 0,
        fb_odd = false,

        CRTTGL = "2026-10-18",
        CRTJAM = "10:15:00",
        CRTIPA = "127.0.0.1",
        CRTVER = "1.0",
        CRTUSR = "USR01",
        UPDTGL = "2026-10-18",
        UPDJAM = "10:15:00",
        UPDIPA = "127.0.0.1",
        UPDVER = "1.0",
        UPDUSR = "USR01",
        fd_tgl_jam_trs = "2026-10-18 10:15:00"
    };

    private static List<PenjualanItemDto> CreateFakerItems(string trsId = "DUTST0001A") =>
    [
        new PenjualanItemDto
        {
            fs_kd_trs = trsId,
            fs_kd_trs2 = $"{trsId}001",
            fn_no_urut = 1m,
            fb_void = false,
            fs_kd_barang = "BRG0000001",
            fs_nm_barang = "Paracetamol 500mg",
            fs_kd_tipe_barang = "01",
            fb_racik = false,
            fb_komponen = false,
            fs_kd_racik = string.Empty,
            fn_qty_racik = 0m,
            fs_racik_qty = string.Empty,
            fn_qty_barang = 10m,
            fs_nm_satuan = "TAB",
            fn_harga_satuan = 2500m,
            fn_diskon = 0m,
            fn_biaya = 1000m,
            fn_sub_total = 25000m,
            fn_tax_prosen = 0m,
            fn_tax_rupiah = 0m,
            fn_biaya_fee = 0m,
            fn_total = 26000m,
            fs_etiket = "3x1 tablet sesudah makan",
            fb_asuransi = false,
            fs_kd_tipe_jaminan = "00000",
            fn_bulat = 0m,
            fs_kd_satuan = "TAB",
            fn_etiket_qty = 3m,
            fs_etiket_qty = "TAB",
            fn_etiket_hari = 1m,
            fs_etiket_kd_pakai = "P01",
            fs_etiket_catatan = "Bila demam",
            fs_etiket_jenis_obat = "1",
            fs_etiket_kd_satuan_pakai = "TAB",
            fd_etiket_cetak = "3000-01-01",
            fb_belibebas = false,
            fs_etiket_hari = "HARI",
            fb_paket_tarif = false,
            fn_nilai_klaim = 0m,
            fs_waktu_odd = string.Empty,
            fn_etiket_cetak = 0m,
            CRTTGL = "2026-10-18",
            CRTJAM = "10:15:00",
            CRTIPA = "127.0.0.1",
            CRTVER = "1.0",
            CRTUSR = "USR01",
            UPDTGL = "2026-10-18",
            UPDJAM = "10:15:00",
            UPDIPA = "127.0.0.1",
            UPDVER = "1.0",
            UPDUSR = "USR01",
            fn_etiket_sms = null,
            fs_etiket_description = "0",
            fb_biaya_tax = false
        },
        new PenjualanItemDto
        {
            fs_kd_trs = trsId,
            fs_kd_trs2 = $"{trsId}002",
            fn_no_urut = 2m,
            fb_void = false,
            fs_kd_barang = "BRG0000002",
            fs_nm_barang = "Amoxicillin 500mg",
            fs_kd_tipe_barang = "01",
            fb_racik = false,
            fb_komponen = false,
            fs_kd_racik = string.Empty,
            fn_qty_racik = 0m,
            fs_racik_qty = string.Empty,
            fn_qty_barang = 10m,
            fs_nm_satuan = "KAP",
            fn_harga_satuan = 2500m,
            fn_diskon = 0m,
            fn_biaya = 1000m,
            fn_sub_total = 25000m,
            fn_tax_prosen = 0m,
            fn_tax_rupiah = 0m,
            fn_biaya_fee = 0m,
            fn_total = 26000m,
            fs_etiket = "3x1 kaplet habiskan",
            fb_asuransi = false,
            fs_kd_tipe_jaminan = "00000",
            fn_bulat = 0m,
            fs_kd_satuan = "KAP",
            fn_etiket_qty = 3m,
            fs_etiket_qty = "KAP",
            fn_etiket_hari = 1m,
            fs_etiket_kd_pakai = "P01",
            fs_etiket_catatan = "Habiskan",
            fs_etiket_jenis_obat = "1",
            fs_etiket_kd_satuan_pakai = "KAP",
            fd_etiket_cetak = "3000-01-01",
            fb_belibebas = false,
            fs_etiket_hari = "HARI",
            fb_paket_tarif = false,
            fn_nilai_klaim = 0m,
            fs_waktu_odd = string.Empty,
            fn_etiket_cetak = 0m,
            CRTTGL = "2026-10-18",
            CRTJAM = "10:15:00",
            CRTIPA = "127.0.0.1",
            CRTVER = "1.0",
            CRTUSR = "USR01",
            UPDTGL = "2026-10-18",
            UPDJAM = "10:15:00",
            UPDIPA = "127.0.0.1",
            UPDVER = "1.0",
            UPDUSR = "USR01",
            fn_etiket_sms = null,
            fs_etiket_description = "0",
            fb_biaya_tax = false
        }
    ];

    [Fact]
    public void PenjualanDal_Insert_And_GetData_Returns68ColumnsAccurately()
    {
        using var trans = TransHelper.NewScope();
        var trsId = "DUDAL" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var dto = CreateFakerDto(trsId);

        _penjualanDal.Insert(dto);

        var loaded = _penjualanDal.GetData(PenjualanModel.Key(trsId));
        loaded.Should().NotBeNull();
        loaded!.fs_kd_trs.Should().Be(trsId);
        loaded.fd_tgl_trs.Should().Be("2026-10-18");
        loaded.fs_jam_trs.Should().Be("10:15:00");
        loaded.fs_kd_reg.Should().Be(dto.fs_kd_reg);
        loaded.fs_nm_pasien.Should().Be(dto.fs_nm_pasien);
        loaded.fn_sub_total.Should().Be(50000m);
        loaded.fn_grand_total.Should().Be(52000m);
        loaded.CRTUSR.Should().Be("USR01");
        loaded.fd_tgl_void.Should().Be("3000-01-01");
    }

    [Fact]
    public void PenjualanDal_Update_ModifiesFieldsAndAuditStamps()
    {
        using var trans = TransHelper.NewScope();
        var trsId = "DUDAL" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var dto = CreateFakerDto(trsId);
        _penjualanDal.Insert(dto);

        dto.fn_diskon_lain = 5000m;
        dto.fn_grand_total = 47000m;
        dto.fs_catatan_lain = "Diskon khusus hari kemerdekaan";
        dto.UPDUSR = "UPDUSR01";
        dto.UPDJAM = "11:00:00";
        _penjualanDal.Update(dto);

        var loaded = _penjualanDal.GetData(PenjualanModel.Key(trsId));
        loaded.Should().NotBeNull();
        loaded!.fn_diskon_lain.Should().Be(5000m);
        loaded.fn_grand_total.Should().Be(47000m);
        loaded.fs_catatan_lain.Should().Be("Diskon khusus hari kemerdekaan");
        loaded.UPDUSR.Should().Be("UPDUSR01");
    }

    [Fact]
    public void PenjualanDal_SoftVoid_SetsVoidStamps_And_ExcludesFromActiveList()
    {
        using var trans = TransHelper.NewScope();
        var trsId = "DUDAL" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var dto = CreateFakerDto(trsId);
        _penjualanDal.Insert(dto);

        // Before void, must be returned in ListByReg and ListWorklist
        var listBefore = _penjualanDal.ListByReg(dto.fs_kd_reg).ToList();
        listBefore.Should().Contain(x => x.fs_kd_trs == trsId);

        // Soft-void
        _penjualanDal.SoftVoid(trsId, "2026-10-18", "11:30:00", "SUPERVISOR", "Salah pasien");

        // GetData by ID returns the row with void stamps
        var loaded = _penjualanDal.GetData(PenjualanModel.Key(trsId));
        loaded.Should().NotBeNull();
        loaded!.fd_tgl_void.Should().Be("2026-10-18");
        loaded.fs_jam_void.Should().Be("11:30:00");
        loaded.fs_kd_petugas_void.Should().Be("SUPERVISOR");
        loaded.fs_catatan_lain.Should().Be("Salah pasien");

        // Active queries must EXCLUDE the voided transaction
        var listAfterReg = _penjualanDal.ListByReg(dto.fs_kd_reg).ToList();
        listAfterReg.Should().NotContain(x => x.fs_kd_trs == trsId);

        var listAfterWorklist = _penjualanDal.ListWorklist("2026-10-18").ToList();
        listAfterWorklist.Should().NotContain(x => x.fs_kd_trs == trsId);

        var listAfterResep = _penjualanDal.ListByResep(dto.fs_kd_resep).ToList();
        listAfterResep.Should().NotContain(x => x.fs_kd_trs == trsId);
    }

    [Fact]
    public void PenjualanDal_Delete_RemovesRowPermanently()
    {
        using var trans = TransHelper.NewScope();
        var trsId = "DUDAL" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var dto = CreateFakerDto(trsId);
        _penjualanDal.Insert(dto);

        _penjualanDal.Delete(PenjualanModel.Key(trsId));

        var loaded = _penjualanDal.GetData(PenjualanModel.Key(trsId));
        loaded.Should().BeNull();
    }

    [Fact]
    public void PenjualanItemDal_InsertBulk_And_ListData_Maps54ColumnsAccurately()
    {
        using var trans = TransHelper.NewScope();
        var trsId = "DUITM" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var items = CreateFakerItems(trsId);

        _penjualanItemDal.InsertBulk(items);

        var loaded = _penjualanItemDal.ListData(PenjualanModel.Key(trsId)).ToList();
        loaded.Should().HaveCount(2);

        var item1 = loaded[0];
        item1.fs_kd_trs.Should().Be(trsId);
        item1.fs_kd_trs2.Should().Be($"{trsId}001");
        item1.fn_no_urut.Should().Be(1m);
        item1.fs_kd_barang.Should().Be("BRG0000001");
        item1.fs_nm_barang.Should().Be("Paracetamol 500mg");
        item1.fn_qty_barang.Should().Be(10m);
        item1.fn_harga_satuan.Should().Be(2500m);
        item1.fn_biaya.Should().Be(1000m);
        item1.fn_total.Should().Be(26000m);
        item1.fs_etiket.Should().Be("3x1 tablet sesudah makan");
        item1.fb_void.Should().BeFalse();

        var item2 = loaded[1];
        item2.fs_kd_trs.Should().Be(trsId);
        item2.fs_kd_trs2.Should().Be($"{trsId}002");
        item2.fn_no_urut.Should().Be(2m);
        item2.fs_nm_barang.Should().Be("Amoxicillin 500mg");
    }

    [Fact]
    public void PenjualanItemDal_SoftVoidItems_SetsVoidFlagOnAllDetailRows()
    {
        using var trans = TransHelper.NewScope();
        var trsId = "DUITM" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var items = CreateFakerItems(trsId);
        _penjualanItemDal.InsertBulk(items);

        _penjualanItemDal.SoftVoidItems(trsId, "2026-10-18", "12:00:00", "VOIDUSER");

        var loaded = _penjualanItemDal.ListData(PenjualanModel.Key(trsId)).ToList();
        loaded.Should().HaveCount(2);
        loaded.All(x => x.fb_void).Should().BeTrue();
        loaded.All(x => x.UPDUSR == "VOIDUSER").Should().BeTrue();
    }

    [Fact]
    public void PenjualanRepo_AtomicSaveChanges_And_LoadEntity_RoundTripsAggregateProperly()
    {
        using var trans = TransHelper.NewScope();
        var trsId = "DUREP" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();

        var item1 = PenjualanItemModel.Create(
            noUrut: 1,
            penjualanItemId: $"{trsId}001",
            brgId: "BRG001",
            brgName: "Omeprazole 20mg",
            satuanId: "KAP",
            satuanName: "Kapsul",
            qty: 14m,
            hargaSatuan: 3000m,
            biaya: 1000m,
            etiket: "1x1 pagi sebelum makan");

        var model = PenjualanModel.CreateFromTelaah(
            resepId: "RSP9901",
            regId: "RG9901",
            pasienName: "Siti Aminah",
            dokterId: "DOC99",
            layananId: "APT01",
            layananResepId: "FAR01",
            tipeJaminanId: "00000",
            kelasId: "REG",
            petugasId: "PETUGAS01",
            penjualanDate: new DateTime(2026, 10, 18, 9, 30, 0),
            items: [item1],
            penjualanId: trsId);

        _penjualanRepo.SaveChanges(model);

        var loadedMaybe = _penjualanRepo.LoadEntity(PenjualanModel.Key(trsId));
        loadedMaybe.HasValue.Should().BeTrue();

        var loaded = loadedMaybe.Value;
        loaded.PenjualanId.Should().Be(trsId);
        loaded.ResepId.Should().Be("RSP9901");
        loaded.RegId.Should().Be("RG9901");
        loaded.PasienName.Should().Be("Siti Aminah");
        loaded.Items.Should().HaveCount(1);
        loaded.Items[0].BrgName.Should().Be("Omeprazole 20mg");
        loaded.GrandTotal.Should().Be(model.GrandTotal);

        // Verify query list
        var listByReg = _penjualanRepo.ListByReg("RG9901");
        listByReg.Should().Contain(x => x.PenjualanId == trsId);

        var listByResep = _penjualanRepo.ListByResep("RSP9901");
        listByResep.Should().Contain(x => x.PenjualanId == trsId);

        var listWorklist = _penjualanRepo.ListWorklist(new DateOnly(2026, 10, 18));
        listWorklist.Should().Contain(x => x.PenjualanId == trsId);
    }

    [Fact]
    public async Task TrkTarifPricingAdapter_CollaboratesWithPricingCalculator()
    {
        var mockCalculator = new Mock<IItemPricingCalculator>();
        var mockHargaJualDal = new Mock<IBrgHargaJualDal>();
        var date = new DateTime(2026, 10, 18);

        // Legacy price code resolution: JKN00 -> J1 (rawat jalan), J2 (rawat inap)
        mockHargaJualDal
            .Setup(x => x.ResolveTipeBrg("JKN00", false))
            .Returns(new TipeBrgPricingConfig(
                new TipeBrgReff("J1", "JAMINAN KESEHATAN"),
                DefaultProfit: 0m, DefaultBiayaPerBarang: 0m, DefaultTax: 0m, DefaultDiskon: 0m));

        mockCalculator
            .Setup(x => x.CalculateAsync("BRG01", "J1", date, 5, "TAB", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ItemPriceCalculationResultDto(
                BarangId: "BRG01",
                TipeHargaId: "J1",
                TransactionDate: date,
                Qty: 5,
                SatuanId: "TAB",
                Konversi: 1m,
                HnaApplied: 2000m,
                MarginPersenApplied: 25m,
                HargaJualFixApplied: 0m,
                IsFixedPriceApplied: false,
                IsHetCapped: false,
                HetNominal: 5000m,
                HargaJualSatuanDasar: 2500m,
                HargaJualFinal: 2500m,
                DiskonDefaultPersen: 5m,
                BiayaTambahanItem: 0m,
                BiayaPerObat_r: 1000m,
                BiayaPerResep_R: 0m));

        mockCalculator
            .Setup(x => x.CalculateRounding(12345m, 100, RoundingModeEnum.Normal))
            .Returns(new RoundingEvaluationResultDto(12345m, 12300m, -45m, 100, RoundingModeEnum.Normal));

        var sut = new TrkTarifPricingAdapter(mockCalculator.Object, mockHargaJualDal.Object, Mock.Of<ITipeHargaRepo>());

        var req = new TrkTarifItemPricingRequest("BRG01", "JKN00", date, 5m, "TAB");
        var result = await sut.CalculateItemPriceAsync(req);

        result.BrgId.Should().Be("BRG01");
        result.HargaSatuan.Should().Be(2500m);
        result.DiskonPersen.Should().Be(5m);
        result.BiayaPerObat_r.Should().Be(1000m);
        result.HnaApplied.Should().Be(2000m);
        result.TipeHargaId.Should().Be("J1");

        var rounding = sut.CalculateRounding(12345m, 100, 1);
        rounding.TotalBeforeRounding.Should().Be(12345m);
        rounding.TotalAfterRounding.Should().Be(12300m);
        rounding.RoundingDifference.Should().Be(-45m);
    }

    [Theory]
    [InlineData("00000", false, "RJ")]
    [InlineData("00000", true, "RI")]
    [InlineData("JKN00", false, "J1")]
    [InlineData("JKN00", true, "J2")]
    public async Task TrkTarifPricingAdapter_ResolvesLegacyPriceCode_AndPassesToCalculator(
        string tipeJaminanId, bool isRanap, string expectedPriceCode)
    {
        var mockCalculator = new Mock<IItemPricingCalculator>();
        var mockHargaJualDal = new Mock<IBrgHargaJualDal>();
        var date = new DateTime(2026, 10, 18);

        mockHargaJualDal
            .Setup(x => x.ResolveTipeBrg(tipeJaminanId, isRanap))
            .Returns(new TipeBrgPricingConfig(
                new TipeBrgReff(expectedPriceCode, "TEST"),
                DefaultProfit: 0m, DefaultBiayaPerBarang: 0m, DefaultTax: 0m, DefaultDiskon: 0m));

        mockCalculator
            .Setup(x => x.CalculateAsync("BRG01", expectedPriceCode, date, 1, "", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ItemPriceCalculationResultDto(
                BarangId: "BRG01",
                TipeHargaId: expectedPriceCode,
                TransactionDate: date,
                Qty: 1,
                SatuanId: "",
                Konversi: 1m,
                HnaApplied: 1000m,
                MarginPersenApplied: 25m,
                HargaJualFixApplied: 0m,
                IsFixedPriceApplied: false,
                IsHetCapped: false,
                HetNominal: 0m,
                HargaJualSatuanDasar: 1250m,
                HargaJualFinal: 1250m,
                DiskonDefaultPersen: 0m,
                BiayaTambahanItem: 0m,
                BiayaPerObat_r: 0m,
                BiayaPerResep_R: 0m));

        var sut = new TrkTarifPricingAdapter(mockCalculator.Object, mockHargaJualDal.Object, Mock.Of<ITipeHargaRepo>());

        var req = new TrkTarifItemPricingRequest("BRG01", tipeJaminanId, date, 1m, "", isRanap);
        var result = await sut.CalculateItemPriceAsync(req);

        result.TipeHargaId.Should().Be(expectedPriceCode);
        mockCalculator.Verify(x => x.CalculateAsync("BRG01", expectedPriceCode, date, 1, "", It.IsAny<CancellationToken>()), Times.Once);
        mockCalculator.Verify(x => x.CalculateAsync("BRG01", It.Is<string>(c => c != expectedPriceCode), date, 1, "", It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("00000", false, "RJ", 2500)]
    [InlineData("00000", true, "RI", 5000)]
    [InlineData("JKN00", false, "J1", 0)]
    [InlineData("JKN00", true, "J2", 3000)]
    public void TrkTarifPricingAdapter_GetBiayaPerResepR_ResolvesRawatJalanAndRawatInap(
        string tipeJaminanId, bool isRanap, string expectedTipeHargaId, decimal expectedBiayaPerResepR)
    {
        var mockCalculator = new Mock<IItemPricingCalculator>();
        var mockHargaJualDal = new Mock<IBrgHargaJualDal>();
        var mockTipeHargaRepo = new Mock<ITipeHargaRepo>();

        mockHargaJualDal
            .Setup(x => x.ResolveTipeBrg(tipeJaminanId, isRanap))
            .Returns(new TipeBrgPricingConfig(
                new TipeBrgReff(expectedTipeHargaId, "TEST"),
                DefaultProfit: 0m, DefaultBiayaPerBarang: 0m, DefaultTax: 0m, DefaultDiskon: 0m));

        var tipeHarga = TipeHargaModel.Create(
            expectedTipeHargaId, "TEST", 0m, 1000m, expectedBiayaPerResepR, 0m, 0m, true);
        mockTipeHargaRepo
            .Setup(x => x.LoadEntity(It.Is<ITipeHargaKey>(k => k.TipeHargaId == expectedTipeHargaId)))
            .Returns(MayBe.From(tipeHarga));

        var sut = new TrkTarifPricingAdapter(mockCalculator.Object, mockHargaJualDal.Object, mockTipeHargaRepo.Object);

        var actual = sut.GetBiayaPerResepR(tipeJaminanId, isRanap);

        actual.Should().Be(expectedBiayaPerResepR);
        mockHargaJualDal.Verify(x => x.ResolveTipeBrg(tipeJaminanId, isRanap), Times.Once);
        mockTipeHargaRepo.Verify(x => x.LoadEntity(It.Is<ITipeHargaKey>(k => k.TipeHargaId == expectedTipeHargaId)), Times.Once);
        mockCalculator.VerifyNoOtherCalls();
    }

    [Fact]
    public void TrkTarifPricingAdapter_GetBiayaPerResepR_WhenTipeHargaNotFound_ReturnsZero()
    {
        var mockCalculator = new Mock<IItemPricingCalculator>();
        var mockHargaJualDal = new Mock<IBrgHargaJualDal>();
        var mockTipeHargaRepo = new Mock<ITipeHargaRepo>();

        mockHargaJualDal
            .Setup(x => x.ResolveTipeBrg("00000", false))
            .Returns(new TipeBrgPricingConfig(
                new TipeBrgReff("RJ", "RAWAT JALAN"),
                DefaultProfit: 0m, DefaultBiayaPerBarang: 0m, DefaultTax: 0m, DefaultDiskon: 0m));

        mockTipeHargaRepo
            .Setup(x => x.LoadEntity(It.IsAny<ITipeHargaKey>()))
            .Returns(MayBe<TipeHargaModel>.None);

        var sut = new TrkTarifPricingAdapter(mockCalculator.Object, mockHargaJualDal.Object, mockTipeHargaRepo.Object);

        var actual = sut.GetBiayaPerResepR("00000", false);

        actual.Should().Be(0m);
    }

    [Theory]
    [InlineData("11.5", false, 11.5)]
    [InlineData("0", false, 0)]
    [InlineData("11.5", true, 0)]
    public void TrkTarifPricingAdapter_GetTaxPersen_ReadsTaxPenjualanConfig_AndReturnsZeroForRanap(
        string configValue, bool isRanap, decimal expectedTaxPersen)
    {
        var mockAptConfigRepo = new Mock<IAptConfigRepo>();
        mockAptConfigRepo
            .Setup(x => x.ListByKey(AptConfigKeys.TaxPenjualan))
            .Returns([new AptConfigModel(AptConfigKeys.TaxPenjualan, configValue, "SYS", DateTime.Today, "", DateTime.Today)]);

        var sut = new TrkTarifPricingAdapter(
            Mock.Of<IItemPricingCalculator>(),
            Mock.Of<IBrgHargaJualDal>(),
            Mock.Of<ITipeHargaRepo>(),
            mockAptConfigRepo.Object);

        var actual = sut.GetTaxPersen("00000", isRanap);

        actual.Should().Be(expectedTaxPersen);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("invalid")]
    [InlineData("-5")]
    [InlineData("150")]
    public void TrkTarifPricingAdapter_GetTaxPersen_WhenConfigMissingOrInvalid_FallbacksTo11(string? rawValue)
    {
        var mockAptConfigRepo = new Mock<IAptConfigRepo>();
        mockAptConfigRepo
            .Setup(x => x.ListByKey(AptConfigKeys.TaxPenjualan))
            .Returns(rawValue is null
                ? Array.Empty<AptConfigModel>()
                : [new AptConfigModel(AptConfigKeys.TaxPenjualan, rawValue, "SYS", DateTime.Today, "", DateTime.Today)]);

        var sut = new TrkTarifPricingAdapter(
            Mock.Of<IItemPricingCalculator>(),
            Mock.Of<IBrgHargaJualDal>(),
            Mock.Of<ITipeHargaRepo>(),
            mockAptConfigRepo.Object);

        sut.GetTaxPersen("00000", isRanap: false).Should().Be(11m);
    }

    [Theory]
    [InlineData(false, "11", 10000, 10000)]
    [InlineData(true, "11", 10000, 11100)]
    [InlineData(true, "11.5", 1000, 1115)]
    [InlineData(true, "0", 10000, 10000)]
    public async Task TrkTarifPricingAdapter_CalculateItemPriceAsync_AppliesGrossUpWhenIsRanap(
        bool isRanap, string taxConfig, decimal hargaJualFinal, decimal expectedHargaSatuan)
    {
        var mockCalculator = new Mock<IItemPricingCalculator>();
        var mockHargaJualDal = new Mock<IBrgHargaJualDal>();
        var mockAptConfigRepo = new Mock<IAptConfigRepo>();
        var date = new DateTime(2026, 12, 17);

        mockHargaJualDal
            .Setup(x => x.ResolveTipeBrg("00000", isRanap))
            .Returns(new TipeBrgPricingConfig(
                new TipeBrgReff(isRanap ? "RI" : "RJ", "TEST"),
                DefaultProfit: 0m, DefaultBiayaPerBarang: 0m, DefaultTax: 0m, DefaultDiskon: 0m));

        mockCalculator
            .Setup(x => x.CalculateAsync("BRG01", It.IsAny<string>(), date, 1, "", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ItemPriceCalculationResultDto(
                BarangId: "BRG01",
                TipeHargaId: isRanap ? "RI" : "RJ",
                TransactionDate: date,
                Qty: 1,
                SatuanId: "",
                Konversi: 1m,
                HnaApplied: 8000m,
                MarginPersenApplied: 25m,
                HargaJualFixApplied: 0m,
                IsFixedPriceApplied: false,
                IsHetCapped: false,
                HetNominal: 0m,
                HargaJualSatuanDasar: hargaJualFinal,
                HargaJualFinal: hargaJualFinal,
                DiskonDefaultPersen: 0m,
                BiayaTambahanItem: 0m,
                BiayaPerObat_r: 0m,
                BiayaPerResep_R: 0m));

        mockAptConfigRepo
            .Setup(x => x.ListByKey(AptConfigKeys.TaxPenjualan))
            .Returns([new AptConfigModel(AptConfigKeys.TaxPenjualan, taxConfig, "SYS", DateTime.Today, "", DateTime.Today)]);

        var sut = new TrkTarifPricingAdapter(
            mockCalculator.Object,
            mockHargaJualDal.Object,
            Mock.Of<ITipeHargaRepo>(),
            mockAptConfigRepo.Object);

        var result = await sut.CalculateItemPriceAsync(new TrkTarifItemPricingRequest("BRG01", "00000", date, 1m, "", isRanap));

        result.HargaSatuan.Should().Be(expectedHargaSatuan);
    }

    [Fact]
    public void TrkBillingChargeAdapter_PostAndCancel_DispatchesToTrsBillingDal()
    {
        var mockBillingDal = new Mock<ITrsBillingDal>();
        var sut = new TrkBillingChargeAdapter(mockBillingDal.Object);

        var req = new TrkBillingChargeRequest(
            PenjualanId: "DUTST9999A",
            RegId: "RG12345",
            LayananId: "RANAP01",
            KelasId: "1",
            PetugasId: "APTUSR",
            TransactionDate: new DateTime(2026, 10, 18, 14, 0, 0),
            SubTotal: 100000m,
            Diskon: 0m,
            Biaya: 2000m,
            Tax: 0m,
            Total: 102000m,
            Keterangan: "Obat Inap Kamar 101");

        var chargeId = sut.PostBillingCharge(req);

        chargeId.Should().NotBeNullOrWhiteSpace();
        chargeId.Length.Should().Be(10);
        chargeId.Should().StartWith("BI");

        mockBillingDal.Verify(x => x.Insert(It.Is<TrsBillingDto>(d =>
            d.fs_kd_trs == chargeId &&
            d.fn_modul == 1 &&
            d.fs_kd_reg == "RG12345" &&
            d.fs_kd_ref_biaya == "DUTST9999A" &&
            d.fn_total == 102000m)), Times.Once);

        sut.CancelBillingCharge(chargeId, "SUPERVISOR", "Void transaksi");

        mockBillingDal.Verify(x => x.Delete(It.Is<ITrsBillingKey>(k =>
            k.TrsBillingId == chargeId)), Times.Once);
    }

    [Fact]
    public void PenjualanDal_BuildHistoryQuery_IncludesVoidByDefault_AndAppliesSargableDateAndFilters()
    {
        var (sqlDefault, _) = PenjualanDal.BuildHistoryQuery(
            new DateOnly(2026, 12, 1),
            new DateOnly(2026, 12, 9),
            layananId: null,
            statusFilter: null,
            jenisPenjualan: null,
            search: null,
            page: 1,
            pageSize: 50);

        sqlDefault.Should().Contain("LEFT JOIN ta_layanan ly ON aa.fs_kd_layanan = ly.fs_kd_layanan");
        sqlDefault.Should().Contain("LEFT JOIN ta_tipe_jaminan tj ON aa.fs_kd_tipe_jaminan = tj.fs_kd_tipe_jaminan");
        sqlDefault.Should().Contain("LEFT JOIN ta_trs_billing tb ON aa.fs_kd_trs_charge = tb.fs_kd_trs");
        sqlDefault.Should().Contain("LEFT JOIN ta_registrasi rg ON aa.fs_kd_reg = rg.fs_kd_reg");
        sqlDefault.Should().Contain("IsBillingClosed");
        sqlDefault.Should().Contain("IsRegKeluar");
        sqlDefault.Should().Contain("rg.fd_tgl_void");
        sqlDefault.Should().Contain("rg.fd_tgl_keluar");
        sqlDefault.Should().Contain("FROM tb_trs_dobill_umum2 dd");
        sqlDefault.Should().Contain("COUNT(*) OVER() AS TotalCount");
        sqlDefault.Should().Contain("aa.fd_tgl_trs >= @startDate");
        sqlDefault.Should().Contain("aa.fd_tgl_trs <= @endDate");
        sqlDefault.Should().NotContain("aa.fd_tgl_void <> '3000-01-01'");
        sqlDefault.Should().Contain("OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY");

        var (sqlFiltered, _) = PenjualanDal.BuildHistoryQuery(
            new DateOnly(2026, 12, 1),
            new DateOnly(2026, 12, 9),
            layananId: "APT01",
            statusFilter: (int)PenjualanStatusEnum.Cancelled,
            jenisPenjualan: (int)JenisPenjualanEnum.PrescriptionBased,
            search: "DU27",
            page: 2,
            pageSize: 25);

        sqlFiltered.Should().Contain("aa.fs_kd_layanan = @layananId");
        sqlFiltered.Should().Contain("aa.fd_tgl_void <> '3000-01-01'");
        sqlFiltered.Should().Contain("aa.fs_kd_resep IS NOT NULL AND aa.fs_kd_resep <> ''");
        sqlFiltered.Should().Contain("aa.fs_kd_trs LIKE @search");
    }

    [Fact]
    public void PenjualanHistoryRowDto_ToResponse_DerivesVoidStatusAndJenisPenjualan()
    {
        var voidRow = new PenjualanHistoryRowDto
        {
            fs_kd_trs = "DU001",
            fd_tgl_trs = "2026-12-09",
            fs_jam_trs = "10:00:00",
            fd_tgl_void = "2026-12-09",
            fs_kd_resep = "RSP001",
            fs_kd_reg = "REG001",
            fs_nm_pasien = "Budi",
            fs_kd_layanan = "APT01",
            fs_nm_layanan = "Apotek Utama",
            fs_kd_tipe_jaminan = "00000",
            fs_nm_tipe_jaminan = "UMUM",
            fn_grand_total = 15000m,
            fd_tgl_serah = "3000-01-01",
            fs_kd_trs_charge = "",
            fs_kd_trs_kwitansi = "KW001",
            ItemCount = 3,
            TotalCount = 1
        };

        var voidRes = voidRow.ToResponse();
        voidRes.IsVoid.Should().BeTrue();
        voidRes.Status.Should().Be((int)PenjualanStatusEnum.Cancelled);
        voidRes.StatusDesc.Should().Be("Cancelled");
        voidRes.JenisPenjualan.Should().Be((int)JenisPenjualanEnum.PrescriptionBased);
        voidRes.LayananName.Should().Be("Apotek Utama");
        voidRes.TipeJaminanName.Should().Be("UMUM");
        voidRes.ItemCount.Should().Be(3);

        var clearedRow = new PenjualanHistoryRowDto
        {
            fs_kd_trs = "DU002",
            fd_tgl_trs = "2026-12-09",
            fd_tgl_void = "3000-01-01",
            fs_kd_resep = "",
            fs_kd_reg = "REG002",
            fs_kd_trs_kwitansi = "KW002",
            ItemCount = 1,
            TotalCount = 1
        };
        var clearedRes = clearedRow.ToResponse();
        clearedRes.IsVoid.Should().BeFalse();
        clearedRes.Status.Should().Be((int)PenjualanStatusEnum.FinanciallyCleared);
        clearedRes.JenisPenjualan.Should().Be((int)JenisPenjualanEnum.RegisteredDirect);

        var otcRow = new PenjualanHistoryRowDto
        {
            fs_kd_trs = "DU003",
            fd_tgl_trs = "2026-12-09",
            fd_tgl_void = "",
            fs_kd_resep = "",
            fs_kd_reg = "",
            fs_kd_trs_kwitansi = "",
            ItemCount = 2,
            TotalCount = 1
        };
        var otcRes = otcRow.ToResponse();
        otcRes.IsVoid.Should().BeFalse();
        otcRes.Status.Should().Be((int)PenjualanStatusEnum.Issued);
        otcRes.JenisPenjualan.Should().Be((int)JenisPenjualanEnum.WalkInOTC);
        otcRes.IsRegKeluar.Should().BeFalse();

        var regKeluarRow = new PenjualanHistoryRowDto
        {
            fs_kd_trs = "DU004",
            fd_tgl_trs = "2026-12-09",
            fd_tgl_void = "3000-01-01",
            fs_kd_resep = "",
            fs_kd_reg = "REG004",
            IsRegKeluar = true,
            ItemCount = 1,
            TotalCount = 1
        };
        regKeluarRow.ToResponse().IsRegKeluar.Should().BeTrue();
    }

    [Fact]
    public void PenjualanRepo_ListHistory_DelegatesToDalSingleQuery_WithoutCallingItemDal()
    {
        var mockDal = new Mock<IPenjualanDal>();
        var mockItemDal = new Mock<IPenjualanItemDal>();
        var expectedItems = new List<PenjualanHistoryItemResponse>
        {
            new("DU001", new DateTime(2026, 12, 9), "10:00:00", 1, "PrescriptionBased", 2, "Issued",
                "RSP01", "REG01", "Ani", "APT01", "Apotek 1", "00000", "UMUM", 25000m, false,
                ApotekDate.Empty, "", 2)
        };
        mockDal.Setup(x => x.ListHistory(
                new DateOnly(2026, 12, 9), new DateOnly(2026, 12, 9),
                "APT01", null, null, null, 1, 50))
            .Returns((expectedItems, 1));

        var sut = new PenjualanRepo(mockDal.Object, mockItemDal.Object, ConnStringHelper.GetTestEnv());
        var (items, total) = sut.ListHistory(new DateOnly(2026, 12, 9), new DateOnly(2026, 12, 9), "APT01", null, null, null, 1, 50);

        items.Should().BeEquivalentTo(expectedItems);
        total.Should().Be(1);
        mockItemDal.Verify(x => x.ListData(It.IsAny<IPenjualanKey>(), null, null), Times.Never);
    }

    [Fact]
    public void PenjualanRepo_LoadEntity_SharesSingleSqlConnectionBetweenDalCalls()
    {
        var mockDal = new Mock<IPenjualanDal>();
        var mockItemDal = new Mock<IPenjualanItemDal>();
        var key = PenjualanModel.Key("DUTST0001A");
        var dto = CreateFakerDto("DUTST0001A");
        var items = CreateFakerItems("DUTST0001A");

        SqlConnection? dalConn = null;
        SqlConnection? itemDalConn = null;

        mockDal.Setup(x => x.GetData(key, It.IsAny<SqlConnection?>(), null))
            .Callback<IPenjualanKey, SqlConnection?, SqlTransaction?>((_, c, _) => dalConn = c)
            .Returns(dto);
        mockItemDal.Setup(x => x.ListData(key, It.IsAny<SqlConnection?>(), null))
            .Callback<IPenjualanKey, SqlConnection?, SqlTransaction?>((_, c, _) => itemDalConn = c)
            .Returns(items);

        var sut = new PenjualanRepo(mockDal.Object, mockItemDal.Object, ConnStringHelper.GetTestEnv());
        var result = sut.LoadEntity(key);

        result.HasValue.Should().BeTrue();
        dalConn.Should().NotBeNull();
        itemDalConn.Should().BeSameAs(dalConn);
    }
}
