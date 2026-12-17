using Bilreg.Domain.AccountingContext.JurnalFeature;
using Bilreg.Domain.AccountingContext.UnitFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Infrastructure.AccountingContext.JurnalFeature;
using FluentAssertions;
using Moq;

namespace Bilreg.Test.AccountingContext.JurnalFeature;

public class Jurnal2RoAndRepoTest
{
    private static Jurnal2RLType SampleUnitJk =>
        new(new UnitReff("UN01", "Unit 1"), new JkReff("JK1", "JK 1"));

    [Fact]
    public void GivenJurnal2RoType_WhenMappedToDtoAndBack_ThenAllMetadataFieldsArePreserved()
    {
        var model = Jurnal2RoType.Create(
            noUrut: 3,
            nilaiJurnal: new Jurnal2NilaiType("113.01", "Piutang Penjamin", 150000m, 0m),
            unitJk: SampleUnitJk,
            kodePegawaiKasirS00: "PEG01",
            kodeJaminanS03: "JAMINAN001",
            tglJatuhTempoDmyS05: "31-12-2026",
            kodePiutangTipeS06: "PT01",
            refIdS09: "PT00000001",
            ketTambahanS10: "Keterangan Tambahan",
            nilaiJasa: 100000m,
            nilaiObat: 50000m);

        var dto = Jurnal2Dto.FromModel(model, "RO00001234");

        dto.fs_kd_jurnal.Should().Be("RO00001234");
        dto.fn_urut.Should().Be(3);
        dto.fs_kd_rek.Should().Be("113.01");
        dto.fs_uraian.Should().Be("Piutang Penjamin");
        dto.fn_jurnald.Should().Be(150000m);
        dto.fn_jurnalk.Should().Be(0m);
        dto.fs_kd_unit.Should().Be("UN01");
        dto.fs_kd_jk.Should().Be("JK1");
        dto.fs_string00.Should().Be("PEG01");
        dto.fs_string03.Should().Be("JAMINAN001");
        dto.fs_string05.Should().Be("31-12-2026");
        dto.fs_string06.Should().Be("PT01");
        dto.fs_string09.Should().Be("PT00000001");
        dto.fs_string10.Should().Be("Keterangan Tambahan");
        dto.fn_nilai_jasa.Should().Be(100000m);
        dto.fn_nilai_obat.Should().Be(50000m);

        var roundTripped = dto.ToModel().Should().BeOfType<Jurnal2RoType>().Subject;
        roundTripped.NoUrut.Should().Be(3);
        roundTripped.NilaiJurnal.Should().Be(model.NilaiJurnal);
        roundTripped.KodePegawaiKasirS00.Should().Be("PEG01");
        roundTripped.KodeJaminanS03.Should().Be("JAMINAN001");
        roundTripped.TglJatuhTempoDmyS05.Should().Be("31-12-2026");
        roundTripped.KodePiutangTipeS06.Should().Be("PT01");
        roundTripped.RefIdS09.Should().Be("PT00000001");
        roundTripped.KetTambahanS10.Should().Be("Keterangan Tambahan");
        roundTripped.NilaiJasa.Should().Be(100000m);
        roundTripped.NilaiObat.Should().Be(50000m);
    }

    [Theory]
    [InlineData("RO00001234")]
    [InlineData("ro00001234")]
    public void GivenRoDtoWithZeroNilaiJasaAndObat_WhenToModel_ThenRecognizedAsJurnal2RoType(string roId)
    {
        var dto = new Jurnal2Dto(
            fs_kd_jurnal: roId,
            fn_urut: 1,
            fs_kd_rek: "111.01",
            fs_uraian: "Penerimaan Kas",
            fn_jurnald: 50000m,
            fn_jurnalk: 0m,
            fs_kd_unit: "UN01",
            fs_kd_jk: "JK1",
            fs_string00: "KSR01",
            fs_string01: "",
            fs_string02: "",
            fs_string03: "BYKAS",
            fs_string04: "",
            fs_string05: "",
            fs_string06: "",
            fs_string07: "",
            fs_string08: "",
            fs_string09: "RG00001234",
            fs_string10: "Pasien",
            fs_string11: "",
            fn_nilai_jasa: 0m,
            fn_nilai_obat: 0m);

        var model = dto.ToModel().Should().BeOfType<Jurnal2RoType>().Subject;
        model.KodePegawaiKasirS00.Should().Be("KSR01");
        model.KodeJaminanS03.Should().Be("BYKAS");
        model.RefIdS09.Should().Be("RG00001234");
        model.KetTambahanS10.Should().Be("Pasien");
        model.NilaiJasa.Should().Be(0m);
        model.NilaiObat.Should().Be(0m);
    }

    [Fact]
    public void GivenJasaAndObatDtos_WhenToModel_ThenStillMappedToJasaAndObatTypes()
    {
        var jasaModel = new Jurnal2JasaType(
            1, new Jurnal2NilaiType("400", "Jasa", 0m, 10000m), SampleUnitJk,
            "01-01-2026", "RG00000001", "PPA01");
        var obatModel = new Jurnal2ObatType(
            2, new Jurnal2NilaiType("401", "Obat", 0m, 20000m), SampleUnitJk,
            "01-01-2026", "RG00000001", "OBT01");

        var jasaDto = Jurnal2Dto.FromModel(jasaModel, "BL00000001");
        var obatDto = Jurnal2Dto.FromModel(obatModel, "BL00000001");

        jasaDto.ToModel().Should().BeOfType<Jurnal2JasaType>();
        obatDto.ToModel().Should().BeOfType<Jurnal2ObatType>();
    }

    [Fact]
    public void GivenNegativeDebit_WhenCreateOrMapJurnal2RoType_ThenMovedToCreditAsAbsolute()
    {
        var created = Jurnal2RoType.Create(
            1, new Jurnal2NilaiType("410", "Pembulatan", -250m, 0m), SampleUnitJk,
            "", "", "", "", "", "", 0m, 0m);

        created.NilaiJurnal.NilaiD.Should().Be(0m);
        created.NilaiJurnal.NilaiK.Should().Be(250m);

        var rawConstructed = new Jurnal2RoType(
            1, new Jurnal2NilaiType("410", "Pembulatan", -250m, 0m), SampleUnitJk,
            "", "", "", "", "", "", 0m, 0m);
        var dto = Jurnal2Dto.FromModel(rawConstructed, "RO00000001");

        dto.fn_jurnald.Should().Be(0m);
        dto.fn_jurnalk.Should().Be(250m);
    }

    [Fact]
    public void GivenNegativeCredit_WhenCreateOrMapJurnal2RoType_ThenMovedToDebitAsAbsolute()
    {
        var created = Jurnal2RoType.Create(
            1, new Jurnal2NilaiType("111", "Refund Kas", 0m, -75000m), SampleUnitJk,
            "KSR01", "", "", "", "", "", 0m, 0m);

        created.NilaiJurnal.NilaiD.Should().Be(75000m);
        created.NilaiJurnal.NilaiK.Should().Be(0m);

        var rawConstructed = new Jurnal2RoType(
            1, new Jurnal2NilaiType("111", "Refund Kas", 0m, -75000m), SampleUnitJk,
            "KSR01", "", "", "", "", "", 0m, 0m);
        var dto = Jurnal2Dto.FromModel(rawConstructed, "RO00000001");

        dto.fn_jurnald.Should().Be(75000m);
        dto.fn_jurnalk.Should().Be(0m);
    }

    [Fact]
    public void GivenJurnalWithZeroAndNonZeroRows_WhenSaveChanges_ThenZeroRowsAreFilteredOut()
    {
        var jurnalDal = new Mock<IJurnalDal>();
        var jurnal2Dal = new Mock<IJurnal2Dal>();
        jurnalDal.Setup(x => x.GetData(It.IsAny<IJurnalKey>())).Returns((JurnalDto)null!);

        var repo = new JurnalRepo(jurnalDal.Object, jurnal2Dal.Object);

        var zeroRow = Jurnal2RoType.Create(
            1, new Jurnal2NilaiType("410", "Zero Row", 0m, 0m), SampleUnitJk,
            "", "", "", "", "", "", 0m, 0m);
        var debitRow = Jurnal2RoType.Create(
            2, new Jurnal2NilaiType("111", "Kas", 50000m, 0m), SampleUnitJk,
            "KSR01", "", "", "", "", "", 0m, 0m);
        var creditRow = Jurnal2RoType.Create(
            3, new Jurnal2NilaiType("114", "PPDP", 0m, 50000m), SampleUnitJk,
            "", "", "", "", "RG00000001", "", 0m, 0m);

        var jurnal = CreateSampleJurnal("RO00000001", new[] { zeroRow, debitRow, creditRow });

        IEnumerable<Jurnal2Dto>? insertedRows = null;
        jurnal2Dal
            .Setup(x => x.Insert(It.IsAny<IEnumerable<Jurnal2Dto>>()))
            .Callback<IEnumerable<Jurnal2Dto>>(rows => insertedRows = rows.ToList());

        repo.SaveChanges(jurnal);

        jurnalDal.Verify(x => x.Insert(It.IsAny<JurnalDto>()), Times.Once);
        jurnal2Dal.Verify(x => x.Delete(jurnal), Times.Once);
        jurnal2Dal.Verify(x => x.Insert(It.IsAny<IEnumerable<Jurnal2Dto>>()), Times.Once);
        jurnalDal.Verify(x => x.Delete(It.IsAny<IJurnalKey>()), Times.Never);

        insertedRows.Should().NotBeNull();
        insertedRows!.Should().HaveCount(2);
        insertedRows.Should().OnlyContain(r => r.fn_jurnald != 0m || r.fn_jurnalk != 0m);
    }

    [Fact]
    public void GivenJurnalWithOnlyZeroRows_WhenSaveChanges_ThenDeletesDetailsAndHeaderWithoutInserting()
    {
        var jurnalDal = new Mock<IJurnalDal>();
        var jurnal2Dal = new Mock<IJurnal2Dal>();
        var repo = new JurnalRepo(jurnalDal.Object, jurnal2Dal.Object);

        var zeroRow = Jurnal2RoType.Create(
            1, new Jurnal2NilaiType("410", "Zero Row", 0m, 0m), SampleUnitJk,
            "", "", "", "", "", "", 0m, 0m);
        var jurnal = CreateSampleJurnal("RO00000001", new[] { zeroRow });

        repo.SaveChanges(jurnal);

        jurnal2Dal.Verify(x => x.Delete(jurnal), Times.Once);
        jurnalDal.Verify(x => x.Delete(jurnal), Times.Once);
        jurnalDal.Verify(x => x.Insert(It.IsAny<JurnalDto>()), Times.Never);
        jurnalDal.Verify(x => x.Update(It.IsAny<JurnalDto>()), Times.Never);
        jurnal2Dal.Verify(x => x.Insert(It.IsAny<IEnumerable<Jurnal2Dto>>()), Times.Never);
    }

    private static JurnalType CreateSampleJurnal(string jurnalId, IEnumerable<Jurnal2Base> details)
    {
        return new JurnalType(
            jurnalId,
            new DateTime(2026, 12, 16, 10, 0, 0),
            AuditInfoType.Default,
            new JurnalKetType("Ket", "Ref1", "", ""),
            RegModel.Default.ToReff(),
            PasienModel.Default.ToReff(),
            details);
    }
}
