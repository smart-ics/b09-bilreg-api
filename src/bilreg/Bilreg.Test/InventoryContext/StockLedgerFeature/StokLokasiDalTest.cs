using System.Data.SqlClient;
using Bilreg.Domain.InventoryContext.StockLedgerFeature;
using Bilreg.Infrastructure.InventoryContext.StockLedgerFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using FluentAssertions;
using Nuna.Lib.TransactionHelper;
using IMutasiStokLokasiDal = Bilreg.Application.InventoryContext.MutasiFeature.IStokLokasiDal;

namespace Bilreg.Test.InventoryContext.StockLedgerFeature;

[Collection(StockLedgerSqlCollection.Name)]
public class StokLokasiDalTest
{
    private readonly StokLokasiDal _sut = new(ConnStringHelper.GetTestEnv());
    private readonly StockBatchDal _batchDal = new(ConnStringHelper.GetTestEnv());

    private static readonly DateTime TglMasuk = new(2026, 3, 1, 10, 0, 0);
    private static readonly DateTime TglEd = new(2027, 6, 30);

    private void EnsureParentBatch(string batchId)
    {
        _batchDal.Insert(new StockBatchDto(
            batchId, "BRG0000000001", "DO00000001", 10, 100m, TglMasuk, "",
            0, "U001", TglMasuk, "U001", TglMasuk));
    }

    private static StokLokasiDto FakerDto(string lokasiId = "STLTEST00001", string batchId = "STBTEST00001") =>
        new(
            StokLokasiId: lokasiId,
            StokBatchId: batchId,
            BrgId: "BRG0000000001",
            BrgMasukReffId: "DO00000001",
            LayananId: "LY001",
            TglEd: TglEd,
            NoBatch: "NB-1",
            QtySisa: 10,
            Version: 0,
            TglMasuk: TglMasuk,
            CrtUser: "U001",
            CrtDate: TglMasuk,
            UpdUser: "U001",
            UpdDate: TglMasuk);

    [Fact]
    public void InsertGet_RoundTrip_PreservesDenormalizedTglMasuk()
    {
        StockLedgerV2SchemaFixture.EnsureSchema();
        using var trans = TransHelper.NewScope();

        EnsureParentBatch("STBTEST00001");
        var expected = FakerDto();
        _sut.Insert(expected);

        var actual = _sut.GetData(LocationStockBalanceModel.Key(expected.StokLokasiId));

        actual.Should().NotBeNull();
        actual.Should().BeEquivalentTo(expected);
        actual.TglMasuk.Should().Be(TglMasuk);
    }

    [Fact]
    public void UpdateToZero_RetainsDepletedRow()
    {
        StockLedgerV2SchemaFixture.EnsureSchema();
        using var trans = TransHelper.NewScope();

        EnsureParentBatch("STBTEST00001");
        var inserted = FakerDto();
        _sut.Insert(inserted);

        var depleted = inserted with { QtySisa = 0, Version = 1, UpdUser = "U002" };
        var affected = _sut.UpdateConditional(depleted, expectedVersion: 0);

        affected.Should().Be(1);
        var actual = _sut.GetData(LocationStockBalanceModel.Key(inserted.StokLokasiId));
        actual.Should().NotBeNull();
        actual.QtySisa.Should().Be(0);
        actual.Version.Should().Be(1);
        actual.TglMasuk.Should().Be(TglMasuk);
    }

    private static void InsertLegacyStok(
        string trsId,
        string brgId,
        string layananId,
        string batchNo,
        decimal qty,
        string tglEd = "2027-06-30")
    {
        const string sql = """
            INSERT INTO tb_stok(
                fs_kd_trs, fs_kd_barang, fs_kd_layanan,
                fs_kd_po, fs_kd_do, fd_tgl_ed, fs_no_batch,
                fn_qty, fn_qty_in, fn_hpp,
                fd_tgl_do, fs_jam_do,
                fs_kd_mutasi, fd_tgl_mutasi, fs_jam_mutasi,
                fs_kd_satuan)
            VALUES(
                @fs_kd_trs, @fs_kd_barang, @fs_kd_layanan,
                'PO01', 'DO01', @fd_tgl_ed, @fs_no_batch,
                @fn_qty, @fn_qty, 100,
                '2026-01-01', '08:00:00',
                'INIT', '2026-01-01', '08:00:00',
                'TAB')
            """;
        using var conn = new SqlConnection(ConnStringHelper.Get(ConnStringHelper.GetTestEnv().Value));
        conn.Open();
        conn.Execute(sql, new
        {
            fs_kd_trs = trsId,
            fs_kd_barang = brgId,
            fs_kd_layanan = layananId,
            fd_tgl_ed = tglEd,
            fs_no_batch = batchNo,
            fn_qty = qty
        });
    }

    [Fact]
    public void GetBatchAvailableQty_NamedBatchAndNonBatch_ShouldReturnTrimmedActiveQty()
    {
        using var trans = TransHelper.NewScope();

        var brgId = "TST_" + Guid.NewGuid().ToString("N")[..8];
        var layananId = "TS01";

        InsertLegacyStok($"TS{Guid.NewGuid():N}"[..10], brgId, layananId, "BATCH-A", 5m);
        InsertLegacyStok($"TS{Guid.NewGuid():N}"[..10], brgId, layananId, "BATCH-A  ", 3m);
        InsertLegacyStok($"TS{Guid.NewGuid():N}"[..10], brgId, layananId, " ", 7m);
        InsertLegacyStok($"TS{Guid.NewGuid():N}"[..10], brgId, layananId, "", 4m);
        InsertLegacyStok($"TS{Guid.NewGuid():N}"[..10], brgId, layananId, "BATCH-ZERO", 0m);

        IMutasiStokLokasiDal dal = _sut;

        dal.GetBatchAvailableQty(brgId, layananId, "BATCH-A").Should().Be(8m);
        dal.GetBatchAvailableQty(brgId, layananId, "  BATCH-A ").Should().Be(8m);
        dal.GetBatchAvailableQty(brgId, layananId, "").Should().Be(11m);
        dal.GetBatchAvailableQty(brgId, layananId, "   ").Should().Be(11m);
        dal.GetBatchAvailableQty(brgId, layananId, "BATCH-ZERO").Should().Be(0m);
        dal.GetBatchAvailableQty(brgId, layananId, "NON-EXISTENT").Should().Be(0m);
    }

    [Fact]
    public void ListStokLokasi_MultiRowNonBatchWithoutEdAndMissingBarangMaster_ShouldIncludeActiveStock()
    {
        using var trans = TransHelper.NewScope();

        var brgId = "TST_" + Guid.NewGuid().ToString("N")[..8];
        var layananId = "TS02";

        InsertLegacyStok($"TS{Guid.NewGuid():N}"[..10], brgId, layananId, "", 612m, "3000-01-01");
        InsertLegacyStok($"TS{Guid.NewGuid():N}"[..10], brgId, layananId, "", 1m, "3000-01-01");
        InsertLegacyStok($"TS{Guid.NewGuid():N}"[..10], brgId, layananId, "", 10m, "3000-01-01");
        InsertLegacyStok($"TS{Guid.NewGuid():N}"[..10], brgId, layananId, "", 1320m, "3000-01-01");

        IMutasiStokLokasiDal dal = _sut;

        var list = dal.ListStokLokasi(layananId).ToList();
        var item = list.Should().ContainSingle(x => x.BrgId == brgId).Subject;
        item.BrgName.Should().Be(brgId);
        item.TotalStok.Should().Be(1943m);
        item.Batches.Should().HaveCount(4);
        item.Batches.Should().AllSatisfy(b =>
        {
            b.NoBatch.Should().BeEmpty();
            b.TglEd.Should().Be(StockLedgerSentinel.EmptyDate);
        });
        item.Batches.Sum(b => b.QtySisa).Should().Be(1943m);
    }

    [Fact]
    public void GetBatchLotAvailableQty_MultiLotNonBatchAndNamedBatch_ShouldFilterByLotAndSentinel()
    {
        using var trans = TransHelper.NewScope();

        var brgId = "TST_" + Guid.NewGuid().ToString("N")[..8];
        var layananId = "TS03";

        InsertLegacyStok($"TS{Guid.NewGuid():N}"[..10], brgId, layananId, "", 5m, "3000-01-01");
        InsertLegacyStok($"TS{Guid.NewGuid():N}"[..10], brgId, layananId, " ", 3m, "");
        InsertLegacyStok($"TS{Guid.NewGuid():N}"[..10], brgId, layananId, "", 50m, "2029-04-01");
        InsertLegacyStok($"TS{Guid.NewGuid():N}"[..10], brgId, layananId, "", 20m, "2029-05-01");
        InsertLegacyStok($"TS{Guid.NewGuid():N}"[..10], brgId, layananId, "BATCH-A", 10m, "2027-06-30");
        InsertLegacyStok($"TS{Guid.NewGuid():N}"[..10], brgId, layananId, "BATCH-A", 2m, "3000-01-01");

        IMutasiStokLokasiDal dal = _sut;

        dal.GetBatchAvailableQty(brgId, layananId, "").Should().Be(78m);
        dal.GetBatchLotAvailableQty(brgId, layananId, "", "").Should().Be(8m);
        dal.GetBatchLotAvailableQty(brgId, layananId, "", "3000-01-01").Should().Be(8m);
        dal.GetBatchLotAvailableQty(brgId, layananId, "", "2029-04-01").Should().Be(50m);
        dal.GetBatchLotAvailableQty(brgId, layananId, "", "2029-05-01").Should().Be(20m);
        dal.GetBatchLotAvailableQty(brgId, layananId, "BATCH-A", "2027-06-30").Should().Be(10m);
        dal.GetBatchLotAvailableQty(brgId, layananId, "BATCH-A", "").Should().Be(2m);
        dal.GetBatchLotAvailableQty(brgId, layananId, "", "invalid-date").Should().Be(0m);
    }
}
