using Bilreg.Application.InventoryContext.StockLedgerFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Application.InventoryContext.StockLedgerFeature.UseCases;
using FluentAssertions;
using Moq;

namespace Bilreg.Test.InventoryContext.StockLedgerFeature;

public class PostPurchaseReturnVoidConsequenceHandlerTest
{
    private readonly Mock<ILegacyStockReadPort> _legacyRead = new();
    private readonly Mock<IStockConsequenceUnitOfWork> _uow = new();

    private PostPurchaseReturnVoidConsequenceHandler CreateHandler() =>
        new(_legacyRead.Object, _uow.Object);

    [Fact]
    public async Task UT1_GivenOriginalTrsReffIdOver10Chars_WhenHandle_ThenThrowsArgumentException()
    {
        var cmd = new PostPurchaseReturnVoidConsequenceCommand(
            "RB123456789", DateTime.Today, "USR-01");

        var act = () => CreateHandler().Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task UT2_GivenVoidTrsReffIdOver10Chars_WhenHandle_ThenThrowsArgumentException()
    {
        var cmd = new PostPurchaseReturnVoidConsequenceCommand(
            "RB0000001A", DateTime.Today, "USR-01", VoidTrsReffId: "RV123456789");

        var act = () => CreateHandler().Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task UT3_GivenSameRefOriginalRbRows_WhenHandle_ThenCommitsReverseBukuRbVAndRestoreStok()
    {
        var ed = new DateTime(2026, 8, 1);
        var origDate = new DateTime(2026, 4, 1);
        var voidDate = new DateTime(2026, 4, 2);

        _legacyRead
            .Setup(x => x.ListJournalsBySource("RB0000001A", null, null, null))
            .Returns([
                new LegacyStockJournalReadModel("BK-1", "BRG-01", "DO-01", "LYN-01", "PO-01", "B1", 0m, 3m, 120m, "RB", "RB0000001A", origDate, ed, "TAB")
            ]);

        StockConsequenceDraft? captured = null;
        _uow.Setup(x => x.Commit(It.IsAny<StockConsequenceDraft>()))
            .Callback<StockConsequenceDraft>(d => captured = d);

        var cmd = new PostPurchaseReturnVoidConsequenceCommand(
            "RB0000001A", voidDate, "USR-01");

        var res = await CreateHandler().Handle(cmd, CancellationToken.None);

        res.Outcome.Should().Be(PostPurchaseReturnVoidOutcomeEnum.Success);
        res.Lines.Should().ContainSingle();
        res.Lines[0].QtyRestored.Should().Be(3m);
        res.Lines[0].OriginalLegacyBukuId.Should().Be("BK-1");

        var reverseBuku = captured!.LegacyOperations.OfType<LegacyReverseBukuWriteOperation>().Single().Request;
        reverseBuku.MovementKindString.Should().Be("RB_V");
        reverseBuku.TrsReffId.Should().Be("RB0000001A");
        reverseBuku.QtyIn.Should().Be(3m);
        reverseBuku.QtyOut.Should().Be(0m);
        reverseBuku.Hpp.Should().Be(120m);
        reverseBuku.NoBatch.Should().Be("B1");
        reverseBuku.TglEd.Should().Be(ed);

        var restore = captured.LegacyOperations.OfType<LegacyStokRestoreWriteOperation>().Single().Request;
        restore.QtyIn.Should().Be(3m);
        restore.BrgId.Should().Be("BRG-01");
        restore.BrgMasukReffId.Should().Be("DO-01");
        restore.LayananId.Should().Be("LYN-01");
        restore.Hpp.Should().Be(120m);
        restore.NoBatch.Should().Be("B1");
        restore.TglEd.Should().Be(ed);
        restore.PoReffId.Should().Be("PO-01");
        restore.SatuanId.Should().Be("TAB");
    }

    [Fact]
    public async Task UT4_GivenPriorRbVRows_WhenHandle_ThenReturnsIdempotentWithoutCommit()
    {
        _legacyRead
            .Setup(x => x.ListJournalsBySource("RB0000002A", null, null, null))
            .Returns([
                new LegacyStockJournalReadModel("BK-1", "BRG-01", "DO-01", "LYN-01", "PO-01", "B1", 0m, 3m, 120m, "RB", "RB0000002A", DateTime.Today, new DateTime(2026, 8, 1), "TAB"),
                new LegacyStockJournalReadModel("BK-2", "BRG-01", "DO-01", "LYN-01", "PO-01", "B1", 3m, 0m, 120m, "RB_V", "RB0000002A", DateTime.Today, new DateTime(2026, 8, 1), "TAB")
            ]);

        var cmd = new PostPurchaseReturnVoidConsequenceCommand("RB0000002A", DateTime.Today, "USR-01");

        var res = await CreateHandler().Handle(cmd, CancellationToken.None);

        res.Outcome.Should().Be(PostPurchaseReturnVoidOutcomeEnum.Idempotent);
        res.Lines.Should().ContainSingle(x => x.OriginalLegacyBukuId == "BK-2");
        _uow.Verify(x => x.Commit(It.IsAny<StockConsequenceDraft>()), Times.Never);
    }

    [Fact]
    public async Task UT5_GivenNoOriginalRbRows_WhenHandle_ThenReturnsOriginalNotFound()
    {
        _legacyRead
            .Setup(x => x.ListJournalsBySource("RB0000003A", null, null, null))
            .Returns([]);

        var cmd = new PostPurchaseReturnVoidConsequenceCommand("RB0000003A", DateTime.Today, "USR-01");

        var res = await CreateHandler().Handle(cmd, CancellationToken.None);

        res.Outcome.Should().Be(PostPurchaseReturnVoidOutcomeEnum.OriginalNotFound);
        _uow.Verify(x => x.Commit(It.IsAny<StockConsequenceDraft>()), Times.Never);
    }

    [Fact]
    public async Task UT6_GivenAnomalousOriginalRbRow_WhenHandle_ThenReturnsAbortedInconsistent()
    {
        _legacyRead
            .Setup(x => x.ListJournalsBySource("RB0000004A", null, null, null))
            .Returns([
                new LegacyStockJournalReadModel("BK-1", "BRG-01", "DO-01", "LYN-01", "PO-01", "B1", 2m, 0m, 120m, "RB", "RB0000004A", DateTime.Today, new DateTime(2026, 8, 1), "TAB")
            ]);

        var cmd = new PostPurchaseReturnVoidConsequenceCommand("RB0000004A", DateTime.Today, "USR-01");

        var res = await CreateHandler().Handle(cmd, CancellationToken.None);

        res.Outcome.Should().Be(PostPurchaseReturnVoidOutcomeEnum.AbortedInconsistent);
        res.FailedBrgId.Should().Be("BRG-01");
        res.FailedBrgMasukReffId.Should().Be("DO-01");
        _uow.Verify(x => x.Commit(It.IsAny<StockConsequenceDraft>()), Times.Never);
    }

    [Fact]
    public async Task UT7_GivenConflictingMovementKindOnVoidRef_WhenHandle_ThenThrowsInvalidOperationException()
    {
        _legacyRead
            .Setup(x => x.ListJournalsBySource("RB0000005A", null, null, null))
            .Returns([
                new LegacyStockJournalReadModel("BK-1", "BRG-01", "DO-01", "LYN-01", "PO-01", "B1", 0m, 2m, 100m, "PK", "RB0000005A", DateTime.Today, new DateTime(2026, 8, 1), "TAB")
            ]);

        var cmd = new PostPurchaseReturnVoidConsequenceCommand("RB0000005A", DateTime.Today, "USR-01");

        var act = () => CreateHandler().Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _uow.Verify(x => x.Commit(It.IsAny<StockConsequenceDraft>()), Times.Never);
    }

    [Fact]
    public async Task IT1_GivenDepletedAndDeletedTbStokRow_WhenPostReturnThenVoid_ThenRestoreStokRecreatesRowFromBukuProvenance()
    {
        var store = new InMemoryLegacyStockStore();
        var ed = new DateTime(2026, 12, 31);
        store.SeedStok(new LegacyStockBalanceReadModel(
            "STK-001", "BRG-01", "DO-01", "LYN-01", ed, "B-100", 5m, 150m, new DateTime(2026, 1, 10), "PO-01", "BOX"));

        var postHandler = new PostPurchaseReturnConsequenceHandler(store, store);
        var voidHandler = new PostPurchaseReturnVoidConsequenceHandler(store, store);

        var postRes = await postHandler.Handle(new PostPurchaseReturnConsequenceCommand(
            "RB0000009A",
            "LYN-01",
            new DateTime(2026, 4, 1),
            "USR-01",
            [new PurchaseReturnStockItemRequest("BRG-01", 5m, "B-100", ed)],
            PreferredDoReffId: "DO-01"), CancellationToken.None);

        postRes.Outcome.Should().Be(PostPurchaseReturnOutcomeEnum.Success);

        // Simulate legacy deletion of zero-qty tb_stok row before void runs
        store.SimulateLegacyDeleteZeroBalanceRows();
        store.ListBalancesAtLocation("BRG-01", "LYN-01").Should().BeEmpty();

        var voidRes = await voidHandler.Handle(new PostPurchaseReturnVoidConsequenceCommand(
            "RB0000009A",
            new DateTime(2026, 4, 2),
            "SPV-01"), CancellationToken.None);

        voidRes.Outcome.Should().Be(PostPurchaseReturnVoidOutcomeEnum.Success);
        var restoredBalances = store.ListBalancesAtLocation("BRG-01", "LYN-01");
        restoredBalances.Should().ContainSingle();
        var restored = restoredBalances[0];
        restored.QtySisa.Should().Be(5m);
        restored.BrgMasukReffId.Should().Be("DO-01");
        restored.NoBatch.Should().Be("B-100");
        restored.TglEd.Should().Be(ed);
        restored.Hpp.Should().Be(150m);
        restored.PoReffId.Should().Be("PO-01");
        restored.SatuanId.Should().Be("BOX");

        var journals = store.ListJournalsBySource("RB0000009A");
        journals.Should().HaveCount(2);
        journals.Should().ContainSingle(j => j.MovementKindString == "RB" && j.QtyOut == 5m);
        journals.Should().ContainSingle(j => j.MovementKindString == "RB_V" && j.QtyIn == 5m);
    }

    private sealed class InMemoryLegacyStockStore : ILegacyStockReadPort, IStockConsequenceUnitOfWork
    {
        private readonly List<LegacyStockBalanceReadModel> _stok = [];
        private readonly List<LegacyStockJournalReadModel> _buku = [];
        private int _seq;

        public void SeedStok(LegacyStockBalanceReadModel row) => _stok.Add(row);

        public void SimulateLegacyDeleteZeroBalanceRows() =>
            _stok.RemoveAll(s => s.QtySisa <= 0m);

        public IReadOnlyList<LegacyStockJournalReadModel> ListJournals(string brgId, string brgMasukReffId) =>
            _buku.Where(j => j.BrgId == brgId && j.BrgMasukReffId == brgMasukReffId).ToList();

        public IReadOnlyList<LegacyStockBalanceReadModel> ListBalances(string brgId, string brgMasukReffId) =>
            _stok.Where(s => s.BrgId == brgId && s.BrgMasukReffId == brgMasukReffId).ToList();

        public IReadOnlyList<string> ListActiveDoIdsAtLocation(string brgId, string layananId) =>
            _stok.Where(s => s.BrgId == brgId && s.LayananId == layananId && s.QtySisa > 0m)
                .Select(s => s.BrgMasukReffId).Distinct().ToList();

        public IReadOnlyList<LegacyStockBalanceReadModel> ListBalancesAtLocation(string brgId, string layananId) =>
            _stok.Where(s => s.BrgId == brgId && s.LayananId == layananId && s.QtySisa > 0m).ToList();

        public IReadOnlyList<LegacyStockJournalReadModel> ListJournalsBySource(
            string trsReffId, string? brgId = null, string? layananId = null, string? movementKindString = null) =>
            _buku.Where(j =>
                j.TrsReffId == trsReffId &&
                (brgId == null || j.BrgId == brgId) &&
                (layananId == null || j.LayananId == layananId) &&
                (movementKindString == null || j.MovementKindString == movementKindString))
                .ToList();

        public IReadOnlyList<LegacyLocationStockItemReadModel> ListLocationStockItems(string layananId) => [];

        public IReadOnlyList<LegacyCrossUnitStockSummaryReadModel> ListCrossUnitStockSummary(
            IReadOnlyList<string> brgIds, string? excludeLayananId = null) => [];

        public void Commit(StockConsequenceDraft draft)
        {
            foreach (var op in draft.LegacyOperations)
            {
                switch (op)
                {
                    case LegacyOutboundBukuWriteOperation ob:
                        var r = ob.Request;
                        _buku.Add(new LegacyStockJournalReadModel(
                            $"BK{++_seq:D8}", r.BrgId, r.BrgMasukReffId, r.LayananId,
                            r.PoReffId ?? string.Empty, r.NoBatch ?? string.Empty,
                            0m, r.QtyOut, r.Hpp, r.MovementKindString, r.TrsReffId,
                            r.TglMutasi, r.TglEd, r.SatuanId ?? string.Empty));
                        break;

                    case LegacyStokDepleteWriteOperation dep:
                        var idx = _stok.FindIndex(s => s.LegacyStokId == dep.Request.LegacyStokId);
                        if (idx >= 0)
                        {
                            var cur = _stok[idx];
                            _stok[idx] = cur with { QtySisa = cur.QtySisa - dep.Request.QtyOut };
                        }
                        break;

                    case LegacyReverseBukuWriteOperation rev:
                        var rr = rev.Request;
                        _buku.Add(new LegacyStockJournalReadModel(
                            $"BK{++_seq:D8}", rr.BrgId, rr.BrgMasukReffId, rr.LayananId,
                            rr.PoReffId ?? string.Empty, rr.NoBatch ?? string.Empty,
                            rr.QtyIn, rr.QtyOut, rr.Hpp, rr.MovementKindString, rr.TrsReffId,
                            rr.TglMutasi, rr.TglEd, rr.SatuanId ?? string.Empty));
                        break;

                    case LegacyStokRestoreWriteOperation res:
                        var sr = res.Request;
                        var matchIdx = _stok.FindIndex(s =>
                            s.BrgId == sr.BrgId &&
                            s.LayananId == sr.LayananId &&
                            s.BrgMasukReffId == sr.BrgMasukReffId &&
                            s.TglEd == sr.TglEd &&
                            s.NoBatch == (sr.NoBatch ?? string.Empty));
                        if (matchIdx >= 0)
                        {
                            var cur = _stok[matchIdx];
                            _stok[matchIdx] = cur with { QtySisa = cur.QtySisa + sr.QtyIn };
                        }
                        else
                        {
                            _stok.Add(new LegacyStockBalanceReadModel(
                                $"ST{++_seq:D8}", sr.BrgId, sr.BrgMasukReffId, sr.LayananId,
                                sr.TglEd, sr.NoBatch ?? string.Empty, sr.QtyIn, sr.Hpp,
                                sr.TglMasuk, sr.PoReffId ?? string.Empty, sr.SatuanId ?? string.Empty));
                        }
                        break;
                }
            }
        }
    }
}
