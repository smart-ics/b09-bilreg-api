using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.ApotekContext.PenjualanFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Infrastructure.ApotekContext.PenjualanFeature;
using FluentAssertions;
using Moq;

namespace Bilreg.Test.ApotekContext.PenjualanFeature;

public class RegistrasiStatusAdapterTest
{
    private static RegDto CreateRegDto(
        string regId = "RG0000001A",
        string tglKeluar = "3000-01-01",
        string petugasKeluar = "",
        string tglVoid = "3000-01-01",
        string petugasVoid = "") => new(
        fs_kd_reg: regId,
        fd_tgl_masuk: "2026-12-01",
        fs_jam_masuk: "08:00:00",
        fs_kd_petugas: "USR1",
        fd_tgl_keluar: tglKeluar,
        fs_jam_keluar: "00:00:00",
        fs_kd_petugas_keluar: petugasKeluar,
        fd_tgl_cancel_out: "3000-01-01",
        fs_jam_cancel_out: "00:00:00",
        fs_kd_petugas_cancel_out: "",
        fd_tgl_void: tglVoid,
        fs_jam_void: "00:00:00",
        fs_kd_petugas_void: petugasVoid,
        fs_kd_jenis_reg: "1",
        fs_mr: "MR001",
        fs_kd_tipe_jaminan: "JKN00",
        fs_kd_kelas: "3",
        fs_kd_cara_masuk_dk: "1",
        fs_kd_rujukan: "",
        fs_kd_medis: "DOK1",
        fs_kd_layanan: "POLI1",
        fs_kd_karcis: "",
        fs_no_sjp: "",
        fs_no_peserta: "",
        fs_kd_trs_sjp: "",
        fd_tgl_jam_masuk: "2026-12-01 08:00:00",
        fd_tgl_jam_keluar: "3000-01-01 00:00:00",
        fn_karcis: 0m,
        fs_kd_jenis_inap: "",
        fs_reg_ibu: "",
        fs_nm_pasien: "Pasien Test",
        fd_tgl_lahir: "1990-01-01",
        fs_jns_kelamin: "L",
        fs_nm_tipe_jaminan: "BPJS",
        fs_nm_kelas: "Kelas 3",
        fs_nm_cara_masuk_dk: "Datang Sendiri",
        fs_nm_rujukan: "",
        fs_nm_medis: "Dr. Test",
        fs_nm_layanan: "Poli Umum",
        fs_nm_karcis: "");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void IsRegKeluar_returns_false_when_regId_is_null_or_whitespace(string? regId)
    {
        var dalMock = new Mock<IRegDal>(MockBehavior.Strict);
        var sut = new RegistrasiStatusAdapter(dalMock.Object);

        sut.IsRegKeluar(regId).Should().BeFalse();
        dalMock.VerifyNoOtherCalls();
    }

    [Fact]
    public void IsRegKeluar_returns_true_when_registration_missing_fail_closed()
    {
        var dalMock = new Mock<IRegDal>();
        dalMock.Setup(x => x.GetData(It.Is<IRegKey>(k => k.RegId == "RG_MISSING")))
            .Returns((RegDto)null!);

        var sut = new RegistrasiStatusAdapter(dalMock.Object);

        sut.IsRegKeluar("RG_MISSING").Should().BeTrue();
    }

    [Theory]
    [InlineData("3000-01-01", "3000-01-01")]
    [InlineData("", "")]
    [InlineData(" 3000-01-01 ", " 3000-01-01 ")]
    public void IsRegKeluar_returns_false_when_registration_is_active(string tglKeluar, string tglVoid)
    {
        var dalMock = new Mock<IRegDal>();
        dalMock.Setup(x => x.GetData(It.Is<IRegKey>(k => k.RegId == "RG_ACTIVE")))
            .Returns(CreateRegDto("RG_ACTIVE", tglKeluar: tglKeluar, tglVoid: tglVoid));

        var sut = new RegistrasiStatusAdapter(dalMock.Object);

        sut.IsRegKeluar("RG_ACTIVE").Should().BeFalse();
    }

    [Fact]
    public void IsRegKeluar_returns_true_when_discharged_even_with_empty_petugas_keluar()
    {
        var dalMock = new Mock<IRegDal>();
        dalMock.Setup(x => x.GetData(It.Is<IRegKey>(k => k.RegId == "RG_OUT")))
            .Returns(CreateRegDto("RG_OUT", tglKeluar: "2026-12-10", petugasKeluar: "", tglVoid: "3000-01-01"));

        var sut = new RegistrasiStatusAdapter(dalMock.Object);

        sut.IsRegKeluar("RG_OUT").Should().BeTrue();
    }

    [Fact]
    public void IsRegKeluar_returns_true_when_voided()
    {
        var dalMock = new Mock<IRegDal>();
        dalMock.Setup(x => x.GetData(It.Is<IRegKey>(k => k.RegId == "RG_VOID")))
            .Returns(CreateRegDto("RG_VOID", tglKeluar: "3000-01-01", tglVoid: "2026-12-10", petugasVoid: "ADMIN"));

        var sut = new RegistrasiStatusAdapter(dalMock.Object);

        sut.IsRegKeluar("RG_VOID").Should().BeTrue();
    }

    [Fact]
    public void Test_doubles_return_expected_defaults()
    {
        new AllowRegistrasiStatusPort().IsRegKeluar("RG001").Should().BeFalse();
        new DenyRegistrasiStatusPort().IsRegKeluar("RG001").Should().BeTrue();
    }
}
