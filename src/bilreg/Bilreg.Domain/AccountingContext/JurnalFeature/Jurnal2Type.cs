using Bilreg.Domain.AccountingContext.UnitFeature;

namespace Bilreg.Domain.AccountingContext.JurnalFeature;

public record Jurnal2Base(
    int NoUrut, Jurnal2NilaiType NilaiJurnal, Jurnal2RLType UnitJk);

public record Jurnal2NilaiType(
    string RekId, string Uraian, decimal NilaiD, decimal NilaiK);

public record Jurnal2RLType(
    UnitReff Unit, JkReff Jk);

public record Jurnal2JasaType(
    int NoUrut, Jurnal2NilaiType NilaiJurnal, Jurnal2RLType UnitJk,
    string TglDmyS03, string RegIdS09, string PpaIdS10)
    : Jurnal2Base(NoUrut, NilaiJurnal, UnitJk);

public record Jurnal2ObatType(
    int NoUrut, Jurnal2NilaiType NilaiJurnal, Jurnal2RLType UnitJk,
    string TglDmyS03, string RegIdS09, string ObatIdS11)
    : Jurnal2Base(NoUrut, NilaiJurnal, UnitJk);

public record Jurnal2RoType(
    int NoUrut, Jurnal2NilaiType NilaiJurnal, Jurnal2RLType UnitJk,
    string KodePegawaiKasirS00, string KodeJaminanS03, string TglJatuhTempoDmyS05,
    string KodePiutangTipeS06, string RefIdS09, string KetTambahanS10,
    decimal NilaiJasa, decimal NilaiObat)
    : Jurnal2Base(NoUrut, NilaiJurnal, UnitJk)
{
    public static Jurnal2RoType Create(
        int noUrut, Jurnal2NilaiType nilaiJurnal, Jurnal2RLType unitJk,
        string kodePegawaiKasirS00, string kodeJaminanS03, string tglJatuhTempoDmyS05,
        string kodePiutangTipeS06, string refIdS09, string ketTambahanS10,
        decimal nilaiJasa, decimal nilaiObat)
        => new(
            noUrut, NormalizeNilai(nilaiJurnal), unitJk,
            kodePegawaiKasirS00, kodeJaminanS03, tglJatuhTempoDmyS05,
            kodePiutangTipeS06, refIdS09, ketTambahanS10,
            nilaiJasa, nilaiObat);

    public static Jurnal2NilaiType NormalizeNilai(Jurnal2NilaiType nilai)
    {
        if (nilai.NilaiD < 0 && nilai.NilaiK < 0)
            return nilai with { NilaiD = Math.Abs(nilai.NilaiK), NilaiK = Math.Abs(nilai.NilaiD) };
        if (nilai.NilaiD < 0)
            return nilai with { NilaiD = 0m, NilaiK = nilai.NilaiK + Math.Abs(nilai.NilaiD) };
        if (nilai.NilaiK < 0)
            return nilai with { NilaiD = nilai.NilaiD + Math.Abs(nilai.NilaiK), NilaiK = 0m };
        return nilai;
    }
}

