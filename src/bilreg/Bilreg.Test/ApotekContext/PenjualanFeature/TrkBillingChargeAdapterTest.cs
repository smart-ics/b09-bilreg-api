using Bilreg.Application.ApotekContext.PenjualanFeature;
using Bilreg.Domain.PaymentContext.TrsBillFeature;
using Bilreg.Domain.PaymentContext.TrsBillingFeature;
using Bilreg.Infrastructure.ApotekContext.PenjualanFeature;
using Bilreg.Infrastructure.PaymentContext.TrsBillingFeature;
using FluentAssertions;
using Moq;

namespace Bilreg.Test.ApotekContext.PenjualanFeature;

public class TrkBillingChargeAdapterTest
{
    private static TrsBillingDto CreateExistingDto(string chargeId) => new(
        fs_kd_trs: chargeId,
        fn_modul: 1,
        fd_tgl_trs: "2026-10-18",
        fs_jam_trs: "10:00:00",
        fd_tgl_jam_trs: "2026-10-18 10:00:00",
        fs_kd_reg: "REG001",
        fs_kd_layanan: "APT01",
        fs_kd_kelas: "3",
        fs_kd_rekap_cetak: "",
        fs_kd_petugas: "USR1",
        fn_sub_total: 10000m,
        fn_diskon: 0m,
        fn_biaya: 500m,
        fn_tax: 1100m,
        fn_total: 11600m,
        fs_keterangan: "Penjualan Farmasi DU0000001A",
        fs_keterangan2: "",
        fs_kd_ref_biaya: "DU0000001A",
        fn_qty: 1,
        fs_kd_trs_main: "",
        fs_mr: "",
        fs_nm_pasien: "",
        fs_nm_layanan: "",
        fs_nm_kelas: "",
        fs_nm_rekap_cetak: "");

    [Fact]
    public async Task UpdateBillingChargeAsync_updates_amounts_and_preserves_immutable_keys()
    {
        var dalMock = new Mock<ITrsBillingDal>();
        var existing = CreateExistingDto("BI0000001A");
        dalMock.Setup(x => x.GetData(It.Is<ITrsBillingKey>(k => k.TrsBillingId == "BI0000001A")))
            .Returns(existing);

        TrsBillingDto? captured = null;
        dalMock.Setup(x => x.Update(It.IsAny<TrsBillingDto>()))
            .Callback<TrsBillingDto>(dto => captured = dto);

        var sut = new TrkBillingChargeAdapter(dalMock.Object);
        var updatedAt = new DateTime(2026, 10, 18, 15, 30, 0);
        var request = new TrkBillingChargeRequest(
            PenjualanId: "DU0000001A",
            RegId: "REG001",
            LayananId: "APT01",
            KelasId: "3",
            PetugasId: "USR2",
            TransactionDate: updatedAt,
            SubTotal: 20000m,
            Diskon: 1000m,
            Biaya: 1500m,
            Tax: 2200m,
            Total: 22700m);

        await sut.UpdateBillingChargeAsync("BI0000001A", request);

        captured.Should().NotBeNull();
        captured!.fs_kd_trs.Should().Be("BI0000001A");
        captured.fs_kd_reg.Should().Be("REG001");
        captured.fs_kd_layanan.Should().Be("APT01");
        captured.fs_kd_kelas.Should().Be("3");
        captured.fs_kd_rekap_cetak.Should().Be("");
        captured.fs_kd_ref_biaya.Should().Be("DU0000001A");

        captured.fn_sub_total.Should().Be(20000m);
        captured.fn_diskon.Should().Be(1000m);
        captured.fn_biaya.Should().Be(1500m);
        captured.fn_tax.Should().Be(2200m);
        captured.fn_total.Should().Be(22700m);
        captured.fd_tgl_jam_trs.Should().Be("2026-10-18 15:30:00");
    }

    [Fact]
    public void UpdateBillingCharge_throws_when_charge_row_missing()
    {
        var dalMock = new Mock<ITrsBillingDal>();
        dalMock.Setup(x => x.GetData(It.IsAny<ITrsBillingKey>()))
            .Returns((TrsBillingDto)null!);

        var sut = new TrkBillingChargeAdapter(dalMock.Object);
        var request = new TrkBillingChargeRequest(
            "DU0000001A", "REG001", "APT01", "3", "USR1", DateTime.Now,
            1000m, 0m, 0m, 0m, 1000m);

        var act = () => sut.UpdateBillingCharge("BI_MISSING", request);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*BI_MISSING*");
    }
}
