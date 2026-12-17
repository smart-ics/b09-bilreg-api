using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using Bilreg.Application.AccountingContext.JurnalFeature;
using Bilreg.Domain.AccountingContext.JurnalFeature;
using Bilreg.Domain.AccountingContext.UnitFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.AccountingContext.JurnalFeature;

public class JurnalRoReadDal : IJurnalRoReadDal
{
    private readonly DatabaseOptions _opt;

    public JurnalRoReadDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public JurnalRoContext LoadContext(string regId, string userId)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Open();

        var reg = LoadRegHeader(conn, regId)
            ?? throw new KeyNotFoundException($"Registrasi '{regId}' tidak ditemukan.");

        var reg8 = reg.fs_kd_reg.Length >= 8 ? reg.fs_kd_reg[^8..] : reg.fs_kd_reg;
        var roJurnalId = $"RO{reg8}";
        var petugasKeluar = !string.IsNullOrWhiteSpace(reg.fs_kd_petugas_keluar)
            ? reg.fs_kd_petugas_keluar.Trim()
            : userId.Trim();
        var petugasId = !string.IsNullOrWhiteSpace(userId)
            ? userId.Trim()
            : petugasKeluar;

        var kodePegawaiKasir = LoadKodePegawaiKasir(conn, petugasKeluar);
        var kodePiutangTipe = ResolveKodePiutangTipe(conn, reg.fs_kd_layanan, reg.fs_kd_instalasi_dk);
        var coaParams = LoadCoaParams(conn, reg);
        var listAlokasi = LoadAlokasi(conn, reg.fs_kd_reg);
        var (bypriJasa, bypriObat) = LoadBypriBillingBreakdown(conn, reg.fs_kd_reg);
        var nilaiHutangLalu = LoadNilaiHutangLalu(conn, reg.fs_kd_reg, roJurnalId);
        var nilaiPelunasanRegLama = nilaiHutangLalu != 0m
            ? LoadPelunasanHutangRegLama(conn, reg.fs_kd_reg, roJurnalId)
            : 0m;
        var listPelunasan = LoadPelunasanPiutangLalu(conn, reg.fs_kd_reg, reg.fs_mr, roJurnalId);

        var tglMasuk = ParseDateOnly(reg.fd_tgl_masuk);
        var tglJamKeluar = ParseDateTime(reg.fd_tgl_keluar, reg.fs_jam_keluar);

        var biayaTambahan = new JurnalRoBiayaTambahan(
            reg.fn_biaya_administrasi,
            reg.fs_kd_trs_bl_admin.Trim(),
            reg.fn_biaya_meterai,
            reg.fs_kd_trs_bl_materai.Trim(),
            reg.fn_biaya_pembulatan_jasa,
            reg.fs_kd_trs_bl_bulat_jasa.Trim(),
            reg.fn_biaya_pembulatan_obat,
            reg.fs_kd_trs_bl_bulat_obat.Trim());

        return new JurnalRoContext(
            reg.fs_kd_reg.Trim(),
            reg.fs_mr.Trim(),
            reg.fs_nm_pasien.Trim(),
            tglMasuk,
            tglJamKeluar,
            petugasId,
            kodePegawaiKasir,
            new UnitReff(reg.fs_kd_unit.Trim(), reg.fs_nm_unit.Trim()),
            new JkReff(reg.fs_kd_jk.Trim(), reg.fs_nm_jk.Trim()),
            kodePiutangTipe,
            coaParams,
            biayaTambahan,
            listAlokasi,
            bypriJasa,
            bypriObat,
            nilaiHutangLalu,
            nilaiPelunasanRegLama,
            listPelunasan);
    }

    private static RegHeaderRow? LoadRegHeader(SqlConnection conn, string regId)
    {
        const string sql = """
            SELECT
                reg.fs_kd_reg,
                reg.fs_mr,
                ISNULL(mr.fs_nm_pasien, '') AS fs_nm_pasien,
                reg.fd_tgl_masuk,
                reg.fd_tgl_keluar,
                reg.fs_jam_keluar,
                ISNULL(reg.fs_kd_petugas_keluar, '') AS fs_kd_petugas_keluar,
                ISNULL(reg.fs_kd_jenis_reg, '') AS fs_kd_jenis_reg,
                ISNULL(reg.fs_kd_layanan, '') AS fs_kd_layanan,
                ISNULL(reg.fs_kd_tipe_jaminan, '') AS fs_kd_tipe_jaminan,
                ISNULL(reg.fn_biaya_administrasi, 0) AS fn_biaya_administrasi,
                ISNULL(reg.fn_biaya_meterai, 0) AS fn_biaya_meterai,
                ISNULL(reg.fn_biaya_pembulatan_jasa, 0) AS fn_biaya_pembulatan_jasa,
                ISNULL(reg.fn_biaya_pembulatan_obat, 0) AS fn_biaya_pembulatan_obat,
                ISNULL(rref.fs_kd_trs_bl_admin, '') AS fs_kd_trs_bl_admin,
                ISNULL(rref.fs_kd_trs_bl_materai, '') AS fs_kd_trs_bl_materai,
                ISNULL(rref.fs_kd_trs_bl_bulat_jasa, '') AS fs_kd_trs_bl_bulat_jasa,
                ISNULL(rref.fs_kd_trs_bl_bulat_obat, '') AS fs_kd_trs_bl_bulat_obat,
                ISNULL(lay.fs_kd_pcc, '') AS fs_kd_unit,
                ISNULL(unt.fs_nm_unit, '') AS fs_nm_unit,
                ISNULL(ins.fs_kd_instalasi_dk, '') AS fs_kd_instalasi_dk,
                ISNULL(jmn.fs_kd_rek_ppdp_jasa_ri, '') AS fs_kd_rek_ppdp_jasa_ri,
                ISNULL(jmn.fs_piut_rawat, '') AS fs_piut_rawat,
                ISNULL(mjk.fs_kd_jk, '') AS fs_kd_jk,
                ISNULL(jk.fs_nm_jk, '') AS fs_nm_jk
            FROM ta_registrasi reg
                LEFT JOIN tc_mr mr ON reg.fs_mr = mr.fs_mr
                LEFT JOIN ta_reg_trs_ref rref ON reg.fs_kd_reg = rref.fs_kd_reg
                LEFT JOIN ta_layanan lay ON reg.fs_kd_layanan = lay.fs_kd_layanan
                LEFT JOIN t_unit unt ON lay.fs_kd_pcc = unt.fs_kd_unit
                LEFT JOIN ta_instalasi ins ON lay.fs_kd_instalasi = ins.fs_kd_instalasi
                LEFT JOIN ta_tipe_jaminan tj ON reg.fs_kd_tipe_jaminan = tj.fs_kd_tipe_jaminan
                LEFT JOIN ta_jaminan jmn ON tj.fs_kd_jaminan = jmn.fs_kd_jaminan
                LEFT JOIN ta_map_jmn_jk mjk ON tj.fs_kd_jaminan = mjk.fs_kd_jaminan
                LEFT JOIN t_jk jk ON mjk.fs_kd_jk = jk.fs_kd_jk
            WHERE reg.fs_kd_reg = @RegId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@RegId", regId, SqlDbType.VarChar);

        return conn.QueryFirstOrDefault<RegHeaderRow>(sql, dp);
    }

    private static string ResolveKodePiutangTipe(SqlConnection conn, string layananId, string instalasiDk)
    {
        if (!string.IsNullOrWhiteSpace(layananId))
        {
            const string sql = """
                IF COL_LENGTH('ta_layanan', 'fs_kd_gen_tipe_piutang') IS NOT NULL
                    EXEC sp_executesql
                        N'SELECT ISNULL(fs_kd_gen_tipe_piutang, '''') FROM ta_layanan WHERE fs_kd_layanan = @LayananId',
                        N'@LayananId VARCHAR(10)',
                        @LayananId = @LayananId
                ELSE
                    SELECT ''
                """;

            var dp = new DynamicParameters();
            dp.AddParam("@LayananId", layananId.Trim(), SqlDbType.VarChar);
            var genTipePiutang = conn.ExecuteScalar<string>(sql, dp)?.Trim() ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(genTipePiutang))
                return genTipePiutang;
        }

        return instalasiDk.Trim();
    }

    private static string LoadKodePegawaiKasir(SqlConnection conn, string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return string.Empty;

        const string sql = """
            SELECT
                ISNULL(fb_kasir, 0) AS fb_kasir,
                ISNULL(fs_kd_peg, '') AS fs_kd_peg
            FROM tz_user
            WHERE fs_kd_user = @UserId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@UserId", userId, SqlDbType.VarChar);

        var row = conn.QueryFirstOrDefault<UserKasirRow>(sql, dp);
        return row is not null && row.fb_kasir
            ? row.fs_kd_peg.Trim()
            : string.Empty;
    }

    private static JurnalRoCoaParams LoadCoaParams(SqlConnection conn, RegHeaderRow reg)
    {
        const string sql = """
            SELECT
                fs_kd_parameter,
                ISNULL(fs_value, '') AS fs_value
            FROM tz_parameter_sistem
            WHERE fs_kd_parameter IN (@ParamAdm, @ParamMat, @ParamBlt)
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ParamAdm", "BIL_REGOUT_REK_ADM", SqlDbType.VarChar);
        dp.AddParam("@ParamMat", "BIL_REGOUT_REK_MAT", SqlDbType.VarChar);
        dp.AddParam("@ParamBlt", "BIL_REGOUT_REK_BLT", SqlDbType.VarChar);

        var map = conn.Query<ParamSistemRow>(sql, dp)
            .ToDictionary(
                x => x.fs_kd_parameter.Trim(),
                x => x.fs_value.Trim(),
                StringComparer.OrdinalIgnoreCase);

        var isInap = string.Equals(reg.fs_kd_jenis_reg.Trim(), "1", StringComparison.Ordinal);
        var kdRekPpdp = isInap
            ? reg.fs_kd_rek_ppdp_jasa_ri.Trim()
            : reg.fs_piut_rawat.Trim();

        return new JurnalRoCoaParams(
            map.GetValueOrDefault("BIL_REGOUT_REK_ADM", string.Empty),
            map.GetValueOrDefault("BIL_REGOUT_REK_MAT", string.Empty),
            map.GetValueOrDefault("BIL_REGOUT_REK_BLT", string.Empty),
            kdRekPpdp);
    }

    private static IReadOnlyList<JurnalRoAlokasiItem> LoadAlokasi(SqlConnection conn, string regId)
    {
        const string sql = """
            SELECT
                r3.fs_kd_bayar,
                ISNULL(r3.fs_kd_rek, '') AS fs_kd_rek,
                ISNULL(r3.fn_jasa, 0) AS fn_jasa,
                ISNULL(r3.fn_obat, 0) AS fn_obat,
                ISNULL(tj.fs_kd_jaminan, '') AS fs_kd_jaminan,
                ISNULL(rek_jmn.fs_kd_rek_tipe, ISNULL(rek_r3.fs_kd_rek_tipe, '')) AS fs_kd_rek_tipe
            FROM ta_registrasi3 r3
                LEFT JOIN ta_tipe_jaminan tj ON r3.fs_kd_bayar = tj.fs_kd_tipe_jaminan
                LEFT JOIN ta_jaminan jmn ON tj.fs_kd_jaminan = jmn.fs_kd_jaminan
                LEFT JOIN t_rek rek_jmn ON jmn.fs_piut_pulang = rek_jmn.fs_kd_rek
                LEFT JOIN t_rek rek_r3 ON r3.fs_kd_rek = rek_r3.fs_kd_rek
            WHERE r3.fs_kd_reg = @RegId
            ORDER BY r3.fs_kd_bayar
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@RegId", regId, SqlDbType.VarChar);

        return conn.Query<AlokasiRow>(sql, dp)
            .Select(x => new JurnalRoAlokasiItem(
                x.fs_kd_bayar.Trim(),
                x.fs_kd_rek.Trim(),
                x.fn_jasa,
                x.fn_obat,
                x.fs_kd_jaminan.Trim(),
                string.Equals(x.fs_kd_rek_tipe.Trim(), "KAS BANK", StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    private static (decimal NilaiJasa, decimal NilaiObat) LoadBypriBillingBreakdown(SqlConnection conn, string regId)
    {
        const string sql = """
            SELECT
                ISNULL(SUM(CASE WHEN bb.fn_modul = 0 THEN aa.fn_trs_n ELSE 0 END), 0) AS NilaiJasa,
                ISNULL(SUM(CASE WHEN bb.fn_modul = 1 THEN aa.fn_trs_n ELSE 0 END), 0) AS NilaiObat
            FROM ta_trs_billing2 aa
                INNER JOIN ta_trs_billing bb ON aa.fs_kd_trs = bb.fs_kd_trs
            WHERE bb.fs_kd_reg = @RegId
              AND aa.fs_kd_jenis_bayar = 'HUT'
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@RegId", regId, SqlDbType.VarChar);

        var row = conn.QueryFirstOrDefault<BypriBreakdownRow>(sql, dp);
        return row is null ? (0m, 0m) : (row.NilaiJasa, row.NilaiObat);
    }

    private static decimal LoadNilaiHutangLalu(SqlConnection conn, string regId, string roJurnalId)
    {
        const string sqlReg6 = """
            SELECT fs_kd_piutang
            FROM ta_registrasi6
            WHERE fs_kd_reg = @RegId
            """;

        var dpReg6 = new DynamicParameters();
        dpReg6.AddParam("@RegId", regId, SqlDbType.VarChar);

        var listPiutangId = conn.Query<string>(sqlReg6, dpReg6)
            .Select(x => x.Trim())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (listPiutangId.Count == 0)
            return 0m;

        const string sqlHutang = """
            SELECT
                ISNULL(SUM(aa.fn_piutang - ISNULL(bb.fn_bayar, 0)), 0) AS fn_sisa_hutang
            FROM t_bp_piutang_hdr aa
                LEFT JOIN (
                    SELECT
                        fs_kd_piutang,
                        ISNULL(SUM(fn_transaksi), 0) AS fn_bayar
                    FROM t_bp_piutang_dtl
                    WHERE fs_kd_jurnal_lunas <> @RoId
                      AND fs_kd_jurnal_buat = ''
                      AND fs_kd_piutang IN @ListPiutangId
                    GROUP BY fs_kd_piutang
                ) bb ON aa.fs_kd_piutang = bb.fs_kd_piutang
            WHERE aa.fs_kd_piutang IN @ListPiutangId
              AND aa.fs_kd_iii = 'JAMINAN000'
              AND aa.fd_tgl_void = '3000-01-01'
            """;

        var dpHutang = new DynamicParameters();
        dpHutang.AddParam("@RoId", roJurnalId, SqlDbType.VarChar);
        dpHutang.Add("@ListPiutangId", listPiutangId);

        return conn.ExecuteScalar<decimal>(sqlHutang, dpHutang);
    }

    private static decimal LoadPelunasanHutangRegLama(SqlConnection conn, string regId, string roJurnalId)
    {
        const string sql = """
            SELECT ISNULL(SUM(a.fn_trs_p), 0) AS fn_bayar
            FROM ta_trs_billing2 a
                INNER JOIN ta_trs_billing b ON a.fs_kd_trs = b.fs_kd_trs
            WHERE a.fs_kd_trs_bayar = @RoId
              AND a.fs_kd_jenis_bayar = 'HUT'
              AND b.fs_kd_reg <> @RegId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@RoId", roJurnalId, SqlDbType.VarChar);
        dp.AddParam("@RegId", regId, SqlDbType.VarChar);

        return conn.ExecuteScalar<decimal>(sql, dp);
    }

    private static IReadOnlyList<JurnalRoPelunasanItem> LoadPelunasanPiutangLalu(
        SqlConnection conn,
        string regId,
        string mrId,
        string roJurnalId)
    {
        if (string.IsNullOrWhiteSpace(regId) || string.IsNullOrWhiteSpace(mrId))
            return [];

        const string sqlCandidateRegs = """
            SELECT DISTINCT fs_kd_reg_hut AS KodeRegLama
            FROM ta_registrasi6
            WHERE fs_kd_reg = @RegId
              AND ISNULL(fs_kd_reg_hut, '') <> ''
            """;

        var dpCand = new DynamicParameters();
        dpCand.AddParam("@RegId", regId, SqlDbType.VarChar);

        var candidateRegs = conn.Query<string>(sqlCandidateRegs, dpCand)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (candidateRegs.Count == 0)
            return [];

        const string sqlLunas = """
            SELECT
                bb.fs_kd_reg AS KodeRegLama,
                ISNULL(SUM(aa.fn_trs_p), 0) AS NilaiLunas
            FROM ta_trs_billing bb
                INNER JOIN ta_trs_billing2 aa ON aa.fs_kd_trs = bb.fs_kd_trs
            WHERE bb.fs_kd_reg IN @CandidateRegs
              AND aa.fs_kd_jenis_bayar = 'HUT'
              AND aa.fs_kd_trs_bayar = @RoId
            GROUP BY bb.fs_kd_reg
            ORDER BY bb.fs_kd_reg
            """;

        var dpLunas = new DynamicParameters();
        dpLunas.Add("@CandidateRegs", candidateRegs);
        dpLunas.AddParam("@RoId", roJurnalId, SqlDbType.VarChar);

        var lunasPerReg = conn.Query<PelunasanPerRegRow>(sqlLunas, dpLunas)
            .Where(x => x.NilaiLunas != 0m && !string.IsNullOrWhiteSpace(x.KodeRegLama))
            .ToList();

        if (lunasPerReg.Count == 0)
            return [];

        var listRegLama = lunasPerReg
            .Select(x => x.KodeRegLama.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        const string sqlPiutang = """
            SELECT
                fs_kd_piutang,
                LEFT(fs_keterangan, 10) AS KodeRegLama,
                ISNULL(fs_kd_rek, '') AS fs_kd_rek,
                ISNULL(fn_sisa, 0) AS fn_sisa
            FROM t_bp_piutang_hdr
            WHERE fs_kd_mr = @MrId
              AND fs_kd_jurnal_buat <> @RoId
              AND LEFT(fs_keterangan, 10) IN @ListRegLama
              AND fn_sisa <> 0
              AND fs_kd_iii = 'JAMINAN000'
              AND fd_tgl_void = '3000-01-01'
            ORDER BY LEFT(fs_keterangan, 10), fd_tgl_piutang
            """;

        var dpPiutang = new DynamicParameters();
        dpPiutang.AddParam("@MrId", mrId.Trim(), SqlDbType.VarChar);
        dpPiutang.AddParam("@RoId", roJurnalId, SqlDbType.VarChar);
        dpPiutang.Add("@ListRegLama", listRegLama);

        var piutangRows = conn.Query<PiutangHdrRow>(sqlPiutang, dpPiutang)
            .GroupBy(x => x.KodeRegLama.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var result = new List<JurnalRoPelunasanItem>();
        foreach (var lunas in lunasPerReg)
        {
            var regLama = lunas.KodeRegLama.Trim();
            if (!piutangRows.TryGetValue(regLama, out var hdrList) || hdrList.Count == 0)
                continue;

            var remaining = lunas.NilaiLunas;
            for (var i = 0; i < hdrList.Count && remaining != 0m; i++)
            {
                var hdr = hdrList[i];
                var isLast = i == hdrList.Count - 1;
                var allocated = isLast || hdr.fn_sisa >= remaining
                    ? remaining
                    : hdr.fn_sisa;

                if (allocated == 0m)
                    continue;

                result.Add(new JurnalRoPelunasanItem(
                    hdr.fs_kd_piutang.Trim(),
                    regLama,
                    hdr.fs_kd_rek.Trim(),
                    allocated));

                remaining -= allocated;
            }
        }

        return result;
    }

    private static DateOnly ParseDateOnly(string value)
    {
        if (DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return parsed;

        return new DateOnly(3000, 1, 1);
    }

    private static DateTime ParseDateTime(string dateValue, string timeValue)
    {
        var dateStr = dateValue.Trim();
        var timeStr = string.IsNullOrWhiteSpace(timeValue) ? "00:00:00" : timeValue.Trim();

        if (DateTime.TryParseExact(
                $"{dateStr} {timeStr}",
                "yyyy-MM-dd HH:mm:ss",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var dt))
            return dt;

        if (DateTime.TryParseExact(dateStr, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return d;

        return DateTime.Now;
    }

    private sealed record RegHeaderRow(
        string fs_kd_reg,
        string fs_mr,
        string fs_nm_pasien,
        string fd_tgl_masuk,
        string fd_tgl_keluar,
        string fs_jam_keluar,
        string fs_kd_petugas_keluar,
        string fs_kd_jenis_reg,
        string fs_kd_layanan,
        string fs_kd_tipe_jaminan,
        decimal fn_biaya_administrasi,
        decimal fn_biaya_meterai,
        decimal fn_biaya_pembulatan_jasa,
        decimal fn_biaya_pembulatan_obat,
        string fs_kd_trs_bl_admin,
        string fs_kd_trs_bl_materai,
        string fs_kd_trs_bl_bulat_jasa,
        string fs_kd_trs_bl_bulat_obat,
        string fs_kd_unit,
        string fs_nm_unit,
        string fs_kd_instalasi_dk,
        string fs_kd_rek_ppdp_jasa_ri,
        string fs_piut_rawat,
        string fs_kd_jk,
        string fs_nm_jk);

    private sealed record UserKasirRow(bool fb_kasir, string fs_kd_peg);

    private sealed record ParamSistemRow(string fs_kd_parameter, string fs_value);

    private sealed record AlokasiRow(
        string fs_kd_bayar,
        string fs_kd_rek,
        decimal fn_jasa,
        decimal fn_obat,
        string fs_kd_jaminan,
        string fs_kd_rek_tipe);

    private sealed record BypriBreakdownRow(decimal NilaiJasa, decimal NilaiObat);

    private sealed record PelunasanPerRegRow(string KodeRegLama, decimal NilaiLunas);

    private sealed record PiutangHdrRow(
        string fs_kd_piutang,
        string KodeRegLama,
        string fs_kd_rek,
        decimal fn_sisa);
}
