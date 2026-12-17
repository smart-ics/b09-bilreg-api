namespace Bilreg.Application.AccountingContext.JurnalFeature;

public record PelunasanPiutangRoItem(
    string PiutangId,
    decimal NilaiLunas);

public record PelunasanPiutangRoRequest(
    string RoJurnalId,
    DateTime TglJamKeluar,
    string RegId,
    string MrId,
    string PasienName,
    string PetugasId,
    decimal TotalLunas,
    IReadOnlyList<PelunasanPiutangRoItem> Items);

public interface IPelunasanPiutangRoDal
{
    void CancelByRo(string roJurnalId);
    void SavePelunasan(PelunasanPiutangRoRequest request);
}
