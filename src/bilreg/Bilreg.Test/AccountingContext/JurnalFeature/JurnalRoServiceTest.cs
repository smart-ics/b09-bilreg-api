using Bilreg.Application.AccountingContext.JurnalFeature;
using Bilreg.Domain.AccountingContext.JurnalFeature;
using Bilreg.Domain.AccountingContext.UnitFeature;
using FluentAssertions;
using Moq;

namespace Bilreg.Test.AccountingContext.JurnalFeature;

public class JurnalRoServiceTest
{
    private readonly Mock<IJurnalRoReadDal> _readDal = new();
    private readonly Mock<IPelunasanPiutangRoDal> _pelunasanDal = new();
    private readonly Mock<IBukuPembantuPiutangDal> _bpDal = new();
    private readonly Mock<IJurnalRepo> _jurnalRepo = new();

    private JurnalRoService CreateSut() =>
        new(_readDal.Object, _pelunasanDal.Object, _bpDal.Object, _jurnalRepo.Object);

    private static JurnalRoContext CreateContext(
        IReadOnlyList<JurnalRoAlokasiItem>? listAlokasi = null,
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
            CoaParams: new JurnalRoCoaParams("410.01", "410.02", "410.03", "114.01"),
            BiayaTambahan: new JurnalRoBiayaTambahan(0m, "", 0m, "", 0m, "", 0m, ""),
            ListAlokasi: listAlokasi ?? [],
            BypriNilaiJasa: 0m,
            BypriNilaiObat: 0m,
            NilaiHutangLalu: 0m,
            NilaiPelunasanHutangRegLama: 0m,
            ListPelunasan: listPelunasan ?? []);
    }

    [Fact]
    public void Generate_WithPriorDebtSettlement_ShouldOrchestrateInExactOrder()
    {
        var callOrder = new List<string>();
        var ctx = CreateContext(
            listAlokasi:
            [
                new JurnalRoAlokasiItem("BYKAS", "111.01", 100_000m, 50_000m, "", IsKasBank: false)
            ],
            listPelunasan:
            [
                new JurnalRoPelunasanItem("PT00000011", "RG00009999", "113.99", 50_000m)
            ]);

        _pelunasanDal.Setup(x => x.CancelByRo("RO00012345"))
            .Callback(() => callOrder.Add("Pelunasan.CancelByRo"));
        _readDal.Setup(x => x.LoadContext("RG00012345", "USR01"))
            .Callback(() => callOrder.Add("ReadDal.LoadContext"))
            .Returns(ctx);
        PelunasanPiutangRoRequest? savedPelunasan = null;
        _pelunasanDal.Setup(x => x.SavePelunasan(It.IsAny<PelunasanPiutangRoRequest>()))
            .Callback<PelunasanPiutangRoRequest>(req =>
            {
                savedPelunasan = req;
                callOrder.Add("Pelunasan.SavePelunasan");
            });
        JurnalType? savedJurnal = null;
        _jurnalRepo.Setup(x => x.SaveChanges(It.IsAny<JurnalType>()))
            .Callback<JurnalType>(j =>
            {
                savedJurnal = j;
                callOrder.Add("JurnalRepo.SaveChanges");
            });
        _bpDal.Setup(x => x.VoidByRo("RO00012345"))
            .Callback(() => callOrder.Add("BpDal.VoidByRo"));
        _bpDal.Setup(x => x.GenerateFromRo("RO00012345", "RG00012345"))
            .Callback(() => callOrder.Add("BpDal.GenerateFromRo"));
        _bpDal.Setup(x => x.GeneratePiutangGrupDtl2("RO00012345", "RG00012345"))
            .Callback(() => callOrder.Add("BpDal.GeneratePiutangGrupDtl2"));

        var sut = CreateSut();
        sut.Generate("RG00012345", "USR01");

        callOrder.Should().Equal(
            "Pelunasan.CancelByRo",
            "ReadDal.LoadContext",
            "Pelunasan.SavePelunasan",
            "JurnalRepo.SaveChanges",
            "BpDal.VoidByRo",
            "BpDal.GenerateFromRo",
            "BpDal.GeneratePiutangGrupDtl2");

        savedPelunasan.Should().NotBeNull();
        savedPelunasan!.RoJurnalId.Should().Be("RO00012345");
        savedPelunasan.RegId.Should().Be("RG00012345");
        savedPelunasan.MrId.Should().Be("MR00009876");
        savedPelunasan.PasienName.Should().Be("BUDI SANTOSO");
        savedPelunasan.PetugasId.Should().Be("USR01");
        savedPelunasan.TotalLunas.Should().Be(50_000m);
        savedPelunasan.Items.Should().ContainSingle(i => i.PiutangId == "PT00000011" && i.NilaiLunas == 50_000m);

        savedJurnal.Should().NotBeNull();
        savedJurnal!.JurnalId.Should().Be("RO00012345");
        savedJurnal.ListJurnal2.Should().NotBeEmpty();
    }

    [Fact]
    public void Generate_WithoutPriorDebtSettlement_ShouldSkipSavePelunasanAndRunRemainingStepsInOrder()
    {
        var callOrder = new List<string>();
        var ctx = CreateContext(
            listAlokasi:
            [
                new JurnalRoAlokasiItem("BYKAS", "111.01", 100_000m, 0m, "", IsKasBank: false)
            ]);

        _pelunasanDal.Setup(x => x.CancelByRo("RO00012345"))
            .Callback(() => callOrder.Add("Pelunasan.CancelByRo"));
        _readDal.Setup(x => x.LoadContext("RG00012345", "USR01"))
            .Callback(() => callOrder.Add("ReadDal.LoadContext"))
            .Returns(ctx);
        _jurnalRepo.Setup(x => x.SaveChanges(It.IsAny<JurnalType>()))
            .Callback(() => callOrder.Add("JurnalRepo.SaveChanges"));
        _bpDal.Setup(x => x.VoidByRo("RO00012345"))
            .Callback(() => callOrder.Add("BpDal.VoidByRo"));
        _bpDal.Setup(x => x.GenerateFromRo("RO00012345", "RG00012345"))
            .Callback(() => callOrder.Add("BpDal.GenerateFromRo"));
        _bpDal.Setup(x => x.GeneratePiutangGrupDtl2("RO00012345", "RG00012345"))
            .Callback(() => callOrder.Add("BpDal.GeneratePiutangGrupDtl2"));

        var sut = CreateSut();
        sut.Generate("RG00012345", "USR01");

        callOrder.Should().Equal(
            "Pelunasan.CancelByRo",
            "ReadDal.LoadContext",
            "JurnalRepo.SaveChanges",
            "BpDal.VoidByRo",
            "BpDal.GenerateFromRo",
            "BpDal.GeneratePiutangGrupDtl2");

        _pelunasanDal.Verify(x => x.SavePelunasan(It.IsAny<PelunasanPiutangRoRequest>()), Times.Never);
    }

    [Fact]
    public void Generate_WithEmptyZeroLineJournal_ShouldSaveChangesAndVoidButSkipGenerateFromRoAndDtl2()
    {
        var callOrder = new List<string>();
        var ctx = CreateContext();

        _pelunasanDal.Setup(x => x.CancelByRo("RO00012345"))
            .Callback(() => callOrder.Add("Pelunasan.CancelByRo"));
        _readDal.Setup(x => x.LoadContext("RG00012345", "USR01"))
            .Callback(() => callOrder.Add("ReadDal.LoadContext"))
            .Returns(ctx);
        JurnalType? savedJurnal = null;
        _jurnalRepo.Setup(x => x.SaveChanges(It.IsAny<JurnalType>()))
            .Callback<JurnalType>(j =>
            {
                savedJurnal = j;
                callOrder.Add("JurnalRepo.SaveChanges");
            });
        _bpDal.Setup(x => x.VoidByRo("RO00012345"))
            .Callback(() => callOrder.Add("BpDal.VoidByRo"));

        var sut = CreateSut();
        sut.Generate("RG00012345", "USR01");

        callOrder.Should().Equal(
            "Pelunasan.CancelByRo",
            "ReadDal.LoadContext",
            "JurnalRepo.SaveChanges",
            "BpDal.VoidByRo");

        savedJurnal.Should().NotBeNull();
        savedJurnal!.ListJurnal2.Should().BeEmpty();
        _pelunasanDal.Verify(x => x.SavePelunasan(It.IsAny<PelunasanPiutangRoRequest>()), Times.Never);
        _bpDal.Verify(x => x.GenerateFromRo(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        _bpDal.Verify(x => x.GeneratePiutangGrupDtl2(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void Cancel_ShouldOrchestrateInExactOrder()
    {
        var callOrder = new List<string>();

        _pelunasanDal.Setup(x => x.CancelByRo("RO00012345"))
            .Callback(() => callOrder.Add("Pelunasan.CancelByRo"));
        _bpDal.Setup(x => x.VoidByRo("RO00012345"))
            .Callback(() => callOrder.Add("BpDal.VoidByRo"));
        _jurnalRepo.Setup(x => x.DeleteEntity(It.Is<IJurnalKey>(k => k.JurnalId == "RO00012345")))
            .Callback(() => callOrder.Add("JurnalRepo.DeleteEntity"));

        var sut = CreateSut();
        sut.Cancel("RG00012345");

        callOrder.Should().Equal(
            "Pelunasan.CancelByRo",
            "BpDal.VoidByRo",
            "JurnalRepo.DeleteEntity");
    }
}
