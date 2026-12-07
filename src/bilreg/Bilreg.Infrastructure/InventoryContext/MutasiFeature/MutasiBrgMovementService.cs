using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using Ardalis.GuardClauses;
using Bilreg.Application.InventoryContext.MutasiFeature;
using Bilreg.Domain.InventoryContext;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using Dapper;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.InventoryContext.MutasiFeature;

public class MutasiBrgMovementService : IMutasiBrgMovementService
{
    public MutasiBrgMovementService()
    {
    }

    public void DeductStock(MutasiBrgModel mutasi, SqlConnection conn, SqlTransaction trans)
        => DeductStockCore(mutasi, conn, trans, strictLotMatch: true);

    public void DeductStockAutoFefo(MutasiBrgModel mutasi, SqlConnection conn, SqlTransaction trans)
        => DeductStockCore(mutasi, conn, trans, strictLotMatch: false);

    private static void DeductStockCore(
        MutasiBrgModel mutasi,
        SqlConnection conn,
        SqlTransaction trans,
        bool strictLotMatch)
    {
        Guard.Against.Null(mutasi, nameof(mutasi));
        Guard.Against.Null(conn, nameof(conn));
        Guard.Against.Null(trans, nameof(trans));

        if (mutasi.ListItem.Count == 0)
            return;

        var mutasiId = mutasi.MutasiBrgId;
        var layananId = mutasi.LayananAsal.LayananId;
        var transitLayananId = InventoryLocationIds.LogisticsTransitLayananId;
        var tglMutasi = mutasi.MutasiBrgDate.ToString("yyyy-MM-dd");
        var jamMutasi = mutasi.MutasiBrgDate.ToString("HH:mm:ss");
        var tglJamMutasi = mutasi.MutasiBrgDate.ToString("yyyy-MM-dd HH:mm:ss");

        foreach (var item in mutasi.ListItem)
        {
            var brgId = item.Brg.BrgId;
            var qtyNeeded = item.QtyKirim;
            if (qtyNeeded <= 0)
                continue;

            var batchFilter = item.BatchNo?.Trim() ?? string.Empty;
            List<StokRow> stockRows;
            string lotContext;

            if (strictLotMatch)
            {
                var (isNoEdTarget, targetExpiredDate) = ResolveStrictExpiredDateTarget(item.ExpiredDate, brgId);
                const string selectStrictStokSql = """
                    SELECT fs_kd_trs, fs_kd_barang, fs_kd_layanan,
                           fs_kd_po, fs_kd_do, fd_tgl_ed, fs_no_batch,
                           fn_qty, fn_qty_in, fn_hpp,
                           fd_tgl_do, fs_jam_do,
                           fs_kd_mutasi, fd_tgl_mutasi, fs_jam_mutasi,
                           fs_kd_satuan
                    FROM tb_stok
                    WHERE fs_kd_barang = @BrgId
                      AND fs_kd_layanan = @LayananId
                      AND fn_qty > 0
                      AND LTRIM(RTRIM(ISNULL(fs_no_batch, ''))) = @BatchFilter
                      AND (
                          (@IsNoEdTarget = 1 AND (LTRIM(RTRIM(ISNULL(fd_tgl_ed, ''))) = '' OR LTRIM(RTRIM(fd_tgl_ed)) = '3000-01-01'))
                          OR (@IsNoEdTarget = 0 AND LTRIM(RTRIM(ISNULL(fd_tgl_ed, ''))) = @TargetExpiredDate)
                      )
                    ORDER BY fs_kd_trs ASC
                    """;

                var selectStrictDp = new DynamicParameters();
                selectStrictDp.AddParam("@BrgId", SafeSubstring(brgId, 13), SqlDbType.VarChar);
                selectStrictDp.AddParam("@LayananId", SafeSubstring(layananId, 5), SqlDbType.VarChar);
                selectStrictDp.AddParam("@BatchFilter", SafeSubstring(batchFilter, 15), SqlDbType.VarChar);
                selectStrictDp.AddParam("@IsNoEdTarget", isNoEdTarget ? 1 : 0, SqlDbType.Int);
                selectStrictDp.AddParam("@TargetExpiredDate", SafeSubstring(targetExpiredDate, 10), SqlDbType.VarChar);

                stockRows = conn.Query<StokRow>(
                    selectStrictStokSql,
                    selectStrictDp,
                    transaction: trans
                ).ToList();

                var batchContext = string.IsNullOrEmpty(batchFilter)
                    ? "Non-Batch"
                    : $"Batch: '{batchFilter}'";
                var edContext = isNoEdTarget
                    ? "Tanpa ED"
                    : $"ED: '{targetExpiredDate}'";
                lotContext = $"({batchContext}) ({edContext})";
            }
            else
            {
                var preferredEd = ResolvePreferredExpiredDate(item.ExpiredDate);
                const string selectFefoStokSql = """
                    SELECT fs_kd_trs, fs_kd_barang, fs_kd_layanan,
                           fs_kd_po, fs_kd_do, fd_tgl_ed, fs_no_batch,
                           fn_qty, fn_qty_in, fn_hpp,
                           fd_tgl_do, fs_jam_do,
                           fs_kd_mutasi, fd_tgl_mutasi, fs_jam_mutasi,
                           fs_kd_satuan
                    FROM tb_stok
                    WHERE fs_kd_barang = @BrgId
                      AND fs_kd_layanan = @LayananId
                      AND fn_qty > 0
                      AND (@BatchFilter = '' OR LTRIM(RTRIM(ISNULL(fs_no_batch, ''))) = @BatchFilter)
                    ORDER BY
                        CASE WHEN @PreferredEd <> '' AND LTRIM(RTRIM(fd_tgl_ed)) = @PreferredEd THEN 0 ELSE 1 END ASC,
                        CASE WHEN @PreferredEd <> '' AND @BatchFilter = '' AND LTRIM(RTRIM(fd_tgl_ed)) = @PreferredEd AND LTRIM(RTRIM(ISNULL(fs_no_batch, ''))) = '' THEN 0 ELSE 1 END ASC,
                        CASE WHEN NULLIF(LTRIM(RTRIM(fd_tgl_ed)), '') IS NULL THEN '3000-01-01' ELSE LTRIM(RTRIM(fd_tgl_ed)) END ASC,
                        fs_kd_trs ASC
                    """;

                var selectFefoDp = new DynamicParameters();
                selectFefoDp.AddParam("@BrgId", SafeSubstring(brgId, 13), SqlDbType.VarChar);
                selectFefoDp.AddParam("@LayananId", SafeSubstring(layananId, 5), SqlDbType.VarChar);
                selectFefoDp.AddParam("@BatchFilter", SafeSubstring(batchFilter, 15), SqlDbType.VarChar);
                selectFefoDp.AddParam("@PreferredEd", SafeSubstring(preferredEd, 10), SqlDbType.VarChar);

                stockRows = conn.Query<StokRow>(
                    selectFefoStokSql,
                    selectFefoDp,
                    transaction: trans
                ).ToList();

                var batchContext = string.IsNullOrEmpty(batchFilter)
                    ? "Non-Batch"
                    : $"Batch: '{batchFilter}'";
                lotContext = $"({batchContext})";
            }

            var totalAvailable = stockRows.Sum(x => x.fn_qty);
            if (totalAvailable < qtyNeeded)
            {
                throw new InvalidOperationException(
                    $"Stok tidak mencukupi untuk barang '{brgId}' {lotContext} di unit '{layananId}'. Tersedia: {totalAvailable}, Dibutuhkan: {qtyNeeded}");
            }

            var remaining = qtyNeeded;
            foreach (var row in stockRows)
            {
                if (remaining <= 0)
                    break;

                var take = Math.Min(remaining, row.fn_qty);
                var newQty = row.fn_qty - take;

                // --- Leg 1 (Source Unit): Deduct tb_stok & insert MT_OUT into tb_buku ---
                const string updateStokSql = """
                    UPDATE tb_stok
                    SET fn_qty = @NewQty
                    WHERE fs_kd_trs = @TrsId
                    """;
                var updateStokDp = new DynamicParameters();
                updateStokDp.AddParam("@NewQty", newQty, SqlDbType.Decimal);
                updateStokDp.AddParam("@TrsId", SafeSubstring(row.fs_kd_trs, 10), SqlDbType.VarChar);
                conn.Execute(updateStokSql, updateStokDp, transaction: trans);

                const string insertBukuSql = """
                    INSERT INTO tb_buku(
                        fs_kd_trs, fs_kd_barang, fs_kd_layanan,
                        fs_kd_po, fs_kd_do, fd_tgl_ed, fs_no_batch,
                        fn_stok_in, fn_stok_out, fn_hpp,
                        fs_kd_mutasi, fd_tgl_jam_mutasi, fd_tgl_mutasi, fs_jam_mutasi,
                        fs_kd_jenis_mutasi, fs_kd_satuan)
                    VALUES(
                        @fs_kd_trs, @fs_kd_barang, @fs_kd_layanan,
                        @fs_kd_po, @fs_kd_do, @fd_tgl_ed, @fs_no_batch,
                        @fn_stok_in, @fn_stok_out, @fn_hpp,
                        @fs_kd_mutasi, @fd_tgl_jam_mutasi, @fd_tgl_mutasi, @fs_jam_mutasi,
                        @fs_kd_jenis_mutasi, @fs_kd_satuan)
                    """;

                var satuanId = SafeSubstring(string.IsNullOrWhiteSpace(row.fs_kd_satuan) ? item.Satuan.SatuanId : row.fs_kd_satuan, 3);
                var batchNo = SafeSubstring(row.fs_no_batch, 15);
                var expiredDate = SafeSubstring(string.IsNullOrWhiteSpace(row.fd_tgl_ed) ? "3000-01-01" : row.fd_tgl_ed, 10);
                var poNo = SafeSubstring(row.fs_kd_po, 10);
                var doNo = SafeSubstring(row.fs_kd_do, 10);

                var bukuId = MutasiLegacyIdGenerator.NextId("BK");
                var bukuDp = new DynamicParameters();
                bukuDp.AddParam("@fs_kd_trs", bukuId, SqlDbType.VarChar);
                bukuDp.AddParam("@fs_kd_barang", SafeSubstring(row.fs_kd_barang, 13), SqlDbType.VarChar);
                bukuDp.AddParam("@fs_kd_layanan", SafeSubstring(row.fs_kd_layanan, 5), SqlDbType.VarChar);
                bukuDp.AddParam("@fs_kd_po", poNo, SqlDbType.VarChar);
                bukuDp.AddParam("@fs_kd_do", doNo, SqlDbType.VarChar);
                bukuDp.AddParam("@fd_tgl_ed", expiredDate, SqlDbType.VarChar);
                bukuDp.AddParam("@fs_no_batch", batchNo, SqlDbType.VarChar);
                bukuDp.AddParam("@fn_stok_in", 0m, SqlDbType.Decimal);
                bukuDp.AddParam("@fn_stok_out", take, SqlDbType.Decimal);
                bukuDp.AddParam("@fn_hpp", row.fn_hpp, SqlDbType.Decimal);
                bukuDp.AddParam("@fs_kd_mutasi", mutasiId, SqlDbType.VarChar);
                bukuDp.AddParam("@fd_tgl_jam_mutasi", tglJamMutasi, SqlDbType.VarChar);
                bukuDp.AddParam("@fd_tgl_mutasi", tglMutasi, SqlDbType.VarChar);
                bukuDp.AddParam("@fs_jam_mutasi", jamMutasi, SqlDbType.VarChar);
                bukuDp.AddParam("@fs_kd_jenis_mutasi", "MT_OUT", SqlDbType.VarChar);
                bukuDp.AddParam("@fs_kd_satuan", satuanId, SqlDbType.VarChar);

                conn.Execute(insertBukuSql, bukuDp, transaction: trans);

                // --- Leg 2 (Transit Unit TRANS): Upsert tb_stok & insert MT_IN into tb_buku ---
                const string findTransitStokSql = """
                    SELECT TOP 1 fs_kd_trs, fs_kd_barang, fs_kd_layanan,
                           fs_kd_po, fs_kd_do, fd_tgl_ed, fs_no_batch,
                           fn_qty, fn_qty_in, fn_hpp,
                           fd_tgl_do, fs_jam_do,
                           fs_kd_mutasi, fd_tgl_mutasi, fs_jam_mutasi,
                           fs_kd_satuan
                    FROM tb_stok
                    WHERE fs_kd_layanan = @TransitLayananId
                      AND fs_kd_barang = @BrgId
                      AND fs_no_batch = @BatchNo
                      AND fd_tgl_ed = @ExpiredDate
                      AND fn_hpp = @Hpp
                      AND fs_kd_do = @DoNo
                      AND fs_kd_po = @PoNo
                    ORDER BY fs_kd_trs DESC
                    """;

                var findTransitStokDp = new DynamicParameters();
                findTransitStokDp.AddParam("@TransitLayananId", SafeSubstring(transitLayananId, 5), SqlDbType.VarChar);
                findTransitStokDp.AddParam("@BrgId", SafeSubstring(row.fs_kd_barang, 13), SqlDbType.VarChar);
                findTransitStokDp.AddParam("@BatchNo", batchNo, SqlDbType.VarChar);
                findTransitStokDp.AddParam("@ExpiredDate", expiredDate, SqlDbType.VarChar);
                findTransitStokDp.AddParam("@Hpp", row.fn_hpp, SqlDbType.Decimal);
                findTransitStokDp.AddParam("@DoNo", doNo, SqlDbType.VarChar);
                findTransitStokDp.AddParam("@PoNo", poNo, SqlDbType.VarChar);

                var existingTransitStok = conn.QueryFirstOrDefault<StokRow>(
                    findTransitStokSql,
                    findTransitStokDp,
                    transaction: trans
                );

                if (existingTransitStok is not null)
                {
                    const string updateTransitStokSql = """
                        UPDATE tb_stok
                        SET fn_qty = fn_qty + @Take
                        WHERE fs_kd_trs = @TrsId
                        """;
                    var updateTransitStokDp = new DynamicParameters();
                    updateTransitStokDp.AddParam("@Take", take, SqlDbType.Decimal);
                    updateTransitStokDp.AddParam("@TrsId", SafeSubstring(existingTransitStok.fs_kd_trs, 10), SqlDbType.VarChar);
                    conn.Execute(updateTransitStokSql, updateTransitStokDp, transaction: trans);
                }
                else
                {
                    var newTransitStokId = MutasiLegacyIdGenerator.NextId("ST");
                    const string insertTransitStokSql = """
                        INSERT INTO tb_stok(
                            fs_kd_trs, fs_kd_barang, fs_kd_layanan,
                            fs_kd_po, fs_kd_do, fd_tgl_ed, fs_no_batch,
                            fn_qty, fn_qty_in, fn_hpp,
                            fd_tgl_do, fs_jam_do,
                            fs_kd_mutasi, fd_tgl_mutasi, fs_jam_mutasi,
                            fs_kd_satuan)
                        VALUES(
                            @fs_kd_trs, @fs_kd_barang, @fs_kd_layanan,
                            @fs_kd_po, @fs_kd_do, @fd_tgl_ed, @fs_no_batch,
                            @fn_qty, @fn_qty_in, @fn_hpp,
                            @fd_tgl_do, @fs_jam_do,
                            @fs_kd_mutasi, @fd_tgl_mutasi, @fs_jam_mutasi,
                            @fs_kd_satuan)
                        """;

                    var transitStokDp = new DynamicParameters();
                    transitStokDp.AddParam("@fs_kd_trs", SafeSubstring(newTransitStokId, 10), SqlDbType.VarChar);
                    transitStokDp.AddParam("@fs_kd_barang", SafeSubstring(row.fs_kd_barang, 13), SqlDbType.VarChar);
                    transitStokDp.AddParam("@fs_kd_layanan", SafeSubstring(transitLayananId, 5), SqlDbType.VarChar);
                    transitStokDp.AddParam("@fs_kd_po", poNo, SqlDbType.VarChar);
                    transitStokDp.AddParam("@fs_kd_do", doNo, SqlDbType.VarChar);
                    transitStokDp.AddParam("@fd_tgl_ed", expiredDate, SqlDbType.VarChar);
                    transitStokDp.AddParam("@fs_no_batch", batchNo, SqlDbType.VarChar);
                    transitStokDp.AddParam("@fn_qty", take, SqlDbType.Decimal);
                    transitStokDp.AddParam("@fn_qty_in", take, SqlDbType.Decimal);
                    transitStokDp.AddParam("@fn_hpp", row.fn_hpp, SqlDbType.Decimal);
                    transitStokDp.AddParam("@fd_tgl_do", SafeSubstring(string.IsNullOrWhiteSpace(row.fd_tgl_do) ? tglMutasi : row.fd_tgl_do, 10), SqlDbType.VarChar);
                    transitStokDp.AddParam("@fs_jam_do", SafeSubstring(string.IsNullOrWhiteSpace(row.fs_jam_do) ? jamMutasi : row.fs_jam_do, 8), SqlDbType.VarChar);
                    transitStokDp.AddParam("@fs_kd_mutasi", mutasiId, SqlDbType.VarChar);
                    transitStokDp.AddParam("@fd_tgl_mutasi", tglMutasi, SqlDbType.VarChar);
                    transitStokDp.AddParam("@fs_jam_mutasi", jamMutasi, SqlDbType.VarChar);
                    transitStokDp.AddParam("@fs_kd_satuan", satuanId, SqlDbType.VarChar);

                    conn.Execute(insertTransitStokSql, transitStokDp, transaction: trans);
                }

                var transitBukuId = MutasiLegacyIdGenerator.NextId("BK");
                var transitBukuDp = new DynamicParameters();
                transitBukuDp.AddParam("@fs_kd_trs", transitBukuId, SqlDbType.VarChar);
                transitBukuDp.AddParam("@fs_kd_barang", SafeSubstring(row.fs_kd_barang, 13), SqlDbType.VarChar);
                transitBukuDp.AddParam("@fs_kd_layanan", SafeSubstring(transitLayananId, 5), SqlDbType.VarChar);
                transitBukuDp.AddParam("@fs_kd_po", poNo, SqlDbType.VarChar);
                transitBukuDp.AddParam("@fs_kd_do", doNo, SqlDbType.VarChar);
                transitBukuDp.AddParam("@fd_tgl_ed", expiredDate, SqlDbType.VarChar);
                transitBukuDp.AddParam("@fs_no_batch", batchNo, SqlDbType.VarChar);
                transitBukuDp.AddParam("@fn_stok_in", take, SqlDbType.Decimal);
                transitBukuDp.AddParam("@fn_stok_out", 0m, SqlDbType.Decimal);
                transitBukuDp.AddParam("@fn_hpp", row.fn_hpp, SqlDbType.Decimal);
                transitBukuDp.AddParam("@fs_kd_mutasi", mutasiId, SqlDbType.VarChar);
                transitBukuDp.AddParam("@fd_tgl_jam_mutasi", tglJamMutasi, SqlDbType.VarChar);
                transitBukuDp.AddParam("@fd_tgl_mutasi", tglMutasi, SqlDbType.VarChar);
                transitBukuDp.AddParam("@fs_jam_mutasi", jamMutasi, SqlDbType.VarChar);
                transitBukuDp.AddParam("@fs_kd_jenis_mutasi", "MT_IN", SqlDbType.VarChar);
                transitBukuDp.AddParam("@fs_kd_satuan", satuanId, SqlDbType.VarChar);

                conn.Execute(insertBukuSql, transitBukuDp, transaction: trans);

                remaining -= take;
            }
        }
    }

    public void RestoreStock(MutasiBrgModel mutasi, SqlConnection conn, SqlTransaction trans)
    {
        Guard.Against.Null(mutasi, nameof(mutasi));
        Guard.Against.Null(conn, nameof(conn));
        Guard.Against.Null(trans, nameof(trans));

        if (mutasi.ListItem.Count == 0)
            return;

        var mutasiId = mutasi.MutasiBrgId;
        var layananId = mutasi.LayananAsal.LayananId;
        var transitLayananId = InventoryLocationIds.LogisticsTransitLayananId;
        var now = DateTime.Now;
        var tglMutasi = now.ToString("yyyy-MM-dd");
        var jamMutasi = now.ToString("HH:mm:ss");
        var tglJamMutasi = now.ToString("yyyy-MM-dd HH:mm:ss");

        const string selectBukuOutSql = """
            SELECT fs_kd_trs, fs_kd_barang, fs_kd_layanan,
                   fs_kd_po, fs_kd_do, fd_tgl_ed, fs_no_batch,
                   fn_stok_out, fn_hpp, fs_kd_satuan
            FROM tb_buku
            WHERE fs_kd_mutasi = @MutasiId
              AND fs_kd_jenis_mutasi = 'MT_OUT'
              AND fs_kd_layanan = @LayananId
            """;

        var selectBukuOutDp = new DynamicParameters();
        selectBukuOutDp.AddParam("@MutasiId", SafeSubstring(mutasiId, 10), SqlDbType.VarChar);
        selectBukuOutDp.AddParam("@LayananId", SafeSubstring(layananId, 5), SqlDbType.VarChar);

        var ledgerOutList = conn.Query<BukuOutRow>(
            selectBukuOutSql,
            selectBukuOutDp,
            transaction: trans
        ).ToList();

        if (ledgerOutList.Count > 0)
        {
            foreach (var ledger in ledgerOutList)
            {
                var qtyToRestore = ledger.fn_stok_out;
                if (qtyToRestore <= 0) continue;

                // Leg 1 (Transit Unit TRANS): Deduct tb_stok & record MT_IN_V in tb_buku
                DeductTransitStock(conn, trans, transitLayananId, ledger.fs_kd_barang,
                    ledger.fs_no_batch, ledger.fd_tgl_ed, qtyToRestore, ledger.fn_hpp,
                    ledger.fs_kd_po, ledger.fs_kd_do, ledger.fs_kd_satuan,
                    mutasiId, tglMutasi, jamMutasi, tglJamMutasi);

                // Leg 2 (Source Unit): Restore tb_stok & record MT_OUT_V in tb_buku
                RestoreSourceStock(conn, trans, ledger.fs_kd_barang, layananId,
                    ledger.fs_no_batch, ledger.fd_tgl_ed, qtyToRestore, ledger.fn_hpp,
                    ledger.fs_kd_po, ledger.fs_kd_do, ledger.fs_kd_satuan,
                    mutasiId, tglMutasi, jamMutasi, tglJamMutasi);
            }
        }
        else
        {
            foreach (var item in mutasi.ListItem)
            {
                var brgId = item.Brg.BrgId;
                var qtyToRestore = item.QtyKirim;
                if (qtyToRestore <= 0) continue;

                var batchNo = item.BatchNo?.Trim() ?? string.Empty;
                var expiredDate = string.IsNullOrWhiteSpace(item.ExpiredDate) ? "3000-01-01" : item.ExpiredDate.Trim();

                // Leg 1 (Transit Unit TRANS): Deduct tb_stok & record MT_IN_V in tb_buku
                DeductTransitStock(conn, trans, transitLayananId, brgId,
                    batchNo, expiredDate, qtyToRestore, 0m,
                    string.Empty, string.Empty, item.Satuan?.SatuanId ?? string.Empty,
                    mutasiId, tglMutasi, jamMutasi, tglJamMutasi);

                // Leg 2 (Source Unit): Restore tb_stok & record MT_OUT_V in tb_buku
                RestoreSourceStock(conn, trans, brgId, layananId,
                    batchNo, expiredDate, qtyToRestore, 0m,
                    string.Empty, string.Empty, item.Satuan?.SatuanId ?? string.Empty,
                    mutasiId, tglMutasi, jamMutasi, tglJamMutasi);
            }
        }
    }

    private static void DeductTransitStock(
        SqlConnection conn,
        SqlTransaction trans,
        string transitLayananId,
        string brgId,
        string batchNo,
        string expiredDate,
        decimal qtyToRestore,
        decimal hpp,
        string po,
        string doNo,
        string satuanId,
        string mutasiId,
        string tglMutasi,
        string jamMutasi,
        string tglJamMutasi)
    {
        var (normalizedBatchNo, isNoEdTarget, targetExpiredDate) = ResolveRestoreLotFilter(batchNo, expiredDate);

        const string findTransitStokSql = """
            SELECT TOP 1 fs_kd_trs, fs_kd_barang, fs_kd_layanan,
                   fs_kd_po, fs_kd_do, fd_tgl_ed, fs_no_batch,
                   fn_qty, fn_qty_in, fn_hpp,
                   fd_tgl_do, fs_jam_do,
                   fs_kd_mutasi, fd_tgl_mutasi, fs_jam_mutasi,
                   fs_kd_satuan
            FROM tb_stok
            WHERE fs_kd_layanan = @TransitLayananId
              AND fs_kd_barang = @BrgId
              AND LTRIM(RTRIM(ISNULL(fs_no_batch, ''))) = @NormalizedBatchNo
              AND (
                  (@IsNoEdTarget = 1 AND (LTRIM(RTRIM(ISNULL(fd_tgl_ed, ''))) = '' OR LTRIM(RTRIM(fd_tgl_ed)) = '3000-01-01'))
                  OR (@IsNoEdTarget = 0 AND LTRIM(RTRIM(ISNULL(fd_tgl_ed, ''))) = @TargetExpiredDate)
              )
            ORDER BY fs_kd_trs DESC
            """;

        var findTransitStokDp = new DynamicParameters();
        findTransitStokDp.AddParam("@TransitLayananId", SafeSubstring(transitLayananId, 5), SqlDbType.VarChar);
        findTransitStokDp.AddParam("@BrgId", SafeSubstring(brgId, 13), SqlDbType.VarChar);
        findTransitStokDp.AddParam("@NormalizedBatchNo", SafeSubstring(normalizedBatchNo, 15), SqlDbType.VarChar);
        findTransitStokDp.AddParam("@IsNoEdTarget", isNoEdTarget ? 1 : 0, SqlDbType.Int);
        findTransitStokDp.AddParam("@TargetExpiredDate", SafeSubstring(targetExpiredDate, 10), SqlDbType.VarChar);

        var existingTransitStok = conn.QueryFirstOrDefault<StokRow>(
            findTransitStokSql,
            findTransitStokDp,
            transaction: trans
        );

        if (existingTransitStok is not null)
        {
            const string updateTransitStokSql = """
                UPDATE tb_stok
                SET fn_qty = fn_qty - @Qty
                WHERE fs_kd_trs = @TrsId
                """;
            var updateTransitStokDp = new DynamicParameters();
            updateTransitStokDp.AddParam("@Qty", qtyToRestore, SqlDbType.Decimal);
            updateTransitStokDp.AddParam("@TrsId", SafeSubstring(existingTransitStok.fs_kd_trs, 10), SqlDbType.VarChar);
            conn.Execute(updateTransitStokSql, updateTransitStokDp, transaction: trans);

            if (string.IsNullOrWhiteSpace(po)) po = existingTransitStok.fs_kd_po;
            if (string.IsNullOrWhiteSpace(doNo)) doNo = existingTransitStok.fs_kd_do;
            if (string.IsNullOrWhiteSpace(expiredDate)) expiredDate = existingTransitStok.fd_tgl_ed;
            if (string.IsNullOrWhiteSpace(batchNo)) batchNo = existingTransitStok.fs_no_batch;
            if (hpp <= 0) hpp = existingTransitStok.fn_hpp;
            if (string.IsNullOrWhiteSpace(satuanId)) satuanId = existingTransitStok.fs_kd_satuan;
        }

        var bukuRevId = MutasiLegacyIdGenerator.NextId("BK");
        const string insertBukuRevSql = """
            INSERT INTO tb_buku(
                fs_kd_trs, fs_kd_barang, fs_kd_layanan,
                fs_kd_po, fs_kd_do, fd_tgl_ed, fs_no_batch,
                fn_stok_in, fn_stok_out, fn_hpp,
                fs_kd_mutasi, fd_tgl_jam_mutasi, fd_tgl_mutasi, fs_jam_mutasi,
                fs_kd_jenis_mutasi, fs_kd_satuan)
            VALUES(
                @fs_kd_trs, @fs_kd_barang, @fs_kd_layanan,
                @fs_kd_po, @fs_kd_do, @fd_tgl_ed, @fs_no_batch,
                @fn_stok_in, @fn_stok_out, @fn_hpp,
                @fs_kd_mutasi, @fd_tgl_jam_mutasi, @fd_tgl_mutasi, @fs_jam_mutasi,
                @fs_kd_jenis_mutasi, @fs_kd_satuan)
            """;

        var revDp = new DynamicParameters();
        revDp.AddParam("@fs_kd_trs", bukuRevId, SqlDbType.VarChar);
        revDp.AddParam("@fs_kd_barang", SafeSubstring(brgId, 13), SqlDbType.VarChar);
        revDp.AddParam("@fs_kd_layanan", SafeSubstring(transitLayananId, 5), SqlDbType.VarChar);
        revDp.AddParam("@fs_kd_po", SafeSubstring(po, 10), SqlDbType.VarChar);
        revDp.AddParam("@fs_kd_do", SafeSubstring(doNo, 10), SqlDbType.VarChar);
        revDp.AddParam("@fd_tgl_ed", SafeSubstring(string.IsNullOrWhiteSpace(expiredDate) ? "3000-01-01" : expiredDate, 10), SqlDbType.VarChar);
        revDp.AddParam("@fs_no_batch", SafeSubstring(batchNo, 15), SqlDbType.VarChar);
        revDp.AddParam("@fn_stok_in", 0m, SqlDbType.Decimal);
        revDp.AddParam("@fn_stok_out", qtyToRestore, SqlDbType.Decimal);
        revDp.AddParam("@fn_hpp", hpp, SqlDbType.Decimal);
        revDp.AddParam("@fs_kd_mutasi", mutasiId, SqlDbType.VarChar);
        revDp.AddParam("@fd_tgl_jam_mutasi", tglJamMutasi, SqlDbType.VarChar);
        revDp.AddParam("@fd_tgl_mutasi", tglMutasi, SqlDbType.VarChar);
        revDp.AddParam("@fs_jam_mutasi", jamMutasi, SqlDbType.VarChar);
        revDp.AddParam("@fs_kd_jenis_mutasi", "MT_IN_V", SqlDbType.VarChar);
        revDp.AddParam("@fs_kd_satuan", SafeSubstring(satuanId, 3), SqlDbType.VarChar);

        conn.Execute(insertBukuRevSql, revDp, transaction: trans);
    }

    private static void RestoreSourceStock(
        SqlConnection conn,
        SqlTransaction trans,
        string brgId,
        string layananId,
        string batchNo,
        string expiredDate,
        decimal qtyToRestore,
        decimal hpp,
        string po,
        string doNo,
        string satuanId,
        string mutasiId,
        string tglMutasi,
        string jamMutasi,
        string tglJamMutasi)
    {
        var (normalizedBatchNo, isNoEdTarget, targetExpiredDate) = ResolveRestoreLotFilter(batchNo, expiredDate);

        const string findStokSql = """
            SELECT TOP 1 fs_kd_trs, fs_kd_barang, fs_kd_layanan,
                   fs_kd_po, fs_kd_do, fd_tgl_ed, fs_no_batch,
                   fn_qty, fn_qty_in, fn_hpp,
                   fd_tgl_do, fs_jam_do,
                   fs_kd_mutasi, fd_tgl_mutasi, fs_jam_mutasi,
                   fs_kd_satuan
            FROM tb_stok
            WHERE fs_kd_barang = @BrgId
              AND fs_kd_layanan = @LayananId
              AND LTRIM(RTRIM(ISNULL(fs_no_batch, ''))) = @NormalizedBatchNo
              AND (
                  (@IsNoEdTarget = 1 AND (LTRIM(RTRIM(ISNULL(fd_tgl_ed, ''))) = '' OR LTRIM(RTRIM(fd_tgl_ed)) = '3000-01-01'))
                  OR (@IsNoEdTarget = 0 AND LTRIM(RTRIM(ISNULL(fd_tgl_ed, ''))) = @TargetExpiredDate)
              )
            ORDER BY fs_kd_trs DESC
            """;

        var findStokDp = new DynamicParameters();
        findStokDp.AddParam("@BrgId", SafeSubstring(brgId, 13), SqlDbType.VarChar);
        findStokDp.AddParam("@LayananId", SafeSubstring(layananId, 5), SqlDbType.VarChar);
        findStokDp.AddParam("@NormalizedBatchNo", SafeSubstring(normalizedBatchNo, 15), SqlDbType.VarChar);
        findStokDp.AddParam("@IsNoEdTarget", isNoEdTarget ? 1 : 0, SqlDbType.Int);
        findStokDp.AddParam("@TargetExpiredDate", SafeSubstring(targetExpiredDate, 10), SqlDbType.VarChar);

        var existingStok = conn.QueryFirstOrDefault<StokRow>(
            findStokSql,
            findStokDp,
            transaction: trans
        );

        if (existingStok is not null)
        {
            const string updateStokSql = """
                UPDATE tb_stok
                SET fn_qty = fn_qty + @Qty
                WHERE fs_kd_trs = @TrsId
                """;
            var updateStokDp = new DynamicParameters();
            updateStokDp.AddParam("@Qty", qtyToRestore, SqlDbType.Decimal);
            updateStokDp.AddParam("@TrsId", SafeSubstring(existingStok.fs_kd_trs, 10), SqlDbType.VarChar);
            conn.Execute(updateStokSql, updateStokDp, transaction: trans);

            if (string.IsNullOrWhiteSpace(po)) po = existingStok.fs_kd_po;
            if (string.IsNullOrWhiteSpace(doNo)) doNo = existingStok.fs_kd_do;
            if (string.IsNullOrWhiteSpace(expiredDate)) expiredDate = existingStok.fd_tgl_ed;
            if (string.IsNullOrWhiteSpace(batchNo)) batchNo = existingStok.fs_no_batch;
            if (hpp <= 0) hpp = existingStok.fn_hpp;
            if (string.IsNullOrWhiteSpace(satuanId)) satuanId = existingStok.fs_kd_satuan;
        }
        else
        {
            var newStokId = MutasiLegacyIdGenerator.NextId("ST");
            const string insertStokSql = """
                INSERT INTO tb_stok(
                    fs_kd_trs, fs_kd_barang, fs_kd_layanan,
                    fs_kd_po, fs_kd_do, fd_tgl_ed, fs_no_batch,
                    fn_qty, fn_qty_in, fn_hpp,
                    fd_tgl_do, fs_jam_do,
                    fs_kd_mutasi, fd_tgl_mutasi, fs_jam_mutasi,
                    fs_kd_satuan)
                VALUES(
                    @fs_kd_trs, @fs_kd_barang, @fs_kd_layanan,
                    @fs_kd_po, @fs_kd_do, @fd_tgl_ed, @fs_no_batch,
                    @fn_qty, @fn_qty_in, @fn_hpp,
                    @fd_tgl_do, @fs_jam_do,
                    @fs_kd_mutasi, @fd_tgl_mutasi, @fs_jam_mutasi,
                    @fs_kd_satuan)
                """;

            var stokDp = new DynamicParameters();
            stokDp.AddParam("@fs_kd_trs", SafeSubstring(newStokId, 10), SqlDbType.VarChar);
            stokDp.AddParam("@fs_kd_barang", SafeSubstring(brgId, 13), SqlDbType.VarChar);
            stokDp.AddParam("@fs_kd_layanan", SafeSubstring(layananId, 5), SqlDbType.VarChar);
            stokDp.AddParam("@fs_kd_po", SafeSubstring(po, 10), SqlDbType.VarChar);
            stokDp.AddParam("@fs_kd_do", SafeSubstring(doNo, 10), SqlDbType.VarChar);
            stokDp.AddParam("@fd_tgl_ed", SafeSubstring(string.IsNullOrWhiteSpace(expiredDate) ? "3000-01-01" : expiredDate, 10), SqlDbType.VarChar);
            stokDp.AddParam("@fs_no_batch", SafeSubstring(batchNo, 15), SqlDbType.VarChar);
            stokDp.AddParam("@fn_qty", qtyToRestore, SqlDbType.Decimal);
            stokDp.AddParam("@fn_qty_in", qtyToRestore, SqlDbType.Decimal);
            stokDp.AddParam("@fn_hpp", hpp, SqlDbType.Decimal);
            stokDp.AddParam("@fd_tgl_do", tglMutasi, SqlDbType.VarChar);
            stokDp.AddParam("@fs_jam_do", jamMutasi, SqlDbType.VarChar);
            stokDp.AddParam("@fs_kd_mutasi", mutasiId, SqlDbType.VarChar);
            stokDp.AddParam("@fd_tgl_mutasi", tglMutasi, SqlDbType.VarChar);
            stokDp.AddParam("@fs_jam_mutasi", jamMutasi, SqlDbType.VarChar);
            stokDp.AddParam("@fs_kd_satuan", SafeSubstring(satuanId, 3), SqlDbType.VarChar);

            conn.Execute(insertStokSql, stokDp, transaction: trans);
        }

        var bukuRevId = MutasiLegacyIdGenerator.NextId("BK");
        const string insertBukuRevSql = """
            INSERT INTO tb_buku(
                fs_kd_trs, fs_kd_barang, fs_kd_layanan,
                fs_kd_po, fs_kd_do, fd_tgl_ed, fs_no_batch,
                fn_stok_in, fn_stok_out, fn_hpp,
                fs_kd_mutasi, fd_tgl_jam_mutasi, fd_tgl_mutasi, fs_jam_mutasi,
                fs_kd_jenis_mutasi, fs_kd_satuan)
            VALUES(
                @fs_kd_trs, @fs_kd_barang, @fs_kd_layanan,
                @fs_kd_po, @fs_kd_do, @fd_tgl_ed, @fs_no_batch,
                @fn_stok_in, @fn_stok_out, @fn_hpp,
                @fs_kd_mutasi, @fd_tgl_jam_mutasi, @fd_tgl_mutasi, @fs_jam_mutasi,
                @fs_kd_jenis_mutasi, @fs_kd_satuan)
            """;

        var revDp = new DynamicParameters();
        revDp.AddParam("@fs_kd_trs", bukuRevId, SqlDbType.VarChar);
        revDp.AddParam("@fs_kd_barang", SafeSubstring(brgId, 13), SqlDbType.VarChar);
        revDp.AddParam("@fs_kd_layanan", SafeSubstring(layananId, 5), SqlDbType.VarChar);
        revDp.AddParam("@fs_kd_po", SafeSubstring(po, 10), SqlDbType.VarChar);
        revDp.AddParam("@fs_kd_do", SafeSubstring(doNo, 10), SqlDbType.VarChar);
        revDp.AddParam("@fd_tgl_ed", SafeSubstring(string.IsNullOrWhiteSpace(expiredDate) ? "3000-01-01" : expiredDate, 10), SqlDbType.VarChar);
        revDp.AddParam("@fs_no_batch", SafeSubstring(batchNo, 15), SqlDbType.VarChar);
        revDp.AddParam("@fn_stok_in", qtyToRestore, SqlDbType.Decimal);
        revDp.AddParam("@fn_stok_out", 0m, SqlDbType.Decimal);
        revDp.AddParam("@fn_hpp", hpp, SqlDbType.Decimal);
        revDp.AddParam("@fs_kd_mutasi", mutasiId, SqlDbType.VarChar);
        revDp.AddParam("@fd_tgl_jam_mutasi", tglJamMutasi, SqlDbType.VarChar);
        revDp.AddParam("@fd_tgl_mutasi", tglMutasi, SqlDbType.VarChar);
        revDp.AddParam("@fs_jam_mutasi", jamMutasi, SqlDbType.VarChar);
        revDp.AddParam("@fs_kd_jenis_mutasi", "MT_OUT_V", SqlDbType.VarChar);
        revDp.AddParam("@fs_kd_satuan", SafeSubstring(satuanId, 3), SqlDbType.VarChar);

        conn.Execute(insertBukuRevSql, revDp, transaction: trans);
    }

    private static (bool IsNoEdTarget, string TargetExpiredDate) ResolveStrictExpiredDateTarget(
        string? expiredDate,
        string brgId)
    {
        if (string.IsNullOrWhiteSpace(expiredDate))
            return (true, "3000-01-01");

        var trimmed = expiredDate.Trim();
        if (string.Equals(trimmed, "3000-01-01", StringComparison.Ordinal))
            return (true, "3000-01-01");

        if (!DateTime.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            throw new InvalidOperationException(
                $"Tanggal kedaluwarsa '{trimmed}' tidak valid untuk barang '{brgId}'.");

        var normalized = parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return string.Equals(normalized, "3000-01-01", StringComparison.Ordinal)
            ? (true, "3000-01-01")
            : (false, normalized);
    }

    private static (string NormalizedBatchNo, bool IsNoEdTarget, string TargetExpiredDate) ResolveRestoreLotFilter(
        string? batchNo,
        string? expiredDate)
    {
        var normalizedBatchNo = batchNo?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(expiredDate))
            return (normalizedBatchNo, true, "3000-01-01");

        var trimmedEd = expiredDate.Trim();
        if (string.Equals(trimmedEd, "3000-01-01", StringComparison.Ordinal))
            return (normalizedBatchNo, true, "3000-01-01");

        if (DateTime.TryParse(trimmedEd, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            var normalizedEd = parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            return string.Equals(normalizedEd, "3000-01-01", StringComparison.Ordinal)
                ? (normalizedBatchNo, true, "3000-01-01")
                : (normalizedBatchNo, false, normalizedEd);
        }

        return (normalizedBatchNo, false, trimmedEd);
    }

    private static string ResolvePreferredExpiredDate(string? expiredDate)
    {
        if (string.IsNullOrWhiteSpace(expiredDate))
            return string.Empty;

        var trimmed = expiredDate.Trim();
        if (!DateTime.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return string.Empty;

        var normalized = parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return string.Equals(normalized, "3000-01-01", StringComparison.Ordinal)
            ? string.Empty
            : normalized;
    }

    private static string SafeSubstring(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var trimmed = value.Trim();
        return trimmed.Length > maxLength ? trimmed[..maxLength] : trimmed;
    }

    private sealed record StokRow(
        string fs_kd_trs,
        string fs_kd_barang,
        string fs_kd_layanan,
        string fs_kd_po,
        string fs_kd_do,
        string fd_tgl_ed,
        string fs_no_batch,
        decimal fn_qty,
        decimal fn_qty_in,
        decimal fn_hpp,
        string fd_tgl_do,
        string fs_jam_do,
        string fs_kd_mutasi,
        string fd_tgl_mutasi,
        string fs_jam_mutasi,
        string fs_kd_satuan);

    private sealed record BukuOutRow(
        string fs_kd_trs,
        string fs_kd_barang,
        string fs_kd_layanan,
        string fs_kd_po,
        string fs_kd_do,
        string fd_tgl_ed,
        string fs_no_batch,
        decimal fn_stok_out,
        decimal fn_hpp,
        string fs_kd_satuan);
}
