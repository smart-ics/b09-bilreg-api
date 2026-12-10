using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Domain.InventoryContext;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.InventoryContext.StockLedgerFeature;

/// <summary>
/// Scoped Item+DO reads of <c>tb_buku</c> / <c>tb_stok</c>. Does not reuse Layanan-scoped
/// <c>tb_buku_dal.ListData</c> (cross-DO unsafe for hydrate).
/// </summary>
public class LegacyStockReadPort : ILegacyStockReadPort
{
    private readonly DatabaseOptions _opt;

    public LegacyStockReadPort(IOptions<DatabaseOptions> opt) => _opt = opt.Value;

    public IReadOnlyList<LegacyStockJournalReadModel> ListJournals(string brgId, string brgMasukReffId)
    {
        const string sql = """
            SELECT
                aa.fs_kd_trs,
                aa.fs_kd_barang,
                aa.fs_kd_layanan,
                aa.fs_kd_po,
                aa.fs_kd_do,
                aa.fd_tgl_ed,
                aa.fs_no_batch,
                aa.fn_stok_in,
                aa.fn_stok_out,
                aa.fn_hpp,
                aa.fs_kd_mutasi,
                aa.fd_tgl_mutasi,
                aa.fs_jam_mutasi,
                aa.fd_tgl_jam_mutasi,
                aa.fs_kd_jenis_mutasi,
                aa.fs_kd_satuan
            FROM tb_buku aa
            WHERE
                aa.fs_kd_barang = @fs_kd_barang
                AND aa.fs_kd_do = @fs_kd_do
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@fs_kd_barang", brgId, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_do", brgMasukReffId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        var rows = conn.Read<LegacyBukuRow>(sql, dp) ?? [];
        // Order after MapJournal so sort keys match ComposeMutasiDateTime (null/empty jam → 00:00:00).
        return rows
            .Select(MapJournal)
            .OrderBy(x => x.TglMutasi)
            .ThenBy(x => x.LegacyBukuId, StringComparer.Ordinal)
            .ToList();
    }

    public IReadOnlyList<LegacyStockBalanceReadModel> ListBalances(string brgId, string brgMasukReffId)
    {
        const string sql = """
            SELECT
                aa.fs_kd_trs,
                aa.fs_kd_barang,
                aa.fs_kd_layanan,
                aa.fs_kd_po,
                aa.fs_kd_do,
                aa.fd_tgl_ed,
                aa.fs_no_batch,
                aa.fn_qty,
                aa.fn_hpp,
                aa.fd_tgl_do,
                aa.fs_jam_do,
                aa.fs_kd_satuan
            FROM tb_stok aa
            WHERE
                aa.fs_kd_barang = @fs_kd_barang
                AND aa.fs_kd_do = @fs_kd_do
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@fs_kd_barang", brgId, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_do", brgMasukReffId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        var rows = conn.Read<LegacyStokRow>(sql, dp) ?? [];
        return rows.Select(MapBalance).ToList();
    }

    public IReadOnlyList<string> ListActiveDoIdsAtLocation(string brgId, string layananId)
    {
        const string sql = """
            SELECT DISTINCT
                aa.fs_kd_do
            FROM tb_stok aa
            WHERE
                aa.fs_kd_barang = @fs_kd_barang
                AND aa.fs_kd_layanan = @fs_kd_layanan
                AND aa.fn_qty > 0
                AND LTRIM(RTRIM(aa.fs_kd_do)) <> ''
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@fs_kd_barang", brgId, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_layanan", layananId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        var rows = conn.Query<string>(sql, dp) ?? [];
        return rows
            .Select(x => x?.Trim() ?? string.Empty)
            .Where(x => x.Length > 0)
            .ToList();
    }

    public IReadOnlyList<LegacyStockBalanceReadModel> ListBalancesAtLocation(string brgId, string layananId)
    {
        const string sql = """
            SELECT
                aa.fs_kd_trs,
                aa.fs_kd_barang,
                aa.fs_kd_layanan,
                aa.fs_kd_po,
                aa.fs_kd_do,
                aa.fd_tgl_ed,
                aa.fs_no_batch,
                aa.fn_qty,
                aa.fn_hpp,
                aa.fd_tgl_do,
                aa.fs_jam_do,
                aa.fs_kd_satuan
            FROM tb_stok aa
            WHERE
                aa.fs_kd_barang = @fs_kd_barang
                AND aa.fs_kd_layanan = @fs_kd_layanan
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@fs_kd_barang", brgId, SqlDbType.VarChar);
        dp.AddParam("@fs_kd_layanan", layananId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        var rows = conn.Read<LegacyStokRow>(sql, dp) ?? [];
        return rows.Select(MapBalance).ToList();
    }

    public IReadOnlyList<LegacyStockJournalReadModel> ListJournalsBySource(
        string trsReffId,
        string? brgId = null,
        string? layananId = null,
        string? movementKindString = null)
    {
        var sql = """
            SELECT
                aa.fs_kd_trs,
                aa.fs_kd_barang,
                aa.fs_kd_layanan,
                aa.fs_kd_po,
                aa.fs_kd_do,
                aa.fd_tgl_ed,
                aa.fs_no_batch,
                aa.fn_stok_in,
                aa.fn_stok_out,
                aa.fn_hpp,
                aa.fs_kd_mutasi,
                aa.fd_tgl_mutasi,
                aa.fs_jam_mutasi,
                aa.fd_tgl_jam_mutasi,
                aa.fs_kd_jenis_mutasi,
                aa.fs_kd_satuan
            FROM tb_buku aa
            WHERE aa.fs_kd_mutasi = @fs_kd_mutasi
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@fs_kd_mutasi", trsReffId, SqlDbType.VarChar);

        if (!string.IsNullOrWhiteSpace(brgId))
        {
            sql += " AND aa.fs_kd_barang = @fs_kd_barang";
            dp.AddParam("@fs_kd_barang", brgId, SqlDbType.VarChar);
        }

        if (!string.IsNullOrWhiteSpace(layananId))
        {
            sql += " AND aa.fs_kd_layanan = @fs_kd_layanan";
            dp.AddParam("@fs_kd_layanan", layananId, SqlDbType.VarChar);
        }

        if (!string.IsNullOrWhiteSpace(movementKindString))
        {
            sql += " AND aa.fs_kd_jenis_mutasi = @fs_kd_jenis_mutasi";
            dp.AddParam("@fs_kd_jenis_mutasi", movementKindString, SqlDbType.VarChar);
        }

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        var rows = conn.Read<LegacyBukuRow>(sql, dp) ?? [];
        return rows
            .Select(MapJournal)
            .OrderBy(x => x.TglMutasi)
            .ThenBy(x => x.LegacyBukuId, StringComparer.Ordinal)
            .ToList();
    }

    public IReadOnlyList<LegacyLocationStockItemReadModel> ListLocationStockItems(string layananId)
    {
        const string sql = """
            SELECT
                aa.fs_kd_barang,
                ISNULL(bb.fs_nm_barang, aa.fs_kd_barang) AS fs_nm_barang,
                aa.fs_kd_satuan,
                ISNULL(dd.fs_nm_satuan, '') AS fs_nm_satuan,
                ISNULL(cc.fs_kd_grup_rek_dk, '') AS fs_kd_grup_rek_dk,
                aa.fs_no_batch,
                aa.fd_tgl_ed,
                aa.fn_qty,
                aa.fn_hpp
            FROM tb_stok aa
            LEFT JOIN tb_barang bb ON aa.fs_kd_barang = bb.fs_kd_barang
            LEFT JOIN tb_satuan dd ON aa.fs_kd_satuan = dd.fs_kd_satuan
            LEFT JOIN tb_grup_rek cc ON bb.fs_kd_grup_rek = cc.fs_kd_grup_rek
            WHERE
                aa.fs_kd_layanan = @LayananId
                AND aa.fn_qty > 0
            ORDER BY
                ISNULL(bb.fs_nm_barang, aa.fs_kd_barang) ASC,
                aa.fd_tgl_ed ASC,
                aa.fs_kd_trs ASC
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@LayananId", layananId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        var rows = conn.Read<LegacyLocationStockItemRow>(sql, dp) ?? [];
        return rows.Select(MapLocationStockItem).ToList();
    }

    public IReadOnlyList<LegacyCrossUnitStockSummaryReadModel> ListCrossUnitStockSummary(
        IReadOnlyList<string> brgIds,
        string? excludeLayananId = null)
    {
        var normalizedBrgIds = (brgIds ?? [])
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (normalizedBrgIds.Count == 0)
            return [];

        var normalizedExcludeLayananId = string.IsNullOrWhiteSpace(excludeLayananId)
            ? null
            : excludeLayananId.Trim();

        const string sql = """
            SELECT
                aa.fs_kd_layanan,
                ISNULL(ll.fs_nm_layanan, aa.fs_kd_layanan) AS fs_nm_layanan,
                aa.fs_kd_barang,
                ISNULL(bb.fs_nm_barang, aa.fs_kd_barang) AS fs_nm_barang,
                SUM(aa.fn_qty) AS fn_total_stok,
                MAX(aa.fs_kd_satuan) AS fs_kd_satuan,
                ISNULL(MAX(ss.fs_nm_satuan), '') AS fs_nm_satuan
            FROM tb_stok aa
            INNER JOIN ta_layanan ll ON aa.fs_kd_layanan = ll.fs_kd_layanan
            INNER JOIN tb_barang bb ON aa.fs_kd_barang = bb.fs_kd_barang
            LEFT JOIN tb_satuan ss ON aa.fs_kd_satuan = ss.fs_kd_satuan
            WHERE
                aa.fs_kd_barang IN @BrgIds
                AND aa.fn_qty > 0
                AND aa.fs_kd_layanan <> @TransitLayananId
                AND (@ExcludeLayananId IS NULL OR aa.fs_kd_layanan <> @ExcludeLayananId)
                AND ll.fb_aktif = 1
                AND bb.fb_aktif = 1
            GROUP BY
                aa.fs_kd_layanan,
                ll.fs_nm_layanan,
                aa.fs_kd_barang,
                bb.fs_nm_barang
            HAVING SUM(aa.fn_qty) > 0
            ORDER BY
                ISNULL(ll.fs_nm_layanan, aa.fs_kd_layanan) ASC,
                ISNULL(bb.fs_nm_barang, aa.fs_kd_barang) ASC
            """;

        var dp = new DynamicParameters();
        dp.Add("@BrgIds", normalizedBrgIds);
        dp.AddParam("@TransitLayananId", InventoryLocationIds.LogisticsTransitLayananId, SqlDbType.VarChar);
        dp.AddParam("@ExcludeLayananId", normalizedExcludeLayananId!, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        var rows = conn.Read<LegacyCrossUnitStockSummaryRow>(sql, dp) ?? [];
        return rows.Select(MapCrossUnitStockSummary).ToList();
    }

    private static LegacyStockJournalReadModel MapJournal(LegacyBukuRow row) =>
        new(
            LegacyBukuId: row.fs_kd_trs?.Trim() ?? string.Empty,
            BrgId: row.fs_kd_barang?.Trim() ?? string.Empty,
            BrgMasukReffId: row.fs_kd_do?.Trim() ?? string.Empty,
            LayananId: row.fs_kd_layanan?.Trim() ?? string.Empty,
            PoReffId: row.fs_kd_po?.Trim() ?? string.Empty,
            NoBatch: row.fs_no_batch?.Trim() ?? string.Empty,
            QtyIn: row.fn_stok_in,
            QtyOut: row.fn_stok_out,
            Hpp: row.fn_hpp,
            MovementKindString: row.fs_kd_jenis_mutasi?.Trim() ?? string.Empty,
            TrsReffId: string.IsNullOrWhiteSpace(row.fs_kd_mutasi) ? row.fs_kd_trs?.Trim() ?? string.Empty : row.fs_kd_mutasi.Trim(),
            TglMutasi: LegacyStockDateHelper.ComposeMutasiDateTime(row.fd_tgl_jam_mutasi, row.fd_tgl_mutasi, row.fs_jam_mutasi),
            TglEd: LegacyStockDateHelper.ParseLegacyDate(row.fd_tgl_ed),
            SatuanId: row.fs_kd_satuan?.Trim() ?? string.Empty);

    private static LegacyStockBalanceReadModel MapBalance(LegacyStokRow row) =>
        new(
            LegacyStokId: row.fs_kd_trs?.Trim() ?? string.Empty,
            BrgId: row.fs_kd_barang?.Trim() ?? string.Empty,
            BrgMasukReffId: row.fs_kd_do?.Trim() ?? string.Empty,
            LayananId: row.fs_kd_layanan?.Trim() ?? string.Empty,
            TglEd: LegacyStockDateHelper.ParseLegacyDate(row.fd_tgl_ed),
            NoBatch: row.fs_no_batch?.Trim() ?? string.Empty,
            QtySisa: row.fn_qty,
            Hpp: row.fn_hpp,
            TglMasuk: LegacyStockDateHelper.ComposeDateAndTime(row.fd_tgl_do, row.fs_jam_do),
            PoReffId: row.fs_kd_po?.Trim() ?? string.Empty,
            SatuanId: row.fs_kd_satuan?.Trim() ?? string.Empty);

    private static LegacyLocationStockItemReadModel MapLocationStockItem(LegacyLocationStockItemRow row) =>
        new(
            BrgId: row.fs_kd_barang?.Trim() ?? string.Empty,
            BrgName: row.fs_nm_barang?.Trim() ?? string.Empty,
            SatuanId: row.fs_kd_satuan?.Trim() ?? string.Empty,
            SatuanName: row.fs_nm_satuan?.Trim() ?? string.Empty,
            GroupRekDkId: row.fs_kd_grup_rek_dk?.Trim() ?? string.Empty,
            NoBatch: row.fs_no_batch?.Trim() ?? string.Empty,
            TglEd: LegacyStockDateHelper.ParseLegacyDate(row.fd_tgl_ed),
            QtySisa: row.fn_qty,
            Hpp: row.fn_hpp);

    private static LegacyCrossUnitStockSummaryReadModel MapCrossUnitStockSummary(LegacyCrossUnitStockSummaryRow row) =>
        new(
            LayananId: row.fs_kd_layanan?.Trim() ?? string.Empty,
            LayananName: row.fs_nm_layanan?.Trim() ?? string.Empty,
            BrgId: row.fs_kd_barang?.Trim() ?? string.Empty,
            BrgName: row.fs_nm_barang?.Trim() ?? string.Empty,
            TotalStok: row.fn_total_stok,
            SatuanId: row.fs_kd_satuan?.Trim() ?? string.Empty,
            SatuanName: row.fs_nm_satuan?.Trim() ?? string.Empty);

    // Test-facing wrappers (LegacyStockReadPortTest asserts these helpers).
    internal static DateTime ParseLegacyDate(string? value) => LegacyStockDateHelper.ParseLegacyDate(value);

    internal static DateTime ComposeMutasiDateTime(string? tglJam, string? tgl, string? jam) =>
        LegacyStockDateHelper.ComposeMutasiDateTime(tglJam, tgl, jam);

    internal static DateTime ComposeDateAndTime(string? tgl, string? jam) =>
        LegacyStockDateHelper.ComposeDateAndTime(tgl, jam);

    // ReSharper disable InconsistentNaming
    private sealed class LegacyBukuRow
    {
        public string? fs_kd_trs { get; init; }
        public string? fs_kd_barang { get; init; }
        public string? fs_kd_layanan { get; init; }
        public string? fs_kd_po { get; init; }
        public string? fs_kd_do { get; init; }
        public string? fd_tgl_ed { get; init; }
        public string? fs_no_batch { get; init; }
        public decimal fn_stok_in { get; init; }
        public decimal fn_stok_out { get; init; }
        public decimal fn_hpp { get; init; }
        public string? fs_kd_mutasi { get; init; }
        public string? fd_tgl_mutasi { get; init; }
        public string? fs_jam_mutasi { get; init; }
        public string? fd_tgl_jam_mutasi { get; init; }
        public string? fs_kd_jenis_mutasi { get; init; }
        public string? fs_kd_satuan { get; init; }
    }

    private sealed class LegacyStokRow
    {
        public string? fs_kd_trs { get; init; }
        public string? fs_kd_barang { get; init; }
        public string? fs_kd_layanan { get; init; }
        public string? fs_kd_po { get; init; }
        public string? fs_kd_do { get; init; }
        public string? fd_tgl_ed { get; init; }
        public string? fs_no_batch { get; init; }
        public decimal fn_qty { get; init; }
        public decimal fn_hpp { get; init; }
        public string? fd_tgl_do { get; init; }
        public string? fs_jam_do { get; init; }
        public string? fs_kd_satuan { get; init; }
    }

    private sealed class LegacyLocationStockItemRow
    {
        public string? fs_kd_barang { get; init; }
        public string? fs_nm_barang { get; init; }
        public string? fs_kd_satuan { get; init; }
        public string? fs_nm_satuan { get; init; }
        public string? fs_kd_grup_rek_dk { get; init; }
        public string? fs_no_batch { get; init; }
        public string? fd_tgl_ed { get; init; }
        public decimal fn_qty { get; init; }
        public decimal fn_hpp { get; init; }
    }

    private sealed class LegacyCrossUnitStockSummaryRow
    {
        public string? fs_kd_layanan { get; init; }
        public string? fs_nm_layanan { get; init; }
        public string? fs_kd_barang { get; init; }
        public string? fs_nm_barang { get; init; }
        public decimal fn_total_stok { get; init; }
        public string? fs_kd_satuan { get; init; }
        public string? fs_nm_satuan { get; init; }
    }
    // ReSharper restore InconsistentNaming
}
