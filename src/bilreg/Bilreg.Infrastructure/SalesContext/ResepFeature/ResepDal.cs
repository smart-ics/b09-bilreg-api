using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.SalesContext.ResepFeature.UseCases;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.SalesContext.ResepFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Infrastructure.SalesContext.ResepFeature;

public interface IResepDal :
    Bilreg.Application.SalesContext.ResepFeature.IResepDal,
    IResepVoidDal,
    IResepCreateDal,
    IInsert<ResepDto>,
    IUpdate<ResepDto>,
    IDelete<IResepKey>,
    IGetData<ResepDto, IResepKey>,
    IListData<ResepDto, IRegKey>
{
    new IEnumerable<ResepDto> FindPotentialDuplicate(string pasienId, DateTime date, IEnumerable<string> brgIds);
    IEnumerable<ResepDto> SearchActive(string query, string? dateYmd);
}

public class ResepDal : IResepDal, IResepVoidDal, IResepCreateDal
{
    private const string ApiUser = "BILREG-API";
    private readonly DatabaseOptions _opt;

    public ResepDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void Insert(ResepDto model)
    {
        const string sql = """
            INSERT INTO ta_trs_kartu_periksa (
                fs_kd_trs, fd_tgl_trs, fs_jam_trs, fs_kd_petugas, fs_kd_tipe_barang,
                fs_kd_reg, fs_kd_layanan, fs_kd_layanan_stok, fs_kd_petugas_medis, fs_kd_medis_resep,
                fn_tinggi_badan, fn_berat_badan, fn_lpb,
                fs_kd_urgenitas, CRTUSR,
                fn_iter_resep, fb_resep,
                TglRencanaPeriksa, fs_kd_resep_reff,
                fd_tgl_void, fs_jam_void, fs_kd_petugas_void)
            VALUES (
                @fs_kd_trs, @fd_tgl_trs, @fs_jam_trs, @fs_kd_petugas, @fs_kd_tipe_barang,
                @fs_kd_reg, @fs_kd_layanan, @fs_kd_layanan_stok, @fs_kd_petugas_medis, @fs_kd_medis_resep,
                @fn_tinggi_badan, @fn_berat_badan, @fn_lpb,
                @fs_kd_urgenitas, @CRTUSR,
                @fn_iter_resep, @fb_resep,
                @TglRencanaPeriksa, @fs_kd_resep_reff,
                @fd_tgl_void, @fs_jam_void, @fs_kd_petugas_void)
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@fs_kd_trs", model.ResepId, SqlDbType.VarChar);
        dp.AddParam("@fd_tgl_trs", model.TglJam.ToString(DateFormatEnum.YMD), SqlDbType.VarChar);
        dp.AddParam("@fs_jam_trs", model.TglJam.ToString(DateFormatEnum.HMS), SqlDbType.VarChar);
        dp.AddParam("@fs_kd_petugas", model.UserId, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_tipe_barang", model.TipeBarangId, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_reg", model.RegId, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_layanan", model.LayananId, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_layanan_stok", string.IsNullOrWhiteSpace(model.LayananStokId) ? model.LayananId : model.LayananStokId, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_petugas_medis", model.DokterId, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_medis_resep", model.DokterId, SqlDbType.VarChar);
        dp.AddParam("@fn_tinggi_badan", model.TinggiBadan, SqlDbType.Decimal);
        dp.AddParam("@fn_berat_badan", model.BeratBadan, SqlDbType.Decimal);
        dp.AddParam("@fn_lpb", model.Lpb, SqlDbType.Decimal);
        dp.AddParam("@fs_kd_urgenitas", model.UrgenitasId, SqlDbType.VarChar);
        dp.AddParam("@CRTUSR", ApiUser, SqlDbType.VarChar);
        dp.AddParam("@fn_iter_resep", model.Iter, SqlDbType.Decimal);
        dp.AddParam("@fb_resep", 1, SqlDbType.Bit);
        dp.AddParam("@TglRencanaPeriksa", model.TglRencanaPeriksa == default ? (model.TglJam != default ? model.TglJam.Date : DateTime.Today) : model.TglRencanaPeriksa, SqlDbType.DateTime);
        dp.AddParam("@fs_kd_resep_reff", string.IsNullOrWhiteSpace(model.ResepAsalReffId) ? string.Empty : model.ResepAsalReffId, SqlDbType.VarChar);
        dp.AddParam("@fd_tgl_void", string.IsNullOrWhiteSpace(model.TglVoid) ? "3000-01-01" : model.TglVoid, SqlDbType.VarChar);
        dp.AddParam("@fs_jam_void", string.IsNullOrWhiteSpace(model.JamVoid) ? "00:00:00" : model.JamVoid, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_petugas_void", string.IsNullOrWhiteSpace(model.UserVoidId) ? string.Empty : model.UserVoidId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);

        const string sql2 = """
            INSERT INTO ta_trs_kartu_periksa_resep (
                fs_kd_trs, fs_catatan_resep)
            VALUES (
                @fs_kd_trs, @fs_catatan_resep)
            """;

        var dp2 = new DynamicParameters();
        dp2.AddParam("@fs_kd_trs", model.ResepId, SqlDbType.VarChar);
        dp2.AddParam("@fs_catatan_resep", model.Description ?? string.Empty, SqlDbType.VarChar);
        conn.Execute(sql2, dp2);
    }

    public void Update(ResepDto model)
    {
        const string sql = """
            UPDATE ta_trs_kartu_periksa
            SET
                fd_tgl_trs = @fd_tgl_trs,
                fs_jam_trs = @fs_jam_trs,
                fs_kd_petugas = @fs_kd_petugas,
                fs_kd_tipe_barang = @fs_kd_tipe_barang,
                fs_kd_reg = @fs_kd_reg,
                fs_kd_layanan = @fs_kd_layanan,
                fs_kd_layanan_stok = @fs_kd_layanan_stok,
                fs_kd_petugas_medis = @fs_kd_petugas_medis,
                fs_kd_medis_resep = @fs_kd_medis_resep,
                fn_tinggi_badan = @fn_tinggi_badan,
                fn_berat_badan = @fn_berat_badan,
                fn_lpb = @fn_lpb,
                fs_kd_urgenitas = @fs_kd_urgenitas,
                UPDUSR = @UPDUSR,
                fn_iter_resep = @fn_iter_resep,
                fb_resep = @fb_resep,
                TglRencanaPeriksa = @TglRencanaPeriksa,
                fs_kd_resep_reff = @fs_kd_resep_reff,
                fd_tgl_void = @fd_tgl_void,
                fs_jam_void = @fs_jam_void,
                fs_kd_petugas_void = @fs_kd_petugas_void
            WHERE
                fs_kd_trs = @fs_kd_trs
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@fs_kd_trs", model.ResepId, SqlDbType.VarChar);
        dp.AddParam("@fd_tgl_trs", model.TglJam.ToString(DateFormatEnum.YMD), SqlDbType.VarChar);
        dp.AddParam("@fs_jam_trs", model.TglJam.ToString(DateFormatEnum.HMS), SqlDbType.VarChar);
        dp.AddParam("@fs_kd_petugas", model.UserId, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_tipe_barang", model.TipeBarangId, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_reg", model.RegId, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_layanan", model.LayananId, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_layanan_stok", string.IsNullOrWhiteSpace(model.LayananStokId) ? model.LayananId : model.LayananStokId, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_petugas_medis", model.DokterId, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_medis_resep", model.DokterId, SqlDbType.VarChar);
        dp.AddParam("@fn_tinggi_badan", model.TinggiBadan, SqlDbType.Decimal);
        dp.AddParam("@fn_berat_badan", model.BeratBadan, SqlDbType.Decimal);
        dp.AddParam("@fn_lpb", model.Lpb, SqlDbType.Decimal);
        dp.AddParam("@fs_kd_urgenitas", model.UrgenitasId, SqlDbType.VarChar);
        dp.AddParam("@UPDUSR", ApiUser, SqlDbType.VarChar);
        dp.AddParam("@fn_iter_resep", model.Iter, SqlDbType.Decimal);
        dp.AddParam("@fb_resep", 1, SqlDbType.Bit);
        dp.AddParam("@TglRencanaPeriksa", model.TglRencanaPeriksa == default ? (model.TglJam != default ? model.TglJam.Date : DateTime.Today) : model.TglRencanaPeriksa, SqlDbType.DateTime);
        dp.AddParam("@fs_kd_resep_reff", string.IsNullOrWhiteSpace(model.ResepAsalReffId) ? string.Empty : model.ResepAsalReffId, SqlDbType.VarChar);
        dp.AddParam("@fd_tgl_void", string.IsNullOrWhiteSpace(model.TglVoid) ? "3000-01-01" : model.TglVoid, SqlDbType.VarChar);
        dp.AddParam("@fs_jam_void", string.IsNullOrWhiteSpace(model.JamVoid) ? "00:00:00" : model.JamVoid, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_petugas_void", string.IsNullOrWhiteSpace(model.UserVoidId) ? string.Empty : model.UserVoidId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);

        const string sql2 = """
            IF EXISTS (SELECT 1 FROM ta_trs_kartu_periksa_resep WHERE fs_kd_trs = @fs_kd_trs)
                UPDATE ta_trs_kartu_periksa_resep
                SET fs_catatan_resep = @fs_catatan_resep
                WHERE fs_kd_trs = @fs_kd_trs
            ELSE
                INSERT INTO ta_trs_kartu_periksa_resep (fs_kd_trs, fs_catatan_resep)
                VALUES (@fs_kd_trs, @fs_catatan_resep)
            """;

        var dp2 = new DynamicParameters();
        dp2.AddParam("@fs_kd_trs", model.ResepId, SqlDbType.VarChar);
        dp2.AddParam("@fs_catatan_resep", model.Description ?? string.Empty, SqlDbType.VarChar);
        conn.Execute(sql2, dp2);
    }

    public void Delete(IResepKey key)
    {
        const string sqlSide = """
            DELETE FROM ta_trs_kartu_periksa_resep
            WHERE fs_kd_trs = @fs_kd_trs
            """;

        const string sql = """
            DELETE FROM ta_trs_kartu_periksa
            WHERE fs_kd_trs = @fs_kd_trs
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@fs_kd_trs", key.ResepId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sqlSide, dp);
        conn.Execute(sql, dp);
    }

    public ResepDto GetData(IResepKey key)
    {
        var sql = $"""
            {SelectClause()}
            WHERE
                aa.fs_kd_trs = @ResepId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ResepId", key.ResepId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.ReadSingle<ResepDto>(sql, dp);
    }

    public IEnumerable<ResepDto> ListData(IRegKey filter)
    {
        var sql = $"""
            {SelectClause()}
            WHERE
                aa.fs_kd_reg = @RegId
                AND aa.fb_resep = 1
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@RegId", filter.RegId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<ResepDto>(sql, dp) ?? [];
    }

    public bool HasBeenProcessed(string resepId)
    {
        const string sql = """
            SELECT CAST(
                CASE
                    WHEN EXISTS (
                        SELECT 1
                        FROM ta_trs_kartu_periksa
                        WHERE fs_kd_trs = @ResepId AND fn_status_dobill > 0
                    ) THEN 1
                    WHEN EXISTS (
                        SELECT 1
                        FROM tb_trs_dobill_umum
                        WHERE fs_kd_resep = @ResepId
                    ) THEN 1
                    ELSE 0
                END AS BIT)
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ResepId", resepId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.ExecuteScalar<bool>(sql, dp);
    }

    public void LockPrescription(string resepId)
    {
        const string sql = """
            UPDATE ta_trs_kartu_periksa
            SET fn_status_dobill = 1
            WHERE fs_kd_trs = @resepId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@resepId", resepId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    public IEnumerable<ResepDto> FindPotentialDuplicate(string pasienId, DateTime date, IEnumerable<string> brgIds)
    {
        var brgList = brgIds?.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList() ?? [];
        if (brgList.Count == 0 || string.IsNullOrWhiteSpace(pasienId))
            return [];

        var sql = $"""
            {SelectClause()}
            WHERE
                cc.fs_mr = @PasienId
                AND aa.fd_tgl_trs = @Date
                AND aa.fb_resep = 1
                AND (aa.fd_tgl_void = '3000-01-01' OR aa.fd_tgl_void = '' OR aa.fd_tgl_void IS NULL)
                AND EXISTS (
                    SELECT 1
                    FROM ta_trs_kartu_periksa3 d
                    WHERE d.fs_kd_trs = aa.fs_kd_trs
                      AND d.fs_kd_barang IN @BrgIds
                      AND d.fb_void = 0
                )
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<ResepDto>(sql, new
        {
            PasienId = pasienId,
            Date = date.ToString(DateFormatEnum.YMD),
            BrgIds = brgList
        });
    }

    IEnumerable<IResepKey> IResepCreateDal.FindPotentialDuplicate(string pasienId, DateTime date, IEnumerable<string> brgIds)
    {
        return FindPotentialDuplicate(pasienId, date, brgIds);
    }

    public IEnumerable<ResepDto> SearchActive(string query, string? dateYmd)
    {
        var trimmedQuery = query?.Trim() ?? string.Empty;
        var dateFilter = dateYmd?.Trim() ?? string.Empty;
        var likeQuery = $"%{trimmedQuery}%";

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));

        // 1. If query matches a queue ticket (e.g. "B002"), resolve RegId from BILRG_AptQueueEntry.
        // Skip queue lookup when input is already a Registration ("RG...") or Prescription ("KP...") identifier.
        string? resolvedRegIdFromQueue = null;
        var isExplicitIdPrefix = trimmedQuery.StartsWith("RG", StringComparison.OrdinalIgnoreCase)
            || trimmedQuery.StartsWith("KP", StringComparison.OrdinalIgnoreCase);

        if (!isExplicitIdPrefix && !string.IsNullOrWhiteSpace(trimmedQuery) && trimmedQuery.Length <= 10)
        {
            try
            {
                var dpQueue = new DynamicParameters();
                dpQueue.Add("@Label", trimmedQuery, DbType.AnsiString, size: 10);
                resolvedRegIdFromQueue = conn.ExecuteScalar<string>(
                    "SELECT TOP 1 RegId FROM BILRG_AptQueueEntry WHERE QueueLabel = @Label AND RegId IS NOT NULL AND RegId <> '' ORDER BY TakenAt DESC",
                    dpQueue);
            }
            catch
            {
                // Fallback gracefully if BILRG_AptQueueEntry is unavailable
                resolvedRegIdFromQueue = null;
            }
        }

        var targetRegId = !string.IsNullOrEmpty(resolvedRegIdFromQueue) ? resolvedRegIdFromQueue : trimmedQuery;

        // 2. Determine optimal query strategy based on identifier type
        string whereClause;
        var dp = new DynamicParameters();

        int? topLimit = null;
        if (!string.IsNullOrEmpty(resolvedRegIdFromQueue) || trimmedQuery.StartsWith("RG", StringComparison.OrdinalIgnoreCase))
        {
            // Direct indexed seek by registration ID (cross-date)
            whereClause = """
                aa.fb_resep = 1
                AND (aa.fd_tgl_void = '3000-01-01' OR aa.fd_tgl_void = '' OR aa.fd_tgl_void IS NULL)
                AND aa.fs_kd_reg = @TargetRegId
                """;
            dp.AddParam("@TargetRegId", targetRegId, SqlDbType.VarChar);
        }
        else if (trimmedQuery.StartsWith("KP", StringComparison.OrdinalIgnoreCase))
        {
            // Direct clustered index seek by prescription ID (cross-date)
            whereClause = """
                aa.fb_resep = 1
                AND (aa.fd_tgl_void = '3000-01-01' OR aa.fd_tgl_void = '' OR aa.fd_tgl_void IS NULL)
                AND aa.fs_kd_trs = @TargetResepId
                """;
            dp.AddParam("@TargetResepId", trimmedQuery, SqlDbType.VarChar);
        }
        else
        {
            topLimit = 100;
            // Date-bounded multi-parameter search (No RM, Patient Name, etc.)
            whereClause = """
                aa.fb_resep = 1
                AND (aa.fd_tgl_void = '3000-01-01' OR aa.fd_tgl_void = '' OR aa.fd_tgl_void IS NULL)
                AND (@Date = '' OR aa.fd_tgl_trs = @Date)
                AND (
                    @Query = ''
                    OR aa.fs_kd_trs LIKE @LikeQuery
                    OR aa.fs_kd_reg LIKE @LikeQuery
                    OR cc.fs_mr LIKE @LikeQuery
                    OR dd.fs_nm_pasien LIKE @LikeQuery
                )
                """;
            dp.AddParam("@Date", dateFilter, SqlDbType.VarChar);
            dp.AddParam("@Query", trimmedQuery, SqlDbType.VarChar);
            dp.AddParam("@LikeQuery", likeQuery, SqlDbType.VarChar);
        }

        var sql = $"""
            {SelectClause(topLimit)}
            WHERE
                {whereClause}
            ORDER BY aa.fd_tgl_trs DESC, aa.fs_jam_trs DESC
            """;

        return conn.Read<ResepDto>(sql, dp) ?? [];
    }

    private static string SelectClause(int? top = null) => $"""
        SELECT {(top.HasValue ? $"TOP ({top.Value})" : string.Empty)}
            aa.fs_kd_trs AS ResepId,
            ISNULL(TRY_CONVERT(DATETIME, aa.fd_tgl_trs + ' ' + aa.fs_jam_trs), ISNULL(TRY_CONVERT(DATETIME, aa.fd_tgl_trs), '1900-01-01')) AS TglJam,
            aa.fs_kd_reg AS RegId,
            aa.fs_kd_layanan AS LayananId,
            ISNULL(aa.fs_kd_layanan_stok, '') AS LayananStokId,
            aa.fs_kd_medis_resep AS DokterId,
            aa.fs_kd_urgenitas AS UrgenitasId,
            CAST(aa.fn_iter_resep AS INT) AS Iter,
            aa.fs_kd_petugas AS UserId,
            aa.fd_tgl_void AS TglVoid,
            aa.fs_jam_void AS JamVoid,
            aa.fs_kd_petugas_void AS UserVoidId,
            aa.fn_tinggi_badan AS TinggiBadan,
            aa.fn_berat_badan AS BeratBadan,
            aa.fn_lpb AS Lpb,
            aa.fs_kd_tipe_barang AS TipeBarangId,
            aa.TglRencanaPeriksa AS TglRencanaPeriksa,
            ISNULL(aa.fs_kd_resep_reff, '') AS ResepAsalReffId,
            ISNULL(bb.fs_catatan_resep, '') AS Description,
            ISNULL(cc.fs_mr, '') AS PasienId,
            ISNULL(dd.fs_nm_pasien, '') AS PasienName,
            ISNULL(ee.fs_nm_layanan, '') AS LayananName,
            ISNULL(stok.fs_nm_layanan, '') AS LayananStokName,
            ISNULL(ff.fs_nm_peg, '') AS DokterName,
            ISNULL(gg.UrgenitasName, '') AS UrgenitasName,
            ISNULL(hh.fs_nm_tipe_barang, '') AS TipeBarangName
        FROM
            ta_trs_kartu_periksa aa
            LEFT JOIN ta_trs_kartu_periksa_resep bb ON aa.fs_kd_trs = bb.fs_kd_trs
            LEFT JOIN ta_registrasi cc ON aa.fs_kd_reg = cc.fs_kd_reg
            LEFT JOIN tc_mr dd ON cc.fs_mr = dd.fs_mr
            LEFT JOIN ta_layanan ee ON aa.fs_kd_layanan = ee.fs_kd_layanan
            LEFT JOIN ta_layanan stok ON aa.fs_kd_layanan_stok = stok.fs_kd_layanan
            LEFT JOIN td_peg ff ON aa.fs_kd_medis_resep = ff.fs_kd_peg
            LEFT JOIN FARPU_Urgenitas gg ON aa.fs_kd_urgenitas = gg.UrgenitasId
            LEFT JOIN tb_tipe_barang hh ON aa.fs_kd_tipe_barang = hh.fs_kd_tipe_barang
        """;
}
