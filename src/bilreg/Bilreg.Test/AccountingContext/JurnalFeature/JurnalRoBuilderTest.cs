using Bilreg.Domain.AccountingContext.JurnalFeature;
using Bilreg.Domain.AccountingContext.UnitFeature;
using FluentAssertions;

namespace Bilreg.Test.AccountingContext.JurnalFeature;

public class JurnalRoBuilderTest
{
    private static JurnalRoContext CreateBaseContext(
        JurnalRoCoaParams? coaParams = null,
        JurnalRoBiayaTambahan? biayaTambahan = null,
        IReadOnlyList<JurnalRoAlokasiItem>? listAlokasi = null,
        decimal bypriNilaiJasa = 0m,
        decimal bypriNilaiObat = 0m,
        decimal nilaiHutangLalu = 0m,
        decimal nilaiPelunasanHutangRegLama = 0m,
        IReadOnlyList<JurnalRoPelunasanItem>? listPelunasan = null)
    {
        return new JurnalRoContext(
            RegId: "RG00012345",
            PasienId: "MR00009876",
            NamaPasien: "BUDI SANTOSO",
            TglMasuk: new DateOnly(2026, 12, 10),
            TglJamKeluar: new DateTime(2026, 12, 16, 14, 30, 0),
            PetugasId: "USR01",
            KodePegawaiKasir: "KSR01",
            Unit: new UnitReff("UN01", "IGD"),
            Jk: new JkReff("JK1", "Rawat Jalan"),
            KodePiutangTipe: "PT01",
            CoaParams: coaParams ?? new JurnalRoCoaParams("410.01", "410.02", "410.03", "114.01"),
            BiayaTambahan: biayaTambahan ?? new JurnalRoBiayaTambahan(0m, "", 0m, "", 0m, "", 0m, ""),
            ListAlokasi: listAlokasi ?? [],
            BypriNilaiJasa: bypriNilaiJasa,
            BypriNilaiObat: bypriNilaiObat,
            NilaiHutangLalu: nilaiHutangLalu,
            NilaiPelunasanHutangRegLama: nilaiPelunasanHutangRegLama,
            ListPelunasan: listPelunasan ?? []);
    }

    private static void AssertBalanced(JurnalType jurnal)
    {
        var details = jurnal.ListJurnal2.OfType<Jurnal2RoType>().ToList();
        details.Should().OnlyContain(d => d.NilaiJurnal.NilaiD >= 0m && d.NilaiJurnal.NilaiK >= 0m);
        details.Should().OnlyContain(d => !(d.NilaiJurnal.NilaiD == 0m && d.NilaiJurnal.NilaiK == 0m));

        var totalD = details.Sum(d => d.NilaiJurnal.NilaiD);
        var totalK = details.Sum(d => d.NilaiJurnal.NilaiK);
        totalD.Should().Be(totalK);
    }

    [Fact]
    public void ScenarioA_JaminanAndBykasAndAdminAndNegativeRounding_ShouldBuildBalancedRoJournal()
    {
        var ctx = CreateBaseContext(
            biayaTambahan: new JurnalRoBiayaTambahan(
                BiayaAdministrasi: 20_000m, ReffBlAdmin: "",
                BiayaMeterai: 0m, ReffBlMaterai: "",
                BiayaPembulatanJasa: -50m, ReffBlBulatJasa: "",
                BiayaPembulatanObat: 0m, ReffBlBulatObat: ""),
            listAlokasi:
            [
                new JurnalRoAlokasiItem("JMN01", "113.01", 800_000m, 400_000m, "JMN01", IsKasBank: false),
                new JurnalRoAlokasiItem("BYKAS", "111.01", 200_000m, 119_950m, "", IsKasBank: false)
            ]);

        var jurnal = JurnalRoBuilder.Build(ctx);

        jurnal.JurnalId.Should().Be("RO00012345");
        jurnal.TglJurnal.Should().Be(new DateTime(2026, 12, 16, 14, 30, 0));
        jurnal.Keterangan.RefBukti1.Should().Be("RG00012345 - 00009876");
        jurnal.Keterangan.Keterangan.Should().Be("RG00012345 - 00009876\nBUDI SANTOSO\nTgl : 10-12-2026 s/d 16-12-2026");

        var rows = jurnal.ListJurnal2.OfType<Jurnal2RoType>().ToList();
        rows.Should().HaveCount(5);

        // 1. Biaya Admin (Kredit)
        rows[0].NilaiJurnal.RekId.Should().Be("410.01");
        rows[0].NilaiJurnal.NilaiD.Should().Be(0m);
        rows[0].NilaiJurnal.NilaiK.Should().Be(20_000m);

        // 2. Pembulatan Jasa -50 -> dinormalisasi ke Debit 50
        rows[1].NilaiJurnal.RekId.Should().Be("410.03");
        rows[1].NilaiJurnal.NilaiD.Should().Be(50m);
        rows[1].NilaiJurnal.NilaiK.Should().Be(0m);

        // 3. Piutang Penjamin JMN01
        rows[2].NilaiJurnal.RekId.Should().Be("113.01");
        rows[2].NilaiJurnal.NilaiD.Should().Be(1_200_000m);
        rows[2].NilaiJurnal.NilaiK.Should().Be(0m);
        rows[2].KodeJaminanS03.Should().Be("JAMINANJMN01");
        rows[2].KodePegawaiKasirS00.Should().Be("KSR01");
        rows[2].TglJatuhTempoDmyS05.Should().Be("16-12-2026");
        rows[2].KodePiutangTipeS06.Should().Be("PT01");
        rows[2].NilaiJasa.Should().Be(800_000m);
        rows[2].NilaiObat.Should().Be(400_000m);
        rows[2].NilaiJurnal.Uraian.Should().Contain("Piutang Pasien Pulang");
        rows[2].NilaiJurnal.Uraian.Should().Contain("JASA PELAYANAN");
        rows[2].NilaiJurnal.Uraian.Should().Contain("OBAT");

        // 4. BYKAS
        rows[3].NilaiJurnal.RekId.Should().Be("111.01");
        rows[3].NilaiJurnal.NilaiD.Should().Be(319_950m);
        rows[3].NilaiJurnal.NilaiK.Should().Be(0m);
        rows[3].KodeJaminanS03.Should().Be("");
        rows[3].KodePegawaiKasirS00.Should().Be("KSR01");

        // 5. Pembalik PPDP = 1,519,950 - 19,950 - 0 = 1,500,000
        rows[4].NilaiJurnal.RekId.Should().Be("114.01");
        rows[4].NilaiJurnal.NilaiD.Should().Be(0m);
        rows[4].NilaiJurnal.NilaiK.Should().Be(1_500_000m);
        rows[4].RefIdS09.Should().Be("RG00012345");
        rows[4].KetTambahanS10.Should().Be("BUDI SANTOSO\r\n10-12-2026");

        AssertBalanced(jurnal);
    }

    [Fact]
    public void ScenarioB_BydpuAndBykasAndBypriAndPelunasanHutangLalu_ShouldApplyAntiDoubleLogicAndBalance()
    {
        // Total BYPRI di ta_registrasi3 = 350,000 (200,000 hutang lama + 150,000 hutang baru;
        // atau hutang lama 200,000 dan pelunasan reg lama = 0 di reg ini -> sisa yang dikurangkan 200,000)
        // Atau contoh: NilaiHutangLalu = 200,000, dilunasi = 200,000 -> xNilaiHutangLalu setelah dikurangi pelunasan = 0 -> BYPRI = 150,000
        var ctx = CreateBaseContext(
            listAlokasi:
            [
                new JurnalRoAlokasiItem("BYDPU", "211.01", 500_000m, 0m, "", IsKasBank: false),
                new JurnalRoAlokasiItem("BYKAS", "111.01", 300_000m, 150_000m, "", IsKasBank: false),
                new JurnalRoAlokasiItem("BYPRI", "113.00", 150_000m, 0m, "", IsKasBank: false)
            ],
            bypriNilaiJasa: 100_000m,
            bypriNilaiObat: 50_000m,
            nilaiHutangLalu: 200_000m,
            nilaiPelunasanHutangRegLama: 200_000m,
            listPelunasan:
            [
                new JurnalRoPelunasanItem("PT00000009", "RG00009999", "113.00", 200_000m)
            ]);

        var jurnal = JurnalRoBuilder.Build(ctx);
        var rows = jurnal.ListJurnal2.OfType<Jurnal2RoType>().ToList();

        rows.Should().HaveCount(5);

        // BYDPU
        rows[0].NilaiJurnal.NilaiD.Should().Be(500_000m);
        // BYKAS
        rows[1].NilaiJurnal.NilaiD.Should().Be(450_000m);
        // BYPRI
        rows[2].NilaiJurnal.NilaiD.Should().Be(150_000m);
        rows[2].KodeJaminanS03.Should().Be("JAMINAN000");
        rows[2].NilaiJasa.Should().Be(100_000m);
        rows[2].NilaiObat.Should().Be(50_000m);
        // Pelunasan Piutang Lalu
        rows[3].NilaiJurnal.RekId.Should().Be("113.00");
        rows[3].NilaiJurnal.NilaiK.Should().Be(200_000m);
        rows[3].RefIdS09.Should().Be("PT00000009");
        rows[3].KetTambahanS10.Should().Be("RG00009999");
        // PPDP = 1,100,000 - 0 - 200,000 = 900,000
        rows[4].NilaiJurnal.RekId.Should().Be("114.01");
        rows[4].NilaiJurnal.NilaiK.Should().Be(900_000m);

        AssertBalanced(jurnal);
    }

    [Fact]
    public void GivenNegativeBykasRefundWithBydpu_WhenBuild_ThenBykasNormalizedToCreditAndBalanced()
    {
        var ctx = CreateBaseContext(
            listAlokasi:
            [
                new JurnalRoAlokasiItem("BYDPU", "211.01", 500_000m, 0m, "", IsKasBank: false),
                new JurnalRoAlokasiItem("BYKAS", "111.01", -100_000m, 0m, "", IsKasBank: false)
            ]);

        var jurnal = JurnalRoBuilder.Build(ctx);
        var rows = jurnal.ListJurnal2.OfType<Jurnal2RoType>().ToList();

        rows.Should().HaveCount(3);
        rows[0].NilaiJurnal.NilaiD.Should().Be(500_000m);
        rows[1].NilaiJurnal.RekId.Should().Be("111.01");
        rows[1].NilaiJurnal.NilaiD.Should().Be(0m);
        rows[1].NilaiJurnal.NilaiK.Should().Be(100_000m);
        rows[2].NilaiJurnal.NilaiK.Should().Be(400_000m);

        AssertBalanced(jurnal);
    }

    [Fact]
    public void GivenBydpuAndByvch_WhenBuild_ThenBydpuAbsorbsByvchAndByvchProducesNoLine()
    {
        var ctx = CreateBaseContext(
            listAlokasi:
            [
                new JurnalRoAlokasiItem("BYDPU", "211.01", 300_000m, 0m, "", IsKasBank: false),
                new JurnalRoAlokasiItem("BYVCH", "211.02", 50_000m, 25_000m, "", IsKasBank: false)
            ]);

        var jurnal = JurnalRoBuilder.Build(ctx);
        var rows = jurnal.ListJurnal2.OfType<Jurnal2RoType>().ToList();

        rows.Should().HaveCount(2);
        rows[0].NilaiJurnal.RekId.Should().Be("211.01");
        rows[0].NilaiJurnal.NilaiD.Should().Be(375_000m);
        rows[1].NilaiJurnal.RekId.Should().Be("114.01");
        rows[1].NilaiJurnal.NilaiK.Should().Be(375_000m);

        AssertBalanced(jurnal);
    }

    [Fact]
    public void GivenBypriEqualsNilaiHutangLalu_WhenBuild_ThenBypriDebetIsZeroAndExcluded()
    {
        var ctx = CreateBaseContext(
            listAlokasi:
            [
                new JurnalRoAlokasiItem("BYKAS", "111.01", 100_000m, 0m, "", IsKasBank: false),
                new JurnalRoAlokasiItem("BYPRI", "113.00", 250_000m, 0m, "", IsKasBank: false)
            ],
            bypriNilaiJasa: 200_000m,
            bypriNilaiObat: 50_000m,
            nilaiHutangLalu: 250_000m);

        var jurnal = JurnalRoBuilder.Build(ctx);
        var rows = jurnal.ListJurnal2.OfType<Jurnal2RoType>().ToList();

        rows.Should().HaveCount(2);
        rows.Should().NotContain(r => r.KodeJaminanS03 == "JAMINAN000");
        rows[0].NilaiJurnal.NilaiD.Should().Be(100_000m);
        rows[1].NilaiJurnal.NilaiK.Should().Be(100_000m);

        AssertBalanced(jurnal);
    }

    [Fact]
    public void GivenReffBlPopulated_WhenBuild_ThenBiayaTambahanNotDuplicated()
    {
        var ctx = CreateBaseContext(
            biayaTambahan: new JurnalRoBiayaTambahan(
                BiayaAdministrasi: 20_000m, ReffBlAdmin: "BL00000001",
                BiayaMeterai: 10_000m, ReffBlMaterai: "BL00000002",
                BiayaPembulatanJasa: 50m, ReffBlBulatJasa: "BL00000003",
                BiayaPembulatanObat: -25m, ReffBlBulatObat: "BL00000004"),
            listAlokasi:
            [
                new JurnalRoAlokasiItem("BYKAS", "111.01", 100_000m, 0m, "", IsKasBank: false)
            ]);

        var jurnal = JurnalRoBuilder.Build(ctx);
        var rows = jurnal.ListJurnal2.OfType<Jurnal2RoType>().ToList();

        rows.Should().HaveCount(2);
        rows[0].NilaiJurnal.RekId.Should().Be("111.01");
        rows[0].NilaiJurnal.NilaiD.Should().Be(100_000m);
        rows[1].NilaiJurnal.RekId.Should().Be("114.01");
        rows[1].NilaiJurnal.NilaiK.Should().Be(100_000m);

        AssertBalanced(jurnal);
    }

    [Fact]
    public void GivenEmptyCoaParamsAndEmptyRekAlokasi_WhenBuild_ThenUsesLegacyFallbackPlaceholders()
    {
        var ctx = CreateBaseContext(
            coaParams: new JurnalRoCoaParams("", "", "", ""),
            biayaTambahan: new JurnalRoBiayaTambahan(
                BiayaAdministrasi: 10_000m, ReffBlAdmin: "",
                BiayaMeterai: 5_000m, ReffBlMaterai: "",
                BiayaPembulatanJasa: 100m, ReffBlBulatJasa: "",
                BiayaPembulatanObat: 50m, ReffBlBulatObat: ""),
            listAlokasi:
            [
                new JurnalRoAlokasiItem("BYKAS", "", 115_150m, 0m, "", IsKasBank: false)
            ]);

        var jurnal = JurnalRoBuilder.Build(ctx);
        var rows = jurnal.ListJurnal2.OfType<Jurnal2RoType>().ToList();

        rows.Should().HaveCount(6);
        rows[0].NilaiJurnal.RekId.Should().Be("By Adm19");
        rows[1].NilaiJurnal.RekId.Should().Be("By Meterai20");
        rows[2].NilaiJurnal.RekId.Should().Be("By Bulat Jasa21");
        rows[3].NilaiJurnal.RekId.Should().Be("By Bulat Obat22");
        rows[4].NilaiJurnal.RekId.Should().Be("Pembayaran23");
        rows[5].NilaiJurnal.RekId.Should().Be("PPDP24");
        rows[5].NilaiJurnal.NilaiK.Should().Be(100_000m);

        AssertBalanced(jurnal);
    }

    [Fact]
    public void GivenPenjaminKasBankAndBydpk_WhenBuild_ThenMapsUraianAndJaminanCorrectly()
    {
        var ctx = CreateBaseContext(
            listAlokasi:
            [
                new JurnalRoAlokasiItem("JMN99", "112.01", 250_000m, 50_000m, "JMN99", IsKasBank: true),
                new JurnalRoAlokasiItem("BYDPK", "211.03", 100_000m, 0m, "", IsKasBank: false)
            ]);

        var jurnal = JurnalRoBuilder.Build(ctx);
        var rows = jurnal.ListJurnal2.OfType<Jurnal2RoType>().ToList();

        rows.Should().HaveCount(3);
        rows[0].NilaiJurnal.Uraian.Should().Be("Setoran/Transfer Bank\r\nREGISTRASI KELUAR");
        rows[0].KodeJaminanS03.Should().Be("JAMINANJMN99");
        rows[0].NilaiJasa.Should().Be(0m);
        rows[0].NilaiObat.Should().Be(0m);

        rows[1].NilaiJurnal.Uraian.Should().Be("Deposit\r\nREGISTRASI KELUAR");
        rows[1].KodeJaminanS03.Should().Be("");

        AssertBalanced(jurnal);
    }
}
