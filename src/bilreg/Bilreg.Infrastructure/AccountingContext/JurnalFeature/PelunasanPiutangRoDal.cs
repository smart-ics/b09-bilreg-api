using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.AccountingContext.JurnalFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Infrastructure.AccountingContext.JurnalFeature;

public class PelunasanPiutangRoDal : IPelunasanPiutangRoDal
{
    private readonly DatabaseOptions _opt;

    public PelunasanPiutangRoDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void CancelByRo(string roJurnalId)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Open();

        const string sqlVoidPtl = """
            UPDATE t_ptl_hdr
            SET fd_tgl_void = fd_tgl_ptl
            WHERE fs_no_bukti1 = @RoId
            """;
        var dpRo = new DynamicParameters();
        dpRo.AddParam("@RoId", roJurnalId, SqlDbType.VarChar);
        conn.Execute(sqlVoidPtl, dpRo);

        const string sqlGetAffected = """
            SELECT DISTINCT fs_kd_piutang
            FROM t_bp_piutang_dtl
            WHERE fs_kd_jurnal_lunas = @RoId
            """;
        var affectedPiutangIds = conn.Query<string>(sqlGetAffected, dpRo).ToList();

        if (affectedPiutangIds.Count == 0)
            return;

        const string sqlDeleteDtl = """
            DELETE FROM t_bp_piutang_dtl
            WHERE fs_kd_jurnal_lunas = @RoId
            """;
        conn.Execute(sqlDeleteDtl, dpRo);

        foreach (var piutangId in affectedPiutangIds)
            RecalculateSisa(conn, piutangId);
    }

    public void SavePelunasan(PelunasanPiutangRoRequest request)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Open();

        const string sqlDeleteOldDtl = """
            DELETE FROM t_ptl_dtl
            WHERE fs_kd_ptl = @RoId
            """;
        const string sqlDeleteOldHdr = """
            DELETE FROM t_ptl_hdr
            WHERE fs_kd_ptl = @RoId
            """;
        var dpRo = new DynamicParameters();
        dpRo.AddParam("@RoId", request.RoJurnalId, SqlDbType.VarChar);
        conn.Execute(sqlDeleteOldDtl, dpRo);
        conn.Execute(sqlDeleteOldHdr, dpRo);

        var activeItems = request.Items.Where(x => x.NilaiLunas != 0m).ToList();
        if (activeItems.Count == 0 || request.TotalLunas == 0m)
            return;

        var tglYmd = request.TglJamKeluar.ToString(DateFormatEnum.YMD);
        var jamHms = request.TglJamKeluar.ToString(DateFormatEnum.HMS);
        var mr8 = request.MrId.Length >= 8 ? request.MrId[^8..] : request.MrId;
        var keterangan = $"{request.RegId} - {mr8}\r\n{request.PasienName}";

        const string sqlInsertHdr = """
            INSERT INTO t_ptl_hdr (
                fs_kd_ptl, fd_tgl_ptl, fs_jam_ptl, fs_keterangan,
                fs_no_bukti1, fs_no_bukti2, fn_total_lunas,
                fs_kd_rek_lunas, fd_ftr_tgl_lunas, fs_ftr_kd_iii, fs_ftr_text,
                fs_kd_bart, fs_uraian, fs_kd_unit, fs_kd_wo,
                fs_string00, fs_string01, fs_string02, fs_string03, fs_string04, fs_string05,
                fs_kd_petugas)
            VALUES (
                @fs_kd_ptl, @fd_tgl_ptl, @fs_jam_ptl, @fs_keterangan,
                @fs_no_bukti1, @fs_no_bukti2, @fn_total_lunas,
                '', '', '', '',
                '', '', '', '',
                '', '', '', '', '', '',
                @fs_kd_petugas)
            """;
        var dpHdr = new DynamicParameters();
        dpHdr.AddParam("@fs_kd_ptl", request.RoJurnalId, SqlDbType.VarChar);
        dpHdr.AddParam("@fd_tgl_ptl", tglYmd, SqlDbType.VarChar);
        dpHdr.AddParam("@fs_jam_ptl", jamHms, SqlDbType.VarChar);
        dpHdr.AddParam("@fs_keterangan", keterangan, SqlDbType.VarChar);
        dpHdr.AddParam("@fs_no_bukti1", request.RoJurnalId, SqlDbType.VarChar);
        dpHdr.AddParam("@fs_no_bukti2", mr8, SqlDbType.VarChar);
        dpHdr.AddParam("@fn_total_lunas", request.TotalLunas, SqlDbType.Decimal);
        dpHdr.AddParam("@fs_kd_petugas", request.PetugasId, SqlDbType.VarChar);
        conn.Execute(sqlInsertHdr, dpHdr);

        const string sqlInsertPtlDtl = """
            INSERT INTO t_ptl_dtl (
                fs_kd_ptl, fn_urut, fs_kd_piutang, fn_lunas)
            VALUES (
                @fs_kd_ptl, @fn_urut, @fs_kd_piutang, @fn_lunas)
            """;
        const string sqlInsertBpDtl = """
            INSERT INTO t_bp_piutang_dtl (
                fs_kd_piutang, fs_kd_jurnal_buat, fs_kd_jurnal_lunas,
                fn_transaksi, fd_tgl_transaksi)
            VALUES (
                @fs_kd_piutang, '', @fs_kd_jurnal_lunas,
                @fn_transaksi, @fd_tgl_transaksi)
            """;

        var urut = 1;
        foreach (var item in activeItems)
        {
            var dpPtlDtl = new DynamicParameters();
            dpPtlDtl.AddParam("@fs_kd_ptl", request.RoJurnalId, SqlDbType.VarChar);
            dpPtlDtl.AddParam("@fn_urut", urut, SqlDbType.Int);
            dpPtlDtl.AddParam("@fs_kd_piutang", item.PiutangId, SqlDbType.VarChar);
            dpPtlDtl.AddParam("@fn_lunas", item.NilaiLunas, SqlDbType.Decimal);
            conn.Execute(sqlInsertPtlDtl, dpPtlDtl);

            var dpBpDtl = new DynamicParameters();
            dpBpDtl.AddParam("@fs_kd_piutang", item.PiutangId, SqlDbType.VarChar);
            dpBpDtl.AddParam("@fs_kd_jurnal_lunas", request.RoJurnalId, SqlDbType.VarChar);
            dpBpDtl.AddParam("@fn_transaksi", item.NilaiLunas, SqlDbType.Decimal);
            dpBpDtl.AddParam("@fd_tgl_transaksi", tglYmd, SqlDbType.VarChar);
            conn.Execute(sqlInsertBpDtl, dpBpDtl);

            RecalculateSisa(conn, item.PiutangId);
            urut++;
        }
    }

    private static void RecalculateSisa(SqlConnection conn, string piutangId)
    {
        const string sql = """
            UPDATE t_bp_piutang_hdr
            SET fn_sisa = fn_piutang - ISNULL((
                SELECT SUM(fn_transaksi)
                FROM t_bp_piutang_dtl
                WHERE fs_kd_piutang = @PiutangId
                  AND fs_kd_jurnal_buat = ''
                  AND fs_kd_jurnal_lunas <> ''
            ), 0)
            WHERE fs_kd_piutang = @PiutangId
            """;
        var dp = new DynamicParameters();
        dp.AddParam("@PiutangId", piutangId, SqlDbType.VarChar);
        conn.Execute(sql, dp);
    }
}
