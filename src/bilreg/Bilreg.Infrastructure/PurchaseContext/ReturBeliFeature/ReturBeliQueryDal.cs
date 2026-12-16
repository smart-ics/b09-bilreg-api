using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.PurchaseContext.ReturBeliFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.PurchaseContext.ReturBeliFeature;

public class ReturBeliQueryDal : IReturBeliQueryDal
{
    private readonly DatabaseOptions _opt;

    public ReturBeliQueryDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public IEnumerable<ReturBeliStokKandidatDto> ListStokKandidat(
        string layananId,
        string? search = null,
        int limit = 100)
    {
        var effectiveLimit = limit <= 0 ? 100 : Math.Min(limit, 500);
        var searchParam = search?.Trim() ?? string.Empty;
        var searchPattern = $"%{searchParam}%";

        const string sql = """
            SELECT TOP (@Limit)
                aa.fs_kd_barang AS BrgId,
                ISNULL(bb.fs_nm_barang, '') AS BrgName,
                ISNULL(NULLIF(RTRIM(sat_kecil.fs_kd_satuan), ''), ISNULL(aa.fs_kd_satuan, '')) AS SatuanKecilId,
                ISNULL(sat_kecil.fs_nm_satuan, '') AS SatuanKecilName,
                ISNULL(sat_besar.fs_kd_satuan, '') AS SatuanBesarId,
                ISNULL(sat_besar.fs_nm_satuan, '') AS SatuanBesarName,
                CAST(ISNULL(sat_besar.fn_nilai, 1) AS INT) AS Konversi,
                ISNULL(aa.fs_kd_do, '') AS DoReffId,
                ISNULL(do.fs_kd_do_asli, '') AS SuratJalanNo,
                ISNULL(aa.fs_no_batch, '') AS NoBatch,
                CASE WHEN ISDATE(aa.fd_tgl_ed) = 1 THEN CONVERT(DATETIME, aa.fd_tgl_ed) ELSE '3000-01-01' END AS TglEd,
                aa.fn_qty AS QtySisa,
                aa.fn_hpp AS Hpp
            FROM tb_stok aa
            INNER JOIN tb_barang bb ON aa.fs_kd_barang = bb.fs_kd_barang
            LEFT JOIN TB_TRS_DO do ON aa.fs_kd_do = do.fs_kd_trs
            OUTER APPLY (
                SELECT TOP 1 bs.fs_kd_satuan, sat.fs_nm_satuan
                FROM tb_barang_satuan bs
                LEFT JOIN tb_satuan sat ON bs.fs_kd_satuan = sat.fs_kd_satuan
                WHERE bs.fs_kd_barang = aa.fs_kd_barang AND bs.fn_nilai = 1
            ) sat_kecil
            OUTER APPLY (
                SELECT TOP 1 bs.fs_kd_satuan, sat.fs_nm_satuan, bs.fn_nilai
                FROM tb_barang_satuan bs
                LEFT JOIN tb_satuan sat ON bs.fs_kd_satuan = sat.fs_kd_satuan
                WHERE bs.fs_kd_barang = aa.fs_kd_barang AND bs.fn_nilai > 1
                ORDER BY bs.fn_nilai DESC
            ) sat_besar
            WHERE aa.fs_kd_layanan = @LayananId
              AND aa.fn_qty > 0
              AND bb.fb_aktif = 1
              AND (
                  @Search = ''
                  OR aa.fs_kd_barang LIKE @SearchPattern
                  OR bb.fs_nm_barang LIKE @SearchPattern
                  OR aa.fs_no_batch LIKE @SearchPattern
                  OR aa.fs_kd_do LIKE @SearchPattern
              )
            ORDER BY bb.fs_nm_barang ASC, aa.fd_tgl_ed ASC, aa.fs_kd_do ASC
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@Limit", effectiveLimit, SqlDbType.Int);
        dp.AddParam("@LayananId", layananId?.Trim() ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@Search", searchParam, SqlDbType.VarChar);
        dp.AddParam("@SearchPattern", searchPattern, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<ReturBeliStokKandidatDto>(sql, dp) ?? Enumerable.Empty<ReturBeliStokKandidatDto>();
    }

    public IEnumerable<ReturBeliConfirmedDoItemDto> ListConfirmedDo(
        string? supplierId = null,
        string? layananId = null,
        string? search = null,
        string? tglAwal = null,
        string? tglAkhir = null,
        int limit = 50)
    {
        var effectiveLimit = limit <= 0 ? 50 : Math.Min(limit, 200);
        var supplierParam = supplierId?.Trim() ?? string.Empty;
        var layananParam = layananId?.Trim() ?? string.Empty;
        var searchParam = search?.Trim() ?? string.Empty;
        var searchPattern = $"%{searchParam}%";

        var today = DateTime.Today;
        var hasDateFilter = !string.IsNullOrWhiteSpace(tglAwal) || !string.IsNullOrWhiteSpace(tglAkhir);
        var effectiveTglAwal = !string.IsNullOrWhiteSpace(tglAwal)
            ? tglAwal.Trim()
            : today.AddDays(-90).ToString("yyyy-MM-dd");
        var effectiveTglAkhir = !string.IsNullOrWhiteSpace(tglAkhir)
            ? tglAkhir.Trim()
            : today.ToString("yyyy-MM-dd");

        const string sql = """
            SELECT TOP (@Limit)
                do.fs_kd_trs AS DoId,
                CASE WHEN ISDATE(do.fd_tgl_trs) = 1 THEN CONVERT(DATETIME, do.fd_tgl_trs + ' ' + ISNULL(do.fs_jam_trs, '00:00:00')) ELSE '3000-01-01' END AS DoDate,
                ISNULL(do.fs_kd_do_asli, '') AS SuratJalanNo,
                ISNULL(do.fs_kd_po, '') AS PoId,
                ISNULL(do.fs_kd_iii, '') AS SupplierId,
                ISNULL(sup.fs_nm_iii, '') AS SupplierName,
                ISNULL(do.fs_kd_layanan, '') AS LayananId,
                ISNULL(lay.fs_nm_layanan, '') AS LayananName,
                ISNULL(do.fs_keterangan, '') AS Keterangan,
                CAST(do2.fn_no_urut AS INT) AS NoUrut,
                do2.fs_kd_barang AS BrgId,
                ISNULL(brg.fs_nm_barang, '') AS BrgName,
                do2.fs_kd_satuan AS SatuanId,
                ISNULL(sat.fs_nm_satuan, '') AS SatuanName,
                ISNULL(NULLIF(RTRIM(sat_kecil.fs_kd_satuan), ''), do2.fs_kd_satuan) AS SatuanKecilId,
                ISNULL(sat_besar.fs_kd_satuan, '') AS SatuanBesarId,
                CAST(CASE WHEN do2.fn_konversi > 0 THEN do2.fn_konversi ELSE 1 END AS INT) AS Konversi,
                ISNULL(insp.QtyDiterima, do2.fn_qty) AS QtyDiterima,
                ISNULL(do2.fs_no_batch, '') AS NoBatch,
                CASE WHEN ISDATE(do2.fd_tgl_ed) = 1 THEN CONVERT(DATETIME, do2.fd_tgl_ed) ELSE '3000-01-01' END AS TglEd,
                do2.fn_harga AS Harga,
                do2.fn_diskon AS Diskon,
                CASE WHEN do2.fn_harga - do2.fn_diskon >= 0 THEN do2.fn_harga - do2.fn_diskon ELSE 0 END AS HargaNetto,
                CASE WHEN do2.fn_sub_total > 0 THEN (do2.fn_tax * 100.0 / do2.fn_sub_total) ELSE 0 END AS TaxPercentage
            FROM TB_TRS_DO do
            INNER JOIN TB_TRS_DO2 do2 ON do.fs_kd_trs = do2.fs_kd_trs
            INNER JOIN tb_barang brg ON do2.fs_kd_barang = brg.fs_kd_barang
            LEFT JOIN BILRG_DoInspeksi insp ON do2.fs_kd_trs = insp.DoId AND do2.fn_no_urut = insp.NoUrut
            LEFT JOIN t_iii sup ON do.fs_kd_iii = sup.fs_kd_iii
            LEFT JOIN ta_layanan lay ON do.fs_kd_layanan = lay.fs_kd_layanan
            LEFT JOIN tb_satuan sat ON do2.fs_kd_satuan = sat.fs_kd_satuan
            OUTER APPLY (
                SELECT TOP 1 bs.fs_kd_satuan
                FROM tb_barang_satuan bs
                WHERE bs.fs_kd_barang = do2.fs_kd_barang AND bs.fn_nilai = 1
            ) sat_kecil
            OUTER APPLY (
                SELECT TOP 1 bs.fs_kd_satuan
                FROM tb_barang_satuan bs
                WHERE bs.fs_kd_barang = do2.fs_kd_barang AND bs.fn_nilai > 1
                ORDER BY bs.fn_nilai DESC
            ) sat_besar
            WHERE do.fd_tgl_void = '3000-01-01'
              AND do2.fb_void = 0
              AND brg.fb_aktif = 1
              AND (insp.DoId IS NULL OR insp.[Status] = 'Confirmed')
              AND ISNULL(insp.QtyDiterima, do2.fn_qty) > 0
              AND (@SupplierId = '' OR do.fs_kd_iii = @SupplierId)
              AND (@LayananId = '' OR do.fs_kd_layanan = @LayananId)
              AND (
                  (@Search = '' OR @HasDateFilter = 1)
                  AND do.fd_tgl_trs >= @TglAwal AND do.fd_tgl_trs <= @TglAkhir
                  OR (@Search <> '' AND @HasDateFilter = 0)
              )
              AND (
                  @Search = ''
                  OR do.fs_kd_trs LIKE @SearchPattern
                  OR do.fs_kd_do_asli LIKE @SearchPattern
                  OR do.fs_kd_po LIKE @SearchPattern
                  OR brg.fs_nm_barang LIKE @SearchPattern
              )
            ORDER BY do.fd_tgl_trs DESC, do.fs_kd_trs DESC, do2.fn_no_urut ASC
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@Limit", effectiveLimit, SqlDbType.Int);
        dp.AddParam("@SupplierId", supplierParam, SqlDbType.VarChar);
        dp.AddParam("@LayananId", layananParam, SqlDbType.VarChar);
        dp.AddParam("@Search", searchParam, SqlDbType.VarChar);
        dp.AddParam("@SearchPattern", searchPattern, SqlDbType.VarChar);
        dp.AddParam("@HasDateFilter", hasDateFilter ? 1 : 0, SqlDbType.Int);
        dp.AddParam("@TglAwal", effectiveTglAwal, SqlDbType.VarChar);
        dp.AddParam("@TglAkhir", effectiveTglAkhir, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<ReturBeliConfirmedDoItemDto>(sql, dp) ?? Enumerable.Empty<ReturBeliConfirmedDoItemDto>();
    }

    public ReturBeliConfirmedDoReferenceDto? GetConfirmedDoReference(string doReffId)
    {
        var doReffParam = doReffId?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(doReffParam))
            return null;

        const string sql = """
            SELECT TOP (1)
                do.fs_kd_trs AS DoId,
                ISNULL(do.fs_kd_iii, '') AS SupplierId
            FROM TB_TRS_DO do
            WHERE do.fs_kd_trs = @DoReffId
              AND do.fd_tgl_void = '3000-01-01'
              AND (
                  NOT EXISTS (
                      SELECT 1
                      FROM BILRG_DoInspeksi insp
                      WHERE insp.DoId = do.fs_kd_trs
                  )
                  OR EXISTS (
                      SELECT 1
                      FROM BILRG_DoInspeksi insp
                      WHERE insp.DoId = do.fs_kd_trs
                        AND insp.[Status] = 'Confirmed'
                  )
              )
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@DoReffId", doReffParam, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QuerySingleOrDefault<ReturBeliConfirmedDoReferenceDto>(sql, dp);
    }
}
