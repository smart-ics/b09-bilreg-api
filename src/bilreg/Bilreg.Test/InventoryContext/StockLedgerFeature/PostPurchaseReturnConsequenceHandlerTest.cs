using Bilreg.Application.InventoryContext.StockLedgerFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Application.InventoryContext.StockLedgerFeature.UseCases;
using Bilreg.Domain.InventoryContext.StockLedgerFeature;
using FluentAssertions;
using Moq;

namespace Bilreg.Test.InventoryContext.StockLedgerFeature;

public class PostPurchaseReturnConsequenceHandlerTest
{
    private readonly Mock<ILegacyStockReadPort> _legacyRead = new();
    private readonly Mock<IStockConsequenceUnitOfWork> _uow = new();

    private PostPurchaseReturnConsequenceHandler CreateHandler() =>
        new(_legacyRead.Object, _uow.Object);

    [Fact]
    public async Task UT1_GivenTrsReffIdOver10Chars_WhenHandle_ThenThrowsArgumentException()
    {
        var cmd = new PostPurchaseReturnConsequenceCommand(
            "RB123456789",
            "LYN-01",
            DateTime.Today,
            "USR-01",
            [new PurchaseReturnStockItemRequest("BRG-01", 2m)]);

        var act = () => CreateHandler().Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task UT2_GivenPreferredDoReffIdOver10Chars_WhenHandle_ThenThrowsArgumentException()
    {
        var cmd = new PostPurchaseReturnConsequenceCommand(
            "RB0000001A",
            "LYN-01",
            DateTime.Today,
            "USR-01",
            [new PurchaseReturnStockItemRequest("BRG-01", 2m)],
            PreferredDoReffId: "DO-12345678");

        var act = () => CreateHandler().Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task UT3_GivenPreferredNoBatchOver15Chars_WhenHandle_ThenThrowsArgumentException()
    {
        var cmd = new PostPurchaseReturnConsequenceCommand(
            "RB0000001A",
            "LYN-01",
            DateTime.Today,
            "USR-01",
            [new PurchaseReturnStockItemRequest("BRG-01", 2m, PreferredNoBatch: "BATCH-1234567890")]);

        var act = () => CreateHandler().Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task UT4_GivenExactBatchEdDoMatch_WhenHandle_ThenPrioritizesExactMatchAndUsesItsHpp()
    {
        var edEarlier = new DateTime(2026, 6, 1);
        var edPreferred = new DateTime(2026, 9, 1);

        _legacyRead
            .Setup(x => x.ListJournalsBySource("RB0000001A", null, "LYN-01", null))
            .Returns([]);
        _legacyRead
            .Setup(x => x.ListBalancesAtLocation("BRG-01", "LYN-01"))
            .Returns([
                new LegacyStockBalanceReadModel("STK-1", "BRG-01", "DO-OTHER", "LYN-01", edEarlier, "B-OTHER", 10m, 90m, new DateTime(2026, 1, 1), "PO-01", "TAB"),
                new LegacyStockBalanceReadModel("STK-2", "BRG-01", "DO-PREF", "LYN-01", edPreferred, "B-PREF", 5m, 125m, new DateTime(2026, 2, 1), "PO-02", "TAB")
            ]);

        StockConsequenceDraft? captured = null;
        _uow.Setup(x => x.Commit(It.IsAny<StockConsequenceDraft>()))
            .Callback<StockConsequenceDraft>(d => captured = d);

        var cmd = new PostPurchaseReturnConsequenceCommand(
            "RB0000001A",
            "LYN-01",
            DateTime.Today,
            "USR-01",
            [new PurchaseReturnStockItemRequest("BRG-01", 3m, PreferredNoBatch: "b-pref", PreferredTglEd: edPreferred)],
            PreferredDoReffId: "DO-PREF");

        var res = await CreateHandler().Handle(cmd, CancellationToken.None);

        res.Outcome.Should().Be(PostPurchaseReturnOutcomeEnum.Success);
        res.Lines.Should().ContainSingle();
        res.Lines[0].LegacyStokId.Should().Be("STK-2");
        res.Lines[0].BrgMasukReffId.Should().Be("DO-PREF");
        res.Lines[0].QtyOut.Should().Be(3m);
        res.Lines[0].Hpp.Should().Be(125m);
        res.Lines[0].StokCurrent.Should().Be(2m);

        var outbound = captured!.LegacyOperations.OfType<LegacyOutboundBukuWriteOperation>().Single().Request;
        outbound.MovementKindString.Should().Be("RB");
        outbound.Hpp.Should().Be(125m);
        outbound.BrgMasukReffId.Should().Be("DO-PREF");
        outbound.NoBatch.Should().Be("B-PREF");
        outbound.TglEd.Should().Be(edPreferred);

        var deplete = captured.LegacyOperations.OfType<LegacyStokDepleteWriteOperation>().Single().Request;
        deplete.LegacyStokId.Should().Be("STK-2");
        deplete.QtyOut.Should().Be(3m);
    }

    [Fact]
    public async Task UT5_GivenPartialPreferenceMatch_WhenHandle_ThenFallsBackToOtherDoAtSameLayanan()
    {
        var ed1 = new DateTime(2026, 7, 1);
        var ed2 = new DateTime(2026, 8, 1);
        var ed3 = new DateTime(2026, 10, 1);

        _legacyRead
            .Setup(x => x.ListJournalsBySource("RB0000002A", null, "LYN-01", null))
            .Returns([]);
        _legacyRead
            .Setup(x => x.ListBalancesAtLocation("BRG-01", "LYN-01"))
            .Returns([
                new LegacyStockBalanceReadModel("STK-3", "BRG-01", "DO-LATE", "LYN-01", ed3, "B-3", 5m, 130m, new DateTime(2026, 3, 1), "PO-03", "TAB"),
                new LegacyStockBalanceReadModel("STK-1", "BRG-01", "DO-PREF", "LYN-01", ed2, "B-1", 3m, 110m, new DateTime(2026, 1, 1), "PO-01", "TAB"),
                new LegacyStockBalanceReadModel("STK-2", "BRG-01", "DO-FEFO", "LYN-01", ed1, "B-2", 4m, 105m, new DateTime(2026, 2, 1), "PO-02", "TAB")
            ]);

        StockConsequenceDraft? captured = null;
        _uow.Setup(x => x.Commit(It.IsAny<StockConsequenceDraft>()))
            .Callback<StockConsequenceDraft>(d => captured = d);

        var cmd = new PostPurchaseReturnConsequenceCommand(
            "RB0000002A",
            "LYN-01",
            DateTime.Today,
            "USR-01",
            [new PurchaseReturnStockItemRequest("BRG-01", 5m, PreferredNoBatch: "B-1", PreferredTglEd: ed2)],
            PreferredDoReffId: "DO-PREF");

        var res = await CreateHandler().Handle(cmd, CancellationToken.None);

        res.Outcome.Should().Be(PostPurchaseReturnOutcomeEnum.Success);
        res.Lines.Should().HaveCount(2);
        res.Lines[0].LegacyStokId.Should().Be("STK-1");
        res.Lines[0].QtyOut.Should().Be(3m);
        res.Lines[0].StokCurrent.Should().Be(0m);

        res.Lines[1].LegacyStokId.Should().Be("STK-2");
        res.Lines[1].BrgMasukReffId.Should().Be("DO-FEFO");
        res.Lines[1].QtyOut.Should().Be(2m);
        res.Lines[1].StokCurrent.Should().Be(2m);

        captured!.LegacyOperations.OfType<LegacyOutboundBukuWriteOperation>().Should().HaveCount(2);
        captured.LegacyOperations.OfType<LegacyStokDepleteWriteOperation>().Should().HaveCount(2);
    }

    [Fact]
    public async Task UT6_GivenNonBatchAndSentinelEd_WhenHandle_ThenAllocatesFifoWithLegacyStokIdTieBreaker()
    {
        var tglMasuk1 = new DateTime(2026, 1, 1);
        var tglMasuk2 = new DateTime(2026, 1, 5);

        _legacyRead
            .Setup(x => x.ListJournalsBySource("RB0000003A", null, "LYN-01", null))
            .Returns([]);
        _legacyRead
            .Setup(x => x.ListBalancesAtLocation("BRG-01", "LYN-01"))
            .Returns([
                new LegacyStockBalanceReadModel("STK-B", "BRG-01", "DO-01", "LYN-01", StockLedgerSentinel.EmptyDate, string.Empty, 4m, 200m, tglMasuk1, "PO-01", "PCS"),
                new LegacyStockBalanceReadModel("STK-A", "BRG-01", "DO-01", "LYN-01", StockLedgerSentinel.EmptyDate, string.Empty, 2m, 195m, tglMasuk1, "PO-01", "PCS"),
                new LegacyStockBalanceReadModel("STK-C", "BRG-01", "DO-02", "LYN-01", StockLedgerSentinel.EmptyDate, string.Empty, 5m, 210m, tglMasuk2, "PO-02", "PCS")
            ]);

        _uow.Setup(x => x.Commit(It.IsAny<StockConsequenceDraft>()));

        var cmd = new PostPurchaseReturnConsequenceCommand(
            "RB0000003A",
            "LYN-01",
            DateTime.Today,
            "USR-01",
            [new PurchaseReturnStockItemRequest("BRG-01", 3m, PreferredNoBatch: null, PreferredTglEd: StockLedgerSentinel.EmptyDate)]);

        var res = await CreateHandler().Handle(cmd, CancellationToken.None);

        res.Outcome.Should().Be(PostPurchaseReturnOutcomeEnum.Success);
        res.Lines.Should().HaveCount(2);
        res.Lines[0].LegacyStokId.Should().Be("STK-A");
        res.Lines[0].QtyOut.Should().Be(2m);
        res.Lines[1].LegacyStokId.Should().Be("STK-B");
        res.Lines[1].QtyOut.Should().Be(1m);
        res.Lines.Should().OnlyContain(l => l.NoBatch == string.Empty && l.TglEd == StockLedgerSentinel.EmptyDate);
    }

    [Fact]
    public async Task UT7_GivenMultiLineSameBrgId_WhenHandle_ThenTracksRemainingBalanceInMemoryWithoutDoubleAllocation()
    {
        var ed1 = new DateTime(2026, 6, 1);
        var ed2 = new DateTime(2026, 9, 1);

        _legacyRead
            .Setup(x => x.ListJournalsBySource("RB0000004A", null, "LYN-01", null))
            .Returns([]);
        _legacyRead
            .Setup(x => x.ListBalancesAtLocation("BRG-01", "LYN-01"))
            .Returns([
                new LegacyStockBalanceReadModel("STK-1", "BRG-01", "DO-01", "LYN-01", ed1, "B1", 5m, 100m, new DateTime(2026, 1, 1), "PO-01", "TAB"),
                new LegacyStockBalanceReadModel("STK-2", "BRG-01", "DO-02", "LYN-01", ed2, "B2", 5m, 110m, new DateTime(2026, 2, 1), "PO-02", "TAB")
            ]);

        _uow.Setup(x => x.Commit(It.IsAny<StockConsequenceDraft>()));

        var cmd = new PostPurchaseReturnConsequenceCommand(
            "RB0000004A",
            "LYN-01",
            DateTime.Today,
            "USR-01",
            [
                new PurchaseReturnStockItemRequest("BRG-01", 4m),
                new PurchaseReturnStockItemRequest("BRG-01", 3m)
            ]);

        var res = await CreateHandler().Handle(cmd, CancellationToken.None);

        res.Outcome.Should().Be(PostPurchaseReturnOutcomeEnum.Success);
        res.Lines.Should().HaveCount(3);
        res.Lines[0].LegacyStokId.Should().Be("STK-1");
        res.Lines[0].QtyOut.Should().Be(4m);
        res.Lines[0].StokCurrent.Should().Be(1m);

        res.Lines[1].LegacyStokId.Should().Be("STK-1");
        res.Lines[1].QtyOut.Should().Be(1m);
        res.Lines[1].StokCurrent.Should().Be(0m);

        res.Lines[2].LegacyStokId.Should().Be("STK-2");
        res.Lines[2].QtyOut.Should().Be(2m);
        res.Lines[2].StokCurrent.Should().Be(3m);

        _legacyRead.Verify(x => x.ListBalancesAtLocation("BRG-01", "LYN-01"), Times.Once);
    }

    [Fact]
    public async Task UT8_GivenInsufficientStock_WhenHandle_ThenReturnsInsufficientStockWithoutCommit()
    {
        _legacyRead
            .Setup(x => x.ListJournalsBySource("RB0000005A", null, "LYN-01", null))
            .Returns([]);
        _legacyRead
            .Setup(x => x.ListBalancesAtLocation("BRG-01", "LYN-01"))
            .Returns([
                new LegacyStockBalanceReadModel("STK-1", "BRG-01", "DO-01", "LYN-01", new DateTime(2026, 6, 1), "B1", 3m, 100m, new DateTime(2026, 1, 1), "PO-01", "TAB")
            ]);

        var cmd = new PostPurchaseReturnConsequenceCommand(
            "RB0000005A",
            "LYN-01",
            DateTime.Today,
            "USR-01",
            [new PurchaseReturnStockItemRequest("BRG-01", 5m)]);

        var res = await CreateHandler().Handle(cmd, CancellationToken.None);

        res.Outcome.Should().Be(PostPurchaseReturnOutcomeEnum.InsufficientStock);
        res.ShortfallQty.Should().Be(2m);
        res.FailedBrgId.Should().Be("BRG-01");
        _uow.Verify(x => x.Commit(It.IsAny<StockConsequenceDraft>()), Times.Never);
    }

    [Fact]
    public async Task UT9_GivenPriorMatchingJournals_WhenHandle_ThenReturnsIdempotentWithoutCommit()
    {
        _legacyRead
            .Setup(x => x.ListJournalsBySource("RB0000006A", null, "LYN-01", null))
            .Returns([
                new LegacyStockJournalReadModel("BK-1", "BRG-01", "DO-01", "LYN-01", "PO-01", "B1", 0m, 2m, 100m, "RB", "RB0000006A", DateTime.Today, new DateTime(2026, 6, 1), "TAB"),
                new LegacyStockJournalReadModel("BK-2", "BRG-01", "DO-02", "LYN-01", "PO-02", "B2", 0m, 1m, 110m, "RB", "RB0000006A", DateTime.Today, new DateTime(2026, 7, 1), "TAB")
            ]);

        var cmd = new PostPurchaseReturnConsequenceCommand(
            "RB0000006A",
            "LYN-01",
            DateTime.Today,
            "USR-01",
            [new PurchaseReturnStockItemRequest("BRG-01", 3m)]);

        var res = await CreateHandler().Handle(cmd, CancellationToken.None);

        res.Outcome.Should().Be(PostPurchaseReturnOutcomeEnum.Idempotent);
        res.Lines.Should().HaveCount(2);
        _uow.Verify(x => x.Commit(It.IsAny<StockConsequenceDraft>()), Times.Never);
    }

    [Fact]
    public async Task UT10_GivenConflictingPriorJournals_WhenHandle_ThenThrowsInvalidOperationException()
    {
        _legacyRead
            .Setup(x => x.ListJournalsBySource("RB0000007A", null, "LYN-01", null))
            .Returns([
                new LegacyStockJournalReadModel("BK-1", "BRG-01", "DO-01", "LYN-01", "PO-01", "B1", 0m, 2m, 100m, "RB", "RB0000007A", DateTime.Today, new DateTime(2026, 6, 1), "TAB")
            ]);

        var cmd = new PostPurchaseReturnConsequenceCommand(
            "RB0000007A",
            "LYN-01",
            DateTime.Today,
            "USR-01",
            [new PurchaseReturnStockItemRequest("BRG-01", 3m)]);

        var act = () => CreateHandler().Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _uow.Verify(x => x.Commit(It.IsAny<StockConsequenceDraft>()), Times.Never);
    }
}
