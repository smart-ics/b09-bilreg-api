using Bilreg.Domain.ApotekContext.PenjualanFeature;
using Bilreg.Domain.PaymentContext.TrsBillFeature;
using Bilreg.Domain.PaymentContext.TrsBillingFeature;
using Bilreg.Infrastructure.ApotekContext.PenjualanFeature;
using Bilreg.Infrastructure.PaymentContext.TrsBillingFeature;
using FluentAssertions;
using Moq;

namespace Bilreg.Test.ApotekContext.PenjualanFeature;

public class TataRekeningInvoicePermissionAdapterTest
{
    private static TrsBillingDto CreateBillingDto(string chargeId, string rekapCetak) => new(
        fs_kd_trs: chargeId,
        fn_modul: 1,
        fd_tgl_trs: "2026-10-18",
        fs_jam_trs: "10:00:00",
        fd_tgl_jam_trs: "2026-10-18 10:00:00",
        fs_kd_reg: "REG001",
        fs_kd_layanan: "APT01",
        fs_kd_kelas: "3",
        fs_kd_rekap_cetak: rekapCetak,
        fs_kd_petugas: "USR1",
        fn_sub_total: 10000m,
        fn_diskon: 0m,
        fn_biaya: 0m,
        fn_tax: 0m,
        fn_total: 10000m,
        fs_keterangan: "Penjualan Farmasi",
        fs_keterangan2: "",
        fs_kd_ref_biaya: "DU0000001A",
        fn_qty: 1,
        fs_kd_trs_main: "",
        fs_mr: "",
        fs_nm_pasien: "",
        fs_nm_layanan: "",
        fs_nm_kelas: "",
        fs_nm_rekap_cetak: "");

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AllowsModification_returns_true_when_chargeId_is_empty(string chargeId)
    {
        var dalMock = new Mock<ITrsBillingDal>(MockBehavior.Strict);
        var sut = new TataRekeningInvoicePermissionAdapter(dalMock.Object);

        sut.AllowsModification(chargeId).Should().BeTrue();
        dalMock.VerifyNoOtherCalls();
    }

    [Fact]
    public void AllowsModification_returns_false_when_billing_row_missing_fail_closed()
    {
        var dalMock = new Mock<ITrsBillingDal>();
        dalMock.Setup(x => x.GetData(It.Is<ITrsBillingKey>(k => k.TrsBillingId == "BI0000001A")))
            .Returns((TrsBillingDto)null!);

        var sut = new TataRekeningInvoicePermissionAdapter(dalMock.Object);

        sut.AllowsModification("BI0000001A").Should().BeFalse();
    }

    [Fact]
    public void AllowsModification_returns_false_when_rekap_cetak_is_populated()
    {
        var dalMock = new Mock<ITrsBillingDal>();
        dalMock.Setup(x => x.GetData(It.Is<ITrsBillingKey>(k => k.TrsBillingId == "BI0000001A")))
            .Returns(CreateBillingDto("BI0000001A", "RC2026001"));

        var sut = new TataRekeningInvoicePermissionAdapter(dalMock.Object);

        sut.AllowsModification("BI0000001A").Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AllowsModification_returns_true_when_rekap_cetak_is_empty(string rekapCetak)
    {
        var dalMock = new Mock<ITrsBillingDal>();
        dalMock.Setup(x => x.GetData(It.Is<ITrsBillingKey>(k => k.TrsBillingId == "BI0000001A")))
            .Returns(CreateBillingDto("BI0000001A", rekapCetak));

        var sut = new TataRekeningInvoicePermissionAdapter(dalMock.Object);

        sut.AllowsModification("BI0000001A").Should().BeTrue();
    }

    [Fact]
    public void AllowsVoid_respects_void_kwitansi_and_billing_rekap_cetak()
    {
        var dalMock = new Mock<ITrsBillingDal>();
        dalMock.Setup(x => x.GetData(It.Is<ITrsBillingKey>(k => k.TrsBillingId == "BI_OPEN")))
            .Returns(CreateBillingDto("BI_OPEN", ""));
        dalMock.Setup(x => x.GetData(It.Is<ITrsBillingKey>(k => k.TrsBillingId == "BI_CLOSED")))
            .Returns(CreateBillingDto("BI_CLOSED", "RC001"));

        var sut = new TataRekeningInvoicePermissionAdapter(dalMock.Object);

        var item = PenjualanItemModel.Create(1, "DU0000001A001", "BRG1", "Obat", "TAB", "Tablet", 1, 1000m);
        var model = PenjualanModel.CreateDirect("REG1", "Pasien", "DOK1", "APT1", "00000", "3", "USR1", DateTime.Now, new[] { item });

        model.SetChargeId("BI_OPEN");
        sut.AllowsVoid(model).Should().BeTrue();

        model.SetChargeId("BI_CLOSED");
        sut.AllowsVoid(model).Should().BeFalse();
    }
}
