namespace Bilreg.Application.AccountingContext.JurnalFeature;

public interface IBukuPembantuPiutangDal
{
    void VoidByRo(string roJurnalId);
    void GenerateFromRo(string roJurnalId, string regId);
    void GeneratePiutangGrupDtl2(string roJurnalId, string regId);
}
