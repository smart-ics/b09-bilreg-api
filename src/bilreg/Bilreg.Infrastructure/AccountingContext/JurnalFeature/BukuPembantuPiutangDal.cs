using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using Bilreg.Application.AccountingContext.JurnalFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.AccountingContext.JurnalFeature;

public class BukuPembantuPiutangDal : IBukuPembantuPiutangDal
{
    private readonly DatabaseOptions _opt;

    public BukuPembantuPiutangDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void VoidByRo(string roJurnalId)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Open();

        var dp = new DynamicParameters();
        dp.AddParam("@RoId", roJurnalId, SqlDbType.VarChar);

        const string sqlDeleteDtl2 = """
            DELETE FROM t_bp_piutang_dtl2
            WHERE fs_kd_piutang IN (
                SELECT fs_kd_piutang
                FROM t_bp_piutang_hdr
                WHERE fs_kd_jurnal_buat = @RoId
            )
            """;
        conn.Execute(sqlDeleteDtl2, dp);

        const string sqlDeleteDtl = """
            DELETE FROM t_bp_piutang_dtl
            WHERE fs_kd_piutang IN (
                SELECT fs_kd_piutang
                FROM t_bp_piutang_hdr
                WHERE fs_kd_jurnal_buat = @RoId
            )
            """;
        conn.Execute(sqlDeleteDtl, dp);

        const string sqlDeleteHdr = """
            DELETE FROM t_bp_piutang_hdr
            WHERE fs_kd_jurnal_buat = @RoId
            """;
        conn.Execute(sqlDeleteHdr, dp);
    }

    public void GenerateFromRo(string roJurnalId, string regId)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Open();

        const string sqlSourceLines = """
            SELECT
                aa.fs_kd_jurnal,
                aa.fn_urut,
                aa.fs_kd_rek,
                aa.fs_uraian,
                aa.fn_jurnald,
                aa.fs_string03,
                aa.fs_string05,
                aa.fs_string06,
                aa.fs_string07,
                ISNULL(aa.fn_nilai_jasa, 0) AS fn_nilai_jasa,
                ISNULL(aa.fn_nilai_obat, 0) AS fn_nilai_obat,
                cc.fd_tgl_jurnal,
                cc.fs_keterangan,
                cc.fs_kd_mr
            FROM t_jurnal_dtl aa
            INNER JOIN t_rek bb ON aa.fs_kd_rek = bb.fs_kd_rek
            INNER JOIN t_jurnal_hdr cc ON aa.fs_kd_jurnal = cc.fs_kd_jurnal
            WHERE aa.fs_kd_jurnal = @RoId
              AND bb.fb_buku_pembantu = 1
              AND bb.fs_kd_rek_tipe IN ('PT USAHA L', 'PT LAIN L', 'PT USAHA P', 'PT LAIN P')
              AND aa.fn_jurnald <> 0
              AND aa.fs_string03 <> ''
            ORDER BY aa.fn_urut
            """;
        var dpRo = new DynamicParameters();
        dpRo.AddParam("@RoId", roJurnalId, SqlDbType.VarChar);
        var lines = conn.Query<JurnalPiutangRow>(sqlSourceLines, dpRo).ToList();

        foreach (var line in lines)
        {
            var kdIii = (line.fs_string03 ?? string.Empty).Trim();
            var (kdPiutang, kdBartAktif, orderPelunasan) = ResolveOrCreatePiutangId(conn, roJurnalId, kdIii);

            var tglJatuhTempo = ParseDmyToYmd(line.fs_string05, line.fd_tgl_jurnal);
            var peserta = kdIii != "JAMINAN000"
                ? LoadPesertaInfo(conn, regId, kdIii)
                : new PesertaInfo(string.Empty, string.Empty, string.Empty, string.Empty);

            InsertPiutangHdr(conn, line, kdPiutang, tglJatuhTempo, kdBartAktif, orderPelunasan, peserta);
            InsertInitialPiutangDtl(conn, line, kdPiutang);
            UpdateJurnalDtlRef(conn, roJurnalId, (int)line.fn_urut, kdPiutang);
            RecalculateSisa(conn, kdPiutang);
        }
    }

    public void GeneratePiutangGrupDtl2(string roJurnalId, string regId)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Open();

        var grupCount = conn.ExecuteScalar<int>("SELECT COUNT(1) FROM t_bp_piutang_grup");
        if (grupCount <= 0)
            return;

        var dpRo = new DynamicParameters();
        dpRo.AddParam("@RoId", roJurnalId, SqlDbType.VarChar);

        const string sqlDeleteOldDtl2 = """
            DELETE FROM t_bp_piutang_dtl2
            WHERE fs_kd_piutang IN (
                SELECT fs_kd_piutang
                FROM t_bp_piutang_hdr
                WHERE fs_kd_jurnal_buat = @RoId
            )
            """;
        conn.Execute(sqlDeleteOldDtl2, dpRo);

        var regHutang = LoadKodeRegHutang(conn, regId);
        var grupTotals = LoadBillingGrupTotals(conn, regId, regHutang);
        if (grupTotals.Count == 0)
            return;

        const string sqlActivePiutang = """
            SELECT fs_kd_piutang, fs_kd_iii
            FROM t_bp_piutang_hdr
            WHERE fs_kd_jurnal_buat = @RoId
              AND fd_tgl_void = '3000-01-01'
            """;
        var activePiutangs = conn.Query<ActivePiutangRow>(sqlActivePiutang, dpRo).ToList();

        const string sqlLunasGrup = """
            SELECT ISNULL(SUM(aa.fn_trs_n), 0)
            FROM ta_trs_billing2 aa
            INNER JOIN ta_trs_billing bb ON aa.fs_kd_trs = bb.fs_kd_trs
            INNER JOIN ta_rekap_cetak_tarif cc ON bb.fs_kd_rekap_cetak = cc.fs_kd_rekap_cetak_tarif
            INNER JOIN t_bp_piutang_grup dd ON cc.fs_kd_bp_piutang_grup = dd.fs_kd_bp_piutang_grup
            WHERE aa.fs_kd_trs_bayar = @RoId
              AND cc.fs_kd_bp_piutang_grup = @KdGrup
              AND aa.fs_kd_jenis_bayar NOT LIKE @KdJaminanPrefix
            """;
        const string sqlInsertDtl2 = """
            INSERT INTO t_bp_piutang_dtl2 (
                fs_kd_piutang, fs_kd_bp_piutang_grup, fn_billing_dtl, fn_lunas_dtl)
            VALUES (
                @fs_kd_piutang, @fs_kd_bp_piutang_grup, @fn_billing_dtl, @fn_lunas_dtl)
            """;

        foreach (var piutang in activePiutangs)
        {
            var kdJaminan = ExtractKodeJaminan(piutang.fs_kd_iii);
            var jaminanPrefix = kdJaminan + "%";

            foreach (var grup in grupTotals)
            {
                var dpLunas = new DynamicParameters();
                dpLunas.AddParam("@RoId", roJurnalId, SqlDbType.VarChar);
                dpLunas.AddParam("@KdGrup", grup.Key, SqlDbType.VarChar);
                dpLunas.AddParam("@KdJaminanPrefix", jaminanPrefix, SqlDbType.VarChar);
                var nilaiLunas = conn.ExecuteScalar<decimal>(sqlLunasGrup, dpLunas);

                var dpIns = new DynamicParameters();
                dpIns.AddParam("@fs_kd_piutang", piutang.fs_kd_piutang, SqlDbType.VarChar);
                dpIns.AddParam("@fs_kd_bp_piutang_grup", grup.Key, SqlDbType.VarChar);
                dpIns.AddParam("@fn_billing_dtl", grup.Value, SqlDbType.Decimal);
                dpIns.AddParam("@fn_lunas_dtl", nilaiLunas, SqlDbType.Decimal);
                conn.Execute(sqlInsertDtl2, dpIns);
            }
        }
    }

    private static (string KdPiutang, string KdBartAktif, decimal OrderPelunasan) ResolveOrCreatePiutangId(
        SqlConnection conn, string roJurnalId, string kdIii)
    {
        const string sqlFindVoided = """
            SELECT TOP 1 fs_kd_piutang, fs_kd_bart_aktif, fn_order_pelunasan
            FROM t_bp_piutang_hdr
            WHERE fs_kd_jurnal_buat = @RoId
              AND fd_tgl_void <> '3000-01-01'
              AND fs_kd_iii = @KdIii
            """;
        var dpFind = new DynamicParameters();
        dpFind.AddParam("@RoId", roJurnalId, SqlDbType.VarChar);
        dpFind.AddParam("@KdIii", kdIii, SqlDbType.VarChar);

        var existing = conn.QueryFirstOrDefault<VoidedPiutangRow>(sqlFindVoided, dpFind);
        if (existing is not null && !string.IsNullOrWhiteSpace(existing.fs_kd_piutang))
        {
            var dpReuse = new DynamicParameters();
            dpReuse.AddParam("@KdPiutang", existing.fs_kd_piutang, SqlDbType.VarChar);

            conn.Execute(
                "DELETE FROM t_bp_piutang_dtl WHERE fs_kd_piutang = @KdPiutang AND fs_kd_jurnal_buat <> ''",
                dpReuse);
            conn.Execute(
                "DELETE FROM t_bp_piutang_hdr WHERE fs_kd_piutang = @KdPiutang",
                dpReuse);

            return (existing.fs_kd_piutang, existing.fs_kd_bart_aktif ?? string.Empty, existing.fn_order_pelunasan);
        }

        const string sqlNextNo = "EXEC sp_tz_parameter_no_getnextvalue @fs_kd_parameter, @fs_nm_parameter";
        var dpSeq = new DynamicParameters();
        dpSeq.AddParam("@fs_kd_parameter", "NOPIUTANG", SqlDbType.VarChar);
        dpSeq.AddParam("@fs_nm_parameter", "No urut Piutang", SqlDbType.VarChar);
        var nextVal = Convert.ToInt64(conn.ExecuteScalar<decimal>(sqlNextNo, dpSeq));

        return ($"PT{nextVal:D8}", string.Empty, 0m);
    }

    private static PesertaInfo LoadPesertaInfo(SqlConnection conn, string regId, string kdIii)
    {
        var kdJaminan = ExtractKodeJaminan(kdIii);
        if (string.IsNullOrEmpty(kdJaminan))
            return new PesertaInfo(string.Empty, string.Empty, string.Empty, string.Empty);

        const string sql = """
            SELECT TOP 1
                aa.fs_no_polis AS NoPeserta,
                aa.fs_atas_nama AS NmPeserta,
                aa.fs_kd_bu AS KdBu,
                aa.fs_departemen AS Departemen
            FROM ta_polis aa
            INNER JOIN ta_polis_cover bb ON aa.fs_kd_polis = bb.fs_kd_polis
            INNER JOIN ta_registrasi3 cc ON aa.fs_kd_tipe_jaminan = cc.fs_kd_bayar
            INNER JOIN ta_registrasi dd ON cc.fs_kd_reg = dd.fs_kd_reg
                                       AND bb.fs_mr = dd.fs_mr
            WHERE dd.fs_kd_reg = @RegId
              AND cc.fs_kd_bayar LIKE @KdJaminanPrefix
            """;
        var dp = new DynamicParameters();
        dp.AddParam("@RegId", regId, SqlDbType.VarChar);
        dp.AddParam("@KdJaminanPrefix", kdJaminan + "%", SqlDbType.VarChar);

        var row = conn.QueryFirstOrDefault<PesertaInfo>(sql, dp);
        return row is null
            ? new PesertaInfo(string.Empty, string.Empty, string.Empty, string.Empty)
            : new PesertaInfo(
                row.NoPeserta ?? string.Empty,
                row.NmPeserta ?? string.Empty,
                row.KdBu ?? string.Empty,
                row.Departemen ?? string.Empty);
    }

    private static void InsertPiutangHdr(
        SqlConnection conn,
        JurnalPiutangRow line,
        string kdPiutang,
        string tglJatuhTempo,
        string kdBartAktif,
        decimal orderPelunasan,
        PesertaInfo peserta)
    {
        const string sql = """
            INSERT INTO t_bp_piutang_hdr (
                fs_kd_piutang, fs_kd_jurnal_buat, fs_kd_rek,
                fn_piutang, fn_sisa,
                fd_tgl_piutang, fd_jatuh_tempo, fd_rencana_cair,
                fs_kd_iii, fs_keterangan, fs_uraian,
                fs_kd_bp_piutang_tipe1, fs_kd_bp_piutang_tipe2,
                fs_kd_mr, fs_kd_bart_aktif, fn_order_pelunasan,
                fn_nilai_jasa, fn_nilai_obat,
                fs_no_peserta, fs_nm_peserta, fs_kd_bu, fs_departemen)
            VALUES (
                @fs_kd_piutang, @fs_kd_jurnal_buat, @fs_kd_rek,
                @fn_piutang, @fn_sisa,
                @fd_tgl_piutang, @fd_jatuh_tempo, @fd_rencana_cair,
                @fs_kd_iii, @fs_keterangan, @fs_uraian,
                @fs_kd_bp_piutang_tipe1, @fs_kd_bp_piutang_tipe2,
                @fs_kd_mr, @fs_kd_bart_aktif, @fn_order_pelunasan,
                @fn_nilai_jasa, @fn_nilai_obat,
                @fs_no_peserta, @fs_nm_peserta, @fs_kd_bu, @fs_departemen)
            """;
        var dp = new DynamicParameters();
        dp.AddParam("@fs_kd_piutang", kdPiutang, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_jurnal_buat", line.fs_kd_jurnal, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_rek", line.fs_kd_rek, SqlDbType.VarChar);
        dp.AddParam("@fn_piutang", line.fn_jurnald, SqlDbType.Decimal);
        dp.AddParam("@fn_sisa", line.fn_jurnald, SqlDbType.Decimal);
        dp.AddParam("@fd_tgl_piutang", line.fd_tgl_jurnal, SqlDbType.VarChar);
        dp.AddParam("@fd_jatuh_tempo", tglJatuhTempo, SqlDbType.VarChar);
        dp.AddParam("@fd_rencana_cair", tglJatuhTempo, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_iii", line.fs_string03, SqlDbType.VarChar);
        dp.AddParam("@fs_keterangan", line.fs_keterangan ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@fs_uraian", line.fs_uraian ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_bp_piutang_tipe1", line.fs_string06 ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_bp_piutang_tipe2", line.fs_string07 ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_mr", line.fs_kd_mr ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_bart_aktif", kdBartAktif, SqlDbType.VarChar);
        dp.AddParam("@fn_order_pelunasan", orderPelunasan, SqlDbType.Decimal);
        dp.AddParam("@fn_nilai_jasa", line.fn_nilai_jasa, SqlDbType.Decimal);
        dp.AddParam("@fn_nilai_obat", line.fn_nilai_obat, SqlDbType.Decimal);
        dp.AddParam("@fs_no_peserta", peserta.NoPeserta, SqlDbType.VarChar);
        dp.AddParam("@fs_nm_peserta", peserta.NmPeserta, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_bu", peserta.KdBu, SqlDbType.VarChar);
        dp.AddParam("@fs_departemen", peserta.Departemen, SqlDbType.VarChar);
        conn.Execute(sql, dp);
    }

    private static void InsertInitialPiutangDtl(SqlConnection conn, JurnalPiutangRow line, string kdPiutang)
    {
        const string sql = """
            INSERT INTO t_bp_piutang_dtl (
                fs_kd_piutang, fs_kd_jurnal_buat, fs_kd_jurnal_lunas,
                fn_transaksi, fd_tgl_transaksi)
            VALUES (
                @fs_kd_piutang, @fs_kd_jurnal_buat, '',
                @fn_transaksi, @fd_tgl_transaksi)
            """;
        var dp = new DynamicParameters();
        dp.AddParam("@fs_kd_piutang", kdPiutang, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_jurnal_buat", line.fs_kd_jurnal, SqlDbType.VarChar);
        dp.AddParam("@fn_transaksi", line.fn_jurnald, SqlDbType.Decimal);
        dp.AddParam("@fd_tgl_transaksi", line.fd_tgl_jurnal, SqlDbType.VarChar);
        conn.Execute(sql, dp);
    }

    private static void UpdateJurnalDtlRef(SqlConnection conn, string roJurnalId, int fnUrut, string kdPiutang)
    {
        const string sql = """
            UPDATE t_jurnal_dtl
            SET fs_string09 = @KdPiutang
            WHERE fs_kd_jurnal = @RoId
              AND fn_urut = @FnUrut
            """;
        var dp = new DynamicParameters();
        dp.AddParam("@KdPiutang", kdPiutang, SqlDbType.VarChar);
        dp.AddParam("@RoId", roJurnalId, SqlDbType.VarChar);
        dp.AddParam("@FnUrut", fnUrut, SqlDbType.Int);
        conn.Execute(sql, dp);
    }

    private static void RecalculateSisa(SqlConnection conn, string kdPiutang)
    {
        const string sql = """
            UPDATE t_bp_piutang_hdr
            SET fn_sisa = fn_piutang - ISNULL((
                SELECT SUM(fn_transaksi)
                FROM t_bp_piutang_dtl
                WHERE fs_kd_piutang = @KdPiutang
                  AND fs_kd_jurnal_buat = ''
                  AND fs_kd_jurnal_lunas <> ''
            ), 0)
            WHERE fs_kd_piutang = @KdPiutang
            """;
        var dp = new DynamicParameters();
        dp.AddParam("@KdPiutang", kdPiutang, SqlDbType.VarChar);
        conn.Execute(sql, dp);
    }

    private static string LoadKodeRegHutang(SqlConnection conn, string regId)
    {
        const string sql = "SELECT TOP 1 fs_kd_reg_hut FROM ta_registrasi6 WHERE fs_kd_reg = @RegId";
        var dp = new DynamicParameters();
        dp.AddParam("@RegId", regId, SqlDbType.VarChar);
        return conn.QueryFirstOrDefault<string>(sql, dp) ?? string.Empty;
    }

    private static Dictionary<string, decimal> LoadBillingGrupTotals(
        SqlConnection conn, string regId, string regHutang)
    {
        var totals = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

        void AccumulateFromBilling(string targetRegId)
        {
            if (string.IsNullOrWhiteSpace(targetRegId))
                return;

            const string sqlBill = """
                SELECT
                    bb.fs_kd_bp_piutang_grup AS KdGrup,
                    ISNULL(SUM(aa.fn_total), 0) AS TotalBill
                FROM ta_trs_billing aa
                INNER JOIN ta_rekap_cetak_tarif bb ON aa.fs_kd_rekap_cetak = bb.fs_kd_rekap_cetak_tarif
                INNER JOIN t_bp_piutang_grup cc ON bb.fs_kd_bp_piutang_grup = cc.fs_kd_bp_piutang_grup
                WHERE aa.fs_kd_reg = @RegId
                GROUP BY bb.fs_kd_bp_piutang_grup
                """;
            var dp = new DynamicParameters();
            dp.AddParam("@RegId", targetRegId, SqlDbType.VarChar);
            foreach (var row in conn.Query<BillingGrupRow>(sqlBill, dp))
            {
                totals[row.KdGrup] = totals.GetValueOrDefault(row.KdGrup) + row.TotalBill;
            }
        }

        AccumulateFromBilling(regHutang);
        AccumulateFromBilling(regId);

        var nilaiAdmMaterai = GetAdmMateraiWithoutBl(conn, regHutang) + GetAdmMateraiWithoutBl(conn, regId);
        if (nilaiAdmMaterai != 0m)
        {
            var kdGrupAdm = LoadPiutangGrupAdm(conn);
            if (!string.IsNullOrWhiteSpace(kdGrupAdm))
            {
                totals[kdGrupAdm] = totals.GetValueOrDefault(kdGrupAdm) + nilaiAdmMaterai;
            }
        }

        return totals;
    }

    private static decimal GetAdmMateraiWithoutBl(SqlConnection conn, string regId)
    {
        if (string.IsNullOrWhiteSpace(regId))
            return 0m;

        const string sqlRef = """
            SELECT TOP 1 fs_kd_trs_bl_admin, fs_kd_trs_bl_materai
            FROM ta_reg_trs_ref
            WHERE fs_kd_reg = @RegId
            """;
        var dp = new DynamicParameters();
        dp.AddParam("@RegId", regId, SqlDbType.VarChar);
        var trsRef = conn.QueryFirstOrDefault<RegTrsRefAdmRow>(sqlRef, dp);

        if (trsRef is not null &&
            (!string.IsNullOrWhiteSpace(trsRef.fs_kd_trs_bl_admin) ||
             !string.IsNullOrWhiteSpace(trsRef.fs_kd_trs_bl_materai)))
        {
            return 0m;
        }

        const string sqlAdm = """
            SELECT ISNULL(fn_biaya_administrasi + fn_biaya_meterai, 0)
            FROM ta_registrasi
            WHERE fs_kd_reg = @RegId
            """;
        return conn.ExecuteScalar<decimal>(sqlAdm, dp);
    }

    private static string LoadPiutangGrupAdm(SqlConnection conn)
    {
        const string sql = """
            SELECT TOP 1 aa.fs_value
            FROM tz_parameter_sistem aa
            INNER JOIN t_bp_piutang_grup bb ON aa.fs_value = bb.fs_kd_bp_piutang_grup
            WHERE aa.fs_kd_parameter IN ('KEU_BP_PIUTANG_GRUP_ADM', 'BIL_REGOUT_PIUTANG_GRUP_ADM', 'PIUTANG_GRUP_ADM')
            """;
        return conn.QueryFirstOrDefault<string>(sql) ?? string.Empty;
    }

    private static string ExtractKodeJaminan(string kdIii)
    {
        var trimmed = (kdIii ?? string.Empty).Trim();
        return trimmed.StartsWith("JAMINAN", StringComparison.OrdinalIgnoreCase) && trimmed.Length > 7
            ? trimmed[7..]
            : trimmed;
    }

    private static string ParseDmyToYmd(string? dmyOrYmd, string fallbackYmd)
    {
        if (string.IsNullOrWhiteSpace(dmyOrYmd))
            return fallbackYmd;

        var trimmed = dmyOrYmd.Trim();
        if (DateTime.TryParseExact(trimmed, "dd-MM-yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dtDmy))
            return dtDmy.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (DateTime.TryParseExact(trimmed, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dtYmd))
            return dtYmd.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        return fallbackYmd;
    }

    private sealed record JurnalPiutangRow(
        string fs_kd_jurnal,
        decimal fn_urut,
        string fs_kd_rek,
        string? fs_uraian,
        decimal fn_jurnald,
        string fs_string03,
        string? fs_string05,
        string? fs_string06,
        string? fs_string07,
        decimal fn_nilai_jasa,
        decimal fn_nilai_obat,
        string fd_tgl_jurnal,
        string? fs_keterangan,
        string? fs_kd_mr);

    private sealed record VoidedPiutangRow(
        string fs_kd_piutang,
        string? fs_kd_bart_aktif,
        decimal fn_order_pelunasan);

    private sealed record PesertaInfo(
        string NoPeserta,
        string NmPeserta,
        string KdBu,
        string Departemen);

    private sealed record ActivePiutangRow(
        string fs_kd_piutang,
        string fs_kd_iii);

    private sealed record BillingGrupRow(
        string KdGrup,
        decimal TotalBill);

    private sealed record RegTrsRefAdmRow(
        string? fs_kd_trs_bl_admin,
        string? fs_kd_trs_bl_materai);
}
