using System.Data.SqlClient;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Infrastructure.AdmisiContext.LayananFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using FluentAssertions;
using Nuna.Lib.TransactionHelper;
using Xunit;

namespace Bilreg.Test.AdmisiContext.LayananFeature;

public class LayananDalTest
{
    private readonly LayananDal _sut = new(ConnStringHelper.GetTestEnv());

    private static LayananDto Faker()
        => new LayananDto("A", "B", true, "C", "D", "E","", "G", "H", "I", "J", "K", "L", "M", "N");

    private static ILayananKey FakerKey()
        => LayananType.Key("A");

    [Fact]
    public void InsertTest()
    {
        using var trans = TransHelper.NewScope();
        _sut.Insert(Faker());
    }

    [Fact]
    public void UpdateTest()
    {
        using var trans = TransHelper.NewScope();
        _sut.Update(Faker());
    }

    [Fact]
    public void DeleteTest()
    {
        using var trans = TransHelper.NewScope();
        _sut.Delete(FakerKey());
    }

    [Fact]
    public void GetDataTest()
    {
        using var trans = TransHelper.NewScope();
        _sut.Insert(Faker());
        var actual = _sut.GetData(FakerKey());
        actual.Should().BeEquivalentTo(Faker(),
            opt => opt.Excluding(x => x.fs_nm_instalasi)
                .Excluding(x => x.fs_kd_instalasi_dk)
                .Excluding(x => x.fs_nm_layanan_dk)
                .Excluding(x => x.fs_nm_layanan_tipe_dk)
                .Excluding(x => x.fs_nm_instalasi_dk)
                .Excluding(x => x.fs_nm_unit)
                .Excluding(x => x.fs_nm_layanan_bpjs)
                .Excluding(x => x.fs_kd_layanan_bpjs));
    }

    [Fact]
    public void ListDataTest()
    {
        using var trans = TransHelper.NewScope();
        InsertInstalasiDk("Z", "TEST INSTALASI DK");
        InsertInstalasi("Z1", "TEST INSTALASI", "Z");
        var layanan = Faker() with { fs_kd_layanan = "ZZZ01", fs_kd_instalasi = "Z1" };
        _sut.Insert(layanan);

        var actual = _sut.ListData().ToList();

        var item = actual.Should().ContainSingle(x => x.fs_kd_layanan.Trim() == "ZZZ01").Subject;
        item.fs_nm_layanan.Trim().Should().Be(layanan.fs_nm_layanan);
        item.fb_aktif.Should().Be(layanan.fb_aktif);
        item.fs_kd_instalasi.Trim().Should().Be("Z1");
        item.fs_kd_instalasi_dk.Trim().Should().Be("Z");
        item.fs_nm_instalasi_dk.Trim().Should().Be("TEST INSTALASI DK");
        item.ToModel().InstalasiDk.Should().Be(new InstalasiDkType("Z", "TEST INSTALASI DK"));
    }

    [Fact]
    public void ListData_ShouldExcludeLayananWithoutValidInstalasi()
    {
        using var trans = TransHelper.NewScope();
        var orphanLayanan = Faker() with { fs_kd_layanan = "ZZZ02", fs_kd_instalasi = "Z9" };
        _sut.Insert(orphanLayanan);

        var actual = _sut.ListData();

        actual.Should().NotContain(x => x.fs_kd_layanan.Trim() == "ZZZ02");
    }

    [Fact]
    public void ListData_ShouldExcludeLayananWithEmptyInstalasiDk()
    {
        using var trans = TransHelper.NewScope();
        InsertInstalasi("Z3", "INSTALASI TANPA DK", "");
        var layanan = Faker() with { fs_kd_layanan = "ZZZ03", fs_kd_instalasi = "Z3" };
        _sut.Insert(layanan);

        var actual = _sut.ListData();

        actual.Should().NotContain(x => x.fs_kd_layanan.Trim() == "ZZZ03");
    }

    [Fact]
    public void ListData_ShouldExcludeLayananWithBlankInstalasiDkName()
    {
        using var trans = TransHelper.NewScope();
        InsertInstalasiDk("Y", "   ");
        InsertInstalasi("Z4", "INSTALASI DK KOSONG", "Y");
        var layanan = Faker() with { fs_kd_layanan = "ZZZ04", fs_kd_instalasi = "Z4" };
        _sut.Insert(layanan);

        var actual = _sut.ListData();

        actual.Should().NotContain(x => x.fs_kd_layanan.Trim() == "ZZZ04");
    }

    private static void InsertInstalasiDk(string kdInstalasiDk, string nmInstalasiDk)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(ConnStringHelper.GetTestEnv().Value));
        conn.Execute("""
            DELETE FROM ta_instalasi_dk WHERE fs_kd_instalasi_dk = @kd;
            INSERT INTO ta_instalasi_dk (fs_kd_instalasi_dk, fs_nm_instalasi_dk)
            VALUES (@kd, @nm);
            """, new { kd = kdInstalasiDk, nm = nmInstalasiDk });
    }

    private static void InsertInstalasi(string kdInstalasi, string nmInstalasi, string kdInstalasiDk)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(ConnStringHelper.GetTestEnv().Value));
        conn.Execute("""
            DELETE FROM ta_instalasi WHERE fs_kd_instalasi = @kd;
            INSERT INTO ta_instalasi (fs_kd_instalasi, fs_nm_instalasi, fs_kd_instalasi_dk)
            VALUES (@kd, @nm, @dk);
            """, new { kd = kdInstalasi, nm = nmInstalasi, dk = kdInstalasiDk });
    }

    [Fact]
    public void ListData_ByInstalasiDk_ShouldReturnFilteredData()
    {
        using var trans = TransHelper.NewScope();

        // arrange
        var layanan = Faker() with { fs_kd_instalasi_dk = "H" };
        _sut.Insert(layanan);
        var filter = InstalasiDkType.Key("H");

        // act
        var actual = _sut.ListData(filter);

        // assert
        actual.Should().ContainEquivalentOf(layanan,
            opt => opt
                .Excluding(x => x.fs_nm_instalasi)
                .Excluding(x => x.fs_kd_instalasi_dk)
                .Excluding(x => x.fs_nm_layanan_dk)
                .Excluding(x => x.fs_nm_layanan_tipe_dk)
                .Excluding(x => x.fs_nm_instalasi_dk)
                .Excluding(x => x.fs_nm_unit)
                .Excluding(x => x.fs_nm_layanan_bpjs)
                .Excluding(x => x.fs_kd_layanan_bpjs));
    }

}