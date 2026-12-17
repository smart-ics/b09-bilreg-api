using Bilreg.Domain.AccountingContext.JurnalFeature;

namespace Bilreg.Application.AccountingContext.JurnalFeature;

/// <summary>
/// Orkestrator pembentukan dan pembalikan Jurnal Registrasi Keluar (RO########),
/// Pelunasan Piutang Kunjungan Lalu, dan Buku Pembantu Piutang.
/// Tidak membuka TransactionScope sendiri agar berpartisipasi dalam IUnitOfWork caller.
/// </summary>
public class JurnalRoService : IJurnalRoService
{
    private readonly IJurnalRoReadDal _jurnalRoReadDal;
    private readonly IPelunasanPiutangRoDal _pelunasanPiutangRoDal;
    private readonly IBukuPembantuPiutangDal _bukuPembantuPiutangDal;
    private readonly IJurnalRepo _jurnalRepo;

    public JurnalRoService(
        IJurnalRoReadDal jurnalRoReadDal,
        IPelunasanPiutangRoDal pelunasanPiutangRoDal,
        IBukuPembantuPiutangDal bukuPembantuPiutangDal,
        IJurnalRepo jurnalRepo)
    {
        _jurnalRoReadDal = jurnalRoReadDal;
        _pelunasanPiutangRoDal = pelunasanPiutangRoDal;
        _bukuPembantuPiutangDal = bukuPembantuPiutangDal;
        _jurnalRepo = jurnalRepo;
    }

    public void Generate(string regId, string userId)
    {
        var roJurnalId = BuildRoJurnalId(regId);

        _pelunasanPiutangRoDal.CancelByRo(roJurnalId);

        var ctx = _jurnalRoReadDal.LoadContext(regId, userId);

        var totalLunas = ctx.ListPelunasan.Sum(x => x.NilaiLunas);
        if (totalLunas != 0m)
        {
            var items = ctx.ListPelunasan
                .Select(x => new PelunasanPiutangRoItem(x.KodePiutang, x.NilaiLunas))
                .ToList();
            _pelunasanPiutangRoDal.SavePelunasan(new PelunasanPiutangRoRequest(
                RoJurnalId: roJurnalId,
                TglJamKeluar: ctx.TglJamKeluar,
                RegId: ctx.RegId,
                MrId: ctx.PasienId,
                PasienName: ctx.NamaPasien,
                PetugasId: ctx.PetugasId,
                TotalLunas: totalLunas,
                Items: items));
        }

        var jurnal = JurnalRoBuilder.Build(ctx);
        _jurnalRepo.SaveChanges(jurnal);

        _bukuPembantuPiutangDal.VoidByRo(roJurnalId);

        if (jurnal.ListJurnal2.Any(x => x.NilaiJurnal.NilaiD != 0m || x.NilaiJurnal.NilaiK != 0m))
        {
            _bukuPembantuPiutangDal.GenerateFromRo(roJurnalId, regId);
            _bukuPembantuPiutangDal.GeneratePiutangGrupDtl2(roJurnalId, regId);
        }
    }

    public void Cancel(string regId)
    {
        var roJurnalId = BuildRoJurnalId(regId);

        _pelunasanPiutangRoDal.CancelByRo(roJurnalId);
        _bukuPembantuPiutangDal.VoidByRo(roJurnalId);
        _jurnalRepo.DeleteEntity(JurnalType.Key(roJurnalId));
    }

    private static string BuildRoJurnalId(string regId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(regId);
        var reg8 = regId.Length >= 8 ? regId[^8..] : regId.PadLeft(8, '0');
        return $"RO{reg8}";
    }
}
