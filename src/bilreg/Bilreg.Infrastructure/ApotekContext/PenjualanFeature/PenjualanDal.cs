using System.Data;
using System.Data.SqlClient;
using System.Text;
using Bilreg.Application.ApotekContext.PenjualanFeature;
using Bilreg.Domain.ApotekContext.PenjualanFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;

namespace Bilreg.Infrastructure.ApotekContext.PenjualanFeature;

/// <summary>
/// Implementasi Dapper DAL untuk 68 kolom tabel tb_trs_dobill_umum.
/// Menyediakan operasi Insert, Update, SoftVoid, Delete, dan queries dengan filter void aktif.
/// </summary>
public class PenjualanDal : IPenjualanDal
{
    private const string ApiUser = "BILREG-API";
    private readonly DatabaseOptions _opt;

    public PenjualanDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void Insert(PenjualanDto dto, SqlConnection? conn = null, SqlTransaction? tx = null)
    {
        const string sql = """
            INSERT INTO tb_trs_dobill_umum (
                fs_kd_trs, fd_tgl_trs, fs_jam_trs, fs_kd_petugas,
                fd_tgl_void, fs_jam_void, fs_kd_petugas_void,
                fs_kd_resep, fs_kd_layanan_resep, fs_kd_petugas_medis, fs_kd_layanan,
                fs_kd_reg, fs_nm_pasien, fs_alm_pasien, fs_alm2_pasien, fs_kota_pasien, fs_sex,
                fn_sub_total, fn_diskon_lain, fn_biaya_lain, fn_grand_total, fn_kas, fn_sisa,
                fs_kd_rek_kas, fs_kd_rek_sisa, fs_kd_tipe_barang, fs_kd_trs_kwitansi,
                fn_sum_sub_total, fn_sum_biaya, fn_sum_tax_rupiah, fs_kd_petugas_kasir,
                fn_bank, fn_kartu_kredit, fs_kd_jenis_bank, fs_kd_jenis_kartu_kredit,
                fs_kd_kelas, fs_kd_rek_bank, fs_kd_rek_diskon_lain, fs_no_kartu_kredit,
                fs_kd_rek_kartu_kredit, fs_kd_rek_pdpt, fs_kd_trs_charge, fs_kd_trs_deposit,
                fs_kd_tipe_jaminan, fs_no_bank, fn_pembulatan, fs_kd_trs_gen, fn_bulat,
                fs_kd_trs_mutasi, fd_tgl_serah, fs_jam_serah, fs_kd_petugas_serah,
                fs_catatan_lain, fb_reserved_order, fs_no_dok, fn_genkeu, fb_odd,
                CRTTGL, CRTJAM, CRTIPA, CRTVER, CRTUSR,
                UPDTGL, UPDJAM, UPDIPA, UPDVER, UPDUSR,
                fd_tgl_jam_trs
            ) VALUES (
                @fs_kd_trs, @fd_tgl_trs, @fs_jam_trs, @fs_kd_petugas,
                @fd_tgl_void, @fs_jam_void, @fs_kd_petugas_void,
                @fs_kd_resep, @fs_kd_layanan_resep, @fs_kd_petugas_medis, @fs_kd_layanan,
                @fs_kd_reg, @fs_nm_pasien, @fs_alm_pasien, @fs_alm2_pasien, @fs_kota_pasien, @fs_sex,
                @fn_sub_total, @fn_diskon_lain, @fn_biaya_lain, @fn_grand_total, @fn_kas, @fn_sisa,
                @fs_kd_rek_kas, @fs_kd_rek_sisa, @fs_kd_tipe_barang, @fs_kd_trs_kwitansi,
                @fn_sum_sub_total, @fn_sum_biaya, @fn_sum_tax_rupiah, @fs_kd_petugas_kasir,
                @fn_bank, @fn_kartu_kredit, @fs_kd_jenis_bank, @fs_kd_jenis_kartu_kredit,
                @fs_kd_kelas, @fs_kd_rek_bank, @fs_kd_rek_diskon_lain, @fs_no_kartu_kredit,
                @fs_kd_rek_kartu_kredit, @fs_kd_rek_pdpt, @fs_kd_trs_charge, @fs_kd_trs_deposit,
                @fs_kd_tipe_jaminan, @fs_no_bank, @fn_pembulatan, @fs_kd_trs_gen, @fn_bulat,
                @fs_kd_trs_mutasi, @fd_tgl_serah, @fs_jam_serah, @fs_kd_petugas_serah,
                @fs_catatan_lain, @fb_reserved_order, @fs_no_dok, @fn_genkeu, @fb_odd,
                @CRTTGL, @CRTJAM, @CRTIPA, @CRTVER, @CRTUSR,
                @UPDTGL, @UPDJAM, @UPDIPA, @UPDVER, @UPDUSR,
                @fd_tgl_jam_trs
            )
            """;

        ExecuteSql(sql, dto, conn, tx);
    }

    public void Update(PenjualanDto dto, SqlConnection? conn = null, SqlTransaction? tx = null)
    {
        const string sql = """
            UPDATE tb_trs_dobill_umum
            SET
                fd_tgl_trs = @fd_tgl_trs,
                fs_jam_trs = @fs_jam_trs,
                fs_kd_petugas = @fs_kd_petugas,
                fd_tgl_void = @fd_tgl_void,
                fs_jam_void = @fs_jam_void,
                fs_kd_petugas_void = @fs_kd_petugas_void,
                fs_kd_resep = @fs_kd_resep,
                fs_kd_layanan_resep = @fs_kd_layanan_resep,
                fs_kd_petugas_medis = @fs_kd_petugas_medis,
                fs_kd_layanan = @fs_kd_layanan,
                fs_kd_reg = @fs_kd_reg,
                fs_nm_pasien = @fs_nm_pasien,
                fs_alm_pasien = @fs_alm_pasien,
                fs_alm2_pasien = @fs_alm2_pasien,
                fs_kota_pasien = @fs_kota_pasien,
                fs_sex = @fs_sex,
                fn_sub_total = @fn_sub_total,
                fn_diskon_lain = @fn_diskon_lain,
                fn_biaya_lain = @fn_biaya_lain,
                fn_grand_total = @fn_grand_total,
                fn_kas = @fn_kas,
                fn_sisa = @fn_sisa,
                fs_kd_rek_kas = @fs_kd_rek_kas,
                fs_kd_rek_sisa = @fs_kd_rek_sisa,
                fs_kd_tipe_barang = @fs_kd_tipe_barang,
                fs_kd_trs_kwitansi = @fs_kd_trs_kwitansi,
                fn_sum_sub_total = @fn_sum_sub_total,
                fn_sum_biaya = @fn_sum_biaya,
                fn_sum_tax_rupiah = @fn_sum_tax_rupiah,
                fs_kd_petugas_kasir = @fs_kd_petugas_kasir,
                fn_bank = @fn_bank,
                fn_kartu_kredit = @fn_kartu_kredit,
                fs_kd_jenis_bank = @fs_kd_jenis_bank,
                fs_kd_jenis_kartu_kredit = @fs_kd_jenis_kartu_kredit,
                fs_kd_kelas = @fs_kd_kelas,
                fs_kd_rek_bank = @fs_kd_rek_bank,
                fs_kd_rek_diskon_lain = @fs_kd_rek_diskon_lain,
                fs_no_kartu_kredit = @fs_no_kartu_kredit,
                fs_kd_rek_kartu_kredit = @fs_kd_rek_kartu_kredit,
                fs_kd_rek_pdpt = @fs_kd_rek_pdpt,
                fs_kd_trs_charge = @fs_kd_trs_charge,
                fs_kd_trs_deposit = @fs_kd_trs_deposit,
                fs_kd_tipe_jaminan = @fs_kd_tipe_jaminan,
                fs_no_bank = @fs_no_bank,
                fn_pembulatan = @fn_pembulatan,
                fs_kd_trs_gen = @fs_kd_trs_gen,
                fn_bulat = @fn_bulat,
                fs_kd_trs_mutasi = @fs_kd_trs_mutasi,
                fd_tgl_serah = @fd_tgl_serah,
                fs_jam_serah = @fs_jam_serah,
                fs_kd_petugas_serah = @fs_kd_petugas_serah,
                fs_catatan_lain = @fs_catatan_lain,
                fb_reserved_order = @fb_reserved_order,
                fs_no_dok = @fs_no_dok,
                fn_genkeu = @fn_genkeu,
                fb_odd = @fb_odd,
                UPDTGL = @UPDTGL,
                UPDJAM = @UPDJAM,
                UPDIPA = @UPDIPA,
                UPDVER = @UPDVER,
                UPDUSR = @UPDUSR,
                fd_tgl_jam_trs = @fd_tgl_jam_trs
            WHERE
                fs_kd_trs = @fs_kd_trs
            """;

        ExecuteSql(sql, dto, conn, tx);
    }

    public void SoftVoid(
        string penjualanId,
        string tglVoid,
        string jamVoid,
        string userVoid,
        string reason,
        SqlConnection? conn = null,
        SqlTransaction? tx = null)
    {
        const string sql = """
            UPDATE tb_trs_dobill_umum
            SET
                fd_tgl_void = @tglVoid,
                fs_jam_void = @jamVoid,
                fs_kd_petugas_void = @userVoid,
                fs_catatan_lain = @reason,
                UPDTGL = @tglVoid,
                UPDJAM = @jamVoid,
                UPDUSR = @userVoid
            WHERE
                fs_kd_trs = @penjualanId
            """;

        var dp = new { penjualanId, tglVoid, jamVoid, userVoid, reason };
        ExecuteSql(sql, dp, conn, tx);
    }

    public void Delete(IPenjualanKey key, SqlConnection? conn = null, SqlTransaction? tx = null)
    {
        const string sql = """
            DELETE FROM tb_trs_dobill_umum
            WHERE fs_kd_trs = @PenjualanId
            """;

        var dp = new { PenjualanId = ToAnsi(key.PenjualanId, 10) };
        ExecuteSql(sql, dp, conn, tx);
    }

    public PenjualanDto? GetData(IPenjualanKey key, SqlConnection? conn = null, SqlTransaction? tx = null)
    {
        var sql = $"""
            {SelectClause()}
            WHERE
                aa.fs_kd_trs = @PenjualanId
            """;

        var dp = new { PenjualanId = ToAnsi(key.PenjualanId, 10) };
        return QuerySingle(sql, dp, conn, tx);
    }

    public IEnumerable<PenjualanDto> ListByReg(string regId)
    {
        var sql = $"""
            {SelectClause()}
            WHERE
                aa.fs_kd_reg = @regId
                AND (aa.fd_tgl_void = '' OR aa.fd_tgl_void = '3000-01-01')
            ORDER BY
                aa.fd_tgl_trs DESC, aa.fs_jam_trs DESC
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<PenjualanDto>(sql, new { regId = ToAnsi(regId, 10) });
    }

    public IEnumerable<PenjualanDto> ListWorklist(string tglTrs)
    {
        var sql = $"""
            {SelectClause()}
            WHERE
                aa.fd_tgl_trs = @tglTrs
                AND (aa.fd_tgl_void = '' OR aa.fd_tgl_void = '3000-01-01')
            ORDER BY
                aa.fs_jam_trs DESC
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<PenjualanDto>(sql, new { tglTrs = ToAnsi(tglTrs, 10) });
    }

    public IEnumerable<PenjualanDto> ListByResep(string resepId)
    {
        var sql = $"""
            {SelectClause()}
            WHERE
                aa.fs_kd_resep = @resepId
                AND (aa.fd_tgl_void = '' OR aa.fd_tgl_void = '3000-01-01')
            ORDER BY
                aa.fd_tgl_trs DESC, aa.fs_jam_trs DESC
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<PenjualanDto>(sql, new { resepId = ToAnsi(resepId, 10) });
    }

    public IReadOnlySet<string> ListBilledResepIds(IEnumerable<string> resepIds)
    {
        var ids = resepIds?.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList() ?? [];
        if (ids.Count == 0)
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        const string sql = """
            SELECT DISTINCT fs_kd_resep
            FROM tb_trs_dobill_umum
            WHERE fs_kd_resep IN @ids
              AND (fd_tgl_void = '' OR fd_tgl_void = '3000-01-01' OR fd_tgl_void IS NULL)
            """;

        var ansiIds = ids.Select(id => new DbString { Value = id, IsAnsi = true, Length = 20 }).ToList();
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        var rows = conn.Query<string>(sql, new { ids = ansiIds });
        return new HashSet<string>(rows, StringComparer.OrdinalIgnoreCase);
    }

    public (IReadOnlyList<PenjualanHistoryItemResponse> Items, int TotalCount) ListHistory(
        DateOnly startDate,
        DateOnly endDate,
        string? layananId,
        int? statusFilter,
        int? jenisPenjualan,
        string? search,
        int page,
        int pageSize)
    {
        var (sql, parameters) = BuildHistoryQuery(
            startDate, endDate, layananId, statusFilter, jenisPenjualan, search, page, pageSize);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        var rows = conn.Query<PenjualanHistoryRowDto>(sql, parameters).ToList();
        var totalCount = rows.Count > 0 ? rows[0].TotalCount : 0;
        var items = rows.Select(r => r.ToResponse()).ToList();
        return (items, totalCount);
    }

    internal static (string Sql, DynamicParameters Parameters) BuildHistoryQuery(
        DateOnly startDate,
        DateOnly endDate,
        string? layananId,
        int? statusFilter,
        int? jenisPenjualan,
        string? search,
        int page,
        int pageSize)
    {
        var sql = new StringBuilder("""
            SELECT
                aa.fs_kd_trs,
                aa.fd_tgl_trs,
                aa.fs_jam_trs,
                aa.fd_tgl_void,
                aa.fs_kd_resep,
                aa.fs_kd_reg,
                aa.fs_nm_pasien,
                aa.fs_kd_layanan,
                ISNULL(ly.fs_nm_layanan, '') AS fs_nm_layanan,
                aa.fs_kd_tipe_jaminan,
                ISNULL(tj.fs_nm_tipe_jaminan, '') AS fs_nm_tipe_jaminan,
                aa.fn_grand_total,
                aa.fd_tgl_serah,
                aa.fs_kd_trs_charge,
                aa.fs_kd_trs_kwitansi,
                CAST(CASE WHEN NULLIF(LTRIM(RTRIM(ISNULL(tb.fs_kd_rekap_cetak, ''))), '') IS NOT NULL THEN 1 ELSE 0 END AS BIT) AS IsBillingClosed,
                CAST(CASE
                    WHEN NULLIF(LTRIM(RTRIM(ISNULL(aa.fs_kd_reg, ''))), '') IS NOT NULL
                     AND (
                         rg.fs_kd_reg IS NULL
                         OR (NULLIF(LTRIM(RTRIM(ISNULL(rg.fd_tgl_void, ''))), '') IS NOT NULL AND LTRIM(RTRIM(rg.fd_tgl_void)) <> '3000-01-01')
                         OR (NULLIF(LTRIM(RTRIM(ISNULL(rg.fd_tgl_keluar, ''))), '') IS NOT NULL AND LTRIM(RTRIM(rg.fd_tgl_keluar)) <> '3000-01-01')
                     )
                    THEN 1 ELSE 0
                END AS BIT) AS IsRegKeluar,
                ISNULL(itm.ItemCount, 0) AS ItemCount,
                COUNT(*) OVER() AS TotalCount
            FROM tb_trs_dobill_umum aa
            LEFT JOIN ta_layanan ly ON aa.fs_kd_layanan = ly.fs_kd_layanan
            LEFT JOIN ta_tipe_jaminan tj ON aa.fs_kd_tipe_jaminan = tj.fs_kd_tipe_jaminan
            LEFT JOIN ta_trs_billing tb ON aa.fs_kd_trs_charge = tb.fs_kd_trs
            LEFT JOIN ta_registrasi rg ON aa.fs_kd_reg = rg.fs_kd_reg
            OUTER APPLY (
                SELECT COUNT(*) AS ItemCount
                FROM tb_trs_dobill_umum2 dd
                WHERE dd.fs_kd_trs = aa.fs_kd_trs
            ) itm
            WHERE aa.fd_tgl_trs >= @startDate
              AND aa.fd_tgl_trs <= @endDate
            """);

        var parameters = new DynamicParameters();
        parameters.Add("startDate", new DbString { Value = startDate.ToString("yyyy-MM-dd"), IsAnsi = true, Length = 10 });
        parameters.Add("endDate", new DbString { Value = endDate.ToString("yyyy-MM-dd"), IsAnsi = true, Length = 10 });

        if (!string.IsNullOrWhiteSpace(layananId))
        {
            sql.AppendLine("\n  AND aa.fs_kd_layanan = @layananId");
            parameters.Add("layananId", new DbString { Value = layananId.Trim(), IsAnsi = true, Length = 10 });
        }

        if (statusFilter.HasValue)
        {
            switch ((PenjualanStatusEnum)statusFilter.Value)
            {
                case PenjualanStatusEnum.Cancelled:
                    sql.AppendLine("\n  AND (aa.fd_tgl_void IS NOT NULL AND aa.fd_tgl_void <> '' AND aa.fd_tgl_void <> '3000-01-01')");
                    break;
                case PenjualanStatusEnum.FinanciallyCleared:
                    sql.AppendLine("\n  AND (aa.fd_tgl_void IS NULL OR aa.fd_tgl_void = '' OR aa.fd_tgl_void = '3000-01-01')");
                    sql.AppendLine("  AND (aa.fs_kd_trs_kwitansi IS NOT NULL AND aa.fs_kd_trs_kwitansi <> '')");
                    break;
                case PenjualanStatusEnum.Issued:
                    sql.AppendLine("\n  AND (aa.fd_tgl_void IS NULL OR aa.fd_tgl_void = '' OR aa.fd_tgl_void = '3000-01-01')");
                    sql.AppendLine("  AND (aa.fs_kd_trs_kwitansi IS NULL OR aa.fs_kd_trs_kwitansi = '')");
                    break;
                default:
                    sql.AppendLine("\n  AND 1 = 0");
                    break;
            }
        }

        if (jenisPenjualan.HasValue)
        {
            switch ((JenisPenjualanEnum)jenisPenjualan.Value)
            {
                case JenisPenjualanEnum.PrescriptionBased:
                    sql.AppendLine("\n  AND (aa.fs_kd_resep IS NOT NULL AND aa.fs_kd_resep <> '')");
                    break;
                case JenisPenjualanEnum.RegisteredDirect:
                    sql.AppendLine("\n  AND (aa.fs_kd_resep IS NULL OR aa.fs_kd_resep = '')");
                    sql.AppendLine("  AND (aa.fs_kd_reg IS NOT NULL AND aa.fs_kd_reg <> '')");
                    break;
                case JenisPenjualanEnum.WalkInOTC:
                    sql.AppendLine("\n  AND (aa.fs_kd_resep IS NULL OR aa.fs_kd_resep = '')");
                    sql.AppendLine("  AND (aa.fs_kd_reg IS NULL OR aa.fs_kd_reg = '')");
                    break;
                default:
                    sql.AppendLine("\n  AND 1 = 0");
                    break;
            }
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            sql.AppendLine("\n  AND (aa.fs_kd_trs LIKE @search OR aa.fs_kd_reg LIKE @search OR aa.fs_kd_resep LIKE @search OR aa.fs_nm_pasien LIKE @search)");
            parameters.Add("search", new DbString { Value = $"%{search.Trim()}%", IsAnsi = true, Length = 102 });
        }

        sql.AppendLine("""
            ORDER BY aa.fd_tgl_trs DESC, aa.fs_jam_trs DESC, aa.fs_kd_trs DESC
            OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY
            """);

        parameters.Add("offset", (Math.Max(1, page) - 1) * pageSize, DbType.Int32);
        parameters.Add("pageSize", pageSize, DbType.Int32);

        return (sql.ToString(), parameters);
    }

    private void ExecuteSql(string sql, object param, SqlConnection? conn, SqlTransaction? tx)
    {
        if (conn != null)
        {
            conn.Execute(sql, param, tx);
        }
        else
        {
            using var localConn = new SqlConnection(ConnStringHelper.Get(_opt));
            localConn.Execute(sql, param);
        }
    }

    private PenjualanDto? QuerySingle(string sql, object param, SqlConnection? conn, SqlTransaction? tx)
    {
        if (conn != null)
        {
            return conn.QuerySingleOrDefault<PenjualanDto>(sql, param, tx);
        }
        else
        {
            using var localConn = new SqlConnection(ConnStringHelper.Get(_opt));
            return localConn.QuerySingleOrDefault<PenjualanDto>(sql, param);
        }
    }

    private static DbString ToAnsi(string? value, int columnLength) =>
        new() { Value = value, IsAnsi = true, Length = Math.Max(columnLength, value?.Length ?? 0) };

    private static string SelectClause() => """
        SELECT
            aa.fs_kd_trs,
            aa.fd_tgl_trs,
            aa.fs_jam_trs,
            aa.fs_kd_petugas,
            aa.fd_tgl_void,
            aa.fs_jam_void,
            aa.fs_kd_petugas_void,
            aa.fs_kd_resep,
            aa.fs_kd_layanan_resep,
            aa.fs_kd_petugas_medis,
            aa.fs_kd_layanan,
            aa.fs_kd_reg,
            aa.fs_nm_pasien,
            aa.fs_alm_pasien,
            aa.fs_alm2_pasien,
            aa.fs_kota_pasien,
            aa.fs_sex,
            aa.fn_sub_total,
            aa.fn_diskon_lain,
            aa.fn_biaya_lain,
            aa.fn_grand_total,
            aa.fn_kas,
            aa.fn_sisa,
            aa.fs_kd_rek_kas,
            aa.fs_kd_rek_sisa,
            aa.fs_kd_tipe_barang,
            aa.fs_kd_trs_kwitansi,
            aa.fn_sum_sub_total,
            aa.fn_sum_biaya,
            aa.fn_sum_tax_rupiah,
            aa.fs_kd_petugas_kasir,
            aa.fn_bank,
            aa.fn_kartu_kredit,
            aa.fs_kd_jenis_bank,
            aa.fs_kd_jenis_kartu_kredit,
            aa.fs_kd_kelas,
            aa.fs_kd_rek_bank,
            aa.fs_kd_rek_diskon_lain,
            aa.fs_no_kartu_kredit,
            aa.fs_kd_rek_kartu_kredit,
            aa.fs_kd_rek_pdpt,
            aa.fs_kd_trs_charge,
            aa.fs_kd_trs_deposit,
            aa.fs_kd_tipe_jaminan,
            aa.fs_no_bank,
            aa.fn_pembulatan,
            aa.fs_kd_trs_gen,
            aa.fn_bulat,
            aa.fs_kd_trs_mutasi,
            aa.fd_tgl_serah,
            aa.fs_jam_serah,
            aa.fs_kd_petugas_serah,
            aa.fs_catatan_lain,
            aa.fb_reserved_order,
            aa.fs_no_dok,
            aa.fn_genkeu,
            aa.fb_odd,
            aa.CRTTGL,
            aa.CRTJAM,
            aa.CRTIPA,
            aa.CRTVER,
            aa.CRTUSR,
            aa.UPDTGL,
            aa.UPDJAM,
            aa.UPDIPA,
            aa.UPDVER,
            aa.UPDUSR,
            aa.fd_tgl_jam_trs
        FROM
            tb_trs_dobill_umum aa
        """;
}
