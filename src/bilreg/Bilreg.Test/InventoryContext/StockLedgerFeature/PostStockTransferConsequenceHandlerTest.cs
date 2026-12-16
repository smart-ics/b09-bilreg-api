using Bilreg.Application.InventoryContext.StockLedgerFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Application.InventoryContext.StockLedgerFeature.UseCases;
using Bilreg.Domain.InventoryContext.StockLedgerFeature;
using Bilreg.Infrastructure.InventoryContext.StockLedgerFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Nuna.Lib.TransactionHelper;

namespace Bilreg.Test.InventoryContext.StockLedgerFeature;

[Collection(StockLedgerSqlCollection.Name)]
public class PostStockTransferConsequenceHandlerTest
{
    private readonly IOptions<DatabaseOptions> _db = ConnStringHelper.GetTestEnv();
    private readonly LegacyStockWriterPort _writer;
    private readonly LegacyStockReadPort _legacyRead;

    private const string BrgId = "BRGSTLT20001";
    private const string SrcLayananId = "LY001";
    private const string DstLayananId = "LY002";
    private const string UserId = "tester";
    private static readonly DateTime TglMutasi = new(2026, 6, 5, 10, 0, 0);

    public PostStockTransferConsequenceHandlerTest()
    {
        _writer = new LegacyStockWriterPort(_db);
        _legacyRead = new LegacyStockReadPort(_db);
    }

    [Fact]
    public async Task Handle_Success_MultiRowFefoAllocation_DepletesSourceAndCreatesDestStok()
    {
        StockLedgerV2SchemaFixture.EnsureSchema();
        using var trans = TransHelper.NewScope();

        _writer.InsertInbound(new LegacyInboundWriteRequest(
            BrgId, "DOSTLT201", SrcLayananId, 5, 100m,
            new DateTime(2027, 1, 1), TglMutasi.AddDays(-5), TglMutasi.AddDays(-5),
            "DOSTLT201", "DO", NoBatch: "B1", SatuanId: "TAB"));
        _writer.InsertInbound(new LegacyInboundWriteRequest(
            BrgId, "DOSTLT202", SrcLayananId, 8, 120m,
            new DateTime(2027, 6, 1), TglMutasi.AddDays(-3), TglMutasi.AddDays(-3),
            "DOSTLT202", "DO", NoBatch: "B2", SatuanId: "TAB"));

        var sut = CreateHandler();
        var cmd = new PostStockTransferConsequenceCommand(
            BrgId, 9, SrcLayananId, DstLayananId, "TRST20001", TglMutasi, UserId);

        var result = await sut.Handle(cmd, default);

        result.Outcome.Should().Be(PostStockTransferOutcomeEnum.Success);
        result.Lines.Should().HaveCount(2);

        var srcBalances = _legacyRead.ListBalancesAtLocation(BrgId, SrcLayananId);
        srcBalances.Sum(x => x.QtySisa).Should().Be(4);

        var dstBalances = _legacyRead.ListBalancesAtLocation(BrgId, DstLayananId);
        dstBalances.Sum(x => x.QtySisa).Should().Be(9);
        dstBalances.Should().Contain(x => x.BrgMasukReffId == "DOSTLT201" && x.QtySisa == 5 && x.Hpp == 100m);
        dstBalances.Should().Contain(x => x.BrgMasukReffId == "DOSTLT202" && x.QtySisa == 4 && x.Hpp == 120m);

        _legacyRead.ListJournalsBySource("TRST20001", BrgId, SrcLayananId, "MT_OUT")
            .Sum(x => x.QtyOut).Should().Be(9);
        _legacyRead.ListJournalsBySource("TRST20001", BrgId, DstLayananId, "MT_IN")
            .Sum(x => x.QtyIn).Should().Be(9);
    }

    [Fact]
    public async Task Handle_IdempotentRetry_ReturnsRecordedLegsWithoutDoubleTransfer()
    {
        StockLedgerV2SchemaFixture.EnsureSchema();
        using var trans = TransHelper.NewScope();

        _writer.InsertInbound(new LegacyInboundWriteRequest(
            BrgId, "DOSTLT203", SrcLayananId, 10, 100m,
            new DateTime(2027, 3, 1), TglMutasi.AddDays(-2), TglMutasi.AddDays(-2),
            "DOSTLT203", "DO"));

        var sut = CreateHandler();
        var cmd = new PostStockTransferConsequenceCommand(
            BrgId, 4, SrcLayananId, DstLayananId, "TRST20002", TglMutasi, UserId);

        var first = await sut.Handle(cmd, default);
        first.Outcome.Should().Be(PostStockTransferOutcomeEnum.Success);

        var second = await sut.Handle(cmd, default);
        second.Outcome.Should().Be(PostStockTransferOutcomeEnum.Idempotent);
        second.Lines.Should().ContainSingle();
        second.Lines[0].LegacyBukuOutId.Should().Be(first.Lines[0].LegacyBukuOutId);
        second.Lines[0].LegacyBukuInId.Should().Be(first.Lines[0].LegacyBukuInId);

        _legacyRead.ListBalancesAtLocation(BrgId, SrcLayananId).Sum(x => x.QtySisa).Should().Be(6);
        _legacyRead.ListBalancesAtLocation(BrgId, DstLayananId).Sum(x => x.QtySisa).Should().Be(4);
    }

    [Fact]
    public async Task Handle_InsufficientStock_ReturnsInsufficientWithShortfall()
    {
        StockLedgerV2SchemaFixture.EnsureSchema();
        using var trans = TransHelper.NewScope();

        _writer.InsertInbound(new LegacyInboundWriteRequest(
            BrgId, "DOSTLT204", SrcLayananId, 3, 100m,
            new DateTime(2027, 3, 1), TglMutasi.AddDays(-2), TglMutasi.AddDays(-2),
            "DOSTLT204", "DO"));

        var sut = CreateHandler();
        var cmd = new PostStockTransferConsequenceCommand(
            BrgId, 10, SrcLayananId, DstLayananId, "TRST20003", TglMutasi, UserId);

        var result = await sut.Handle(cmd, default);

        result.Outcome.Should().Be(PostStockTransferOutcomeEnum.InsufficientStock);
        result.ShortfallQty.Should().Be(7);
        _legacyRead.ListBalancesAtLocation(BrgId, SrcLayananId).Sum(x => x.QtySisa).Should().Be(3);
    }

    [Fact]
    public async Task Handle_TrsReffIdOver10Chars_ThrowsArgumentException()
    {
        var sut = CreateHandler();
        var cmd = new PostStockTransferConsequenceCommand(
            BrgId, 1, SrcLayananId, DstLayananId, "TRST2000123", TglMutasi, UserId);

        var act = () => sut.Handle(cmd, default);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Handle_StrictBatchFilter_IsolatesNamedBatchAndNonBatchLots()
    {
        StockLedgerV2SchemaFixture.EnsureSchema();
        using var trans = TransHelper.NewScope();

        _writer.InsertInbound(new LegacyInboundWriteRequest(
            BrgId, "DOSTLT205", SrcLayananId, 5, 100m,
            new DateTime(2027, 1, 1), TglMutasi.AddDays(-5), TglMutasi.AddDays(-5),
            "DOSTLT205", "DO", NoBatch: "B1", SatuanId: "TAB"));
        _writer.InsertInbound(new LegacyInboundWriteRequest(
            BrgId, "DOSTLT206", SrcLayananId, 4, 110m,
            StockLedgerSentinel.EmptyDate, TglMutasi.AddDays(-3), TglMutasi.AddDays(-3),
            "DOSTLT206", "DO", NoBatch: "", SatuanId: "TAB"));

        var sut = CreateHandler();

        // Non-batch request exceeding non-batch stock must NOT consume named batch B1
        var insufficientNonBatch = await sut.Handle(new PostStockTransferConsequenceCommand(
            BrgId, 6, SrcLayananId, DstLayananId, "TRST20004", TglMutasi, UserId,
            NoBatch: "", StrictBatchFilter: true), default);
        insufficientNonBatch.Outcome.Should().Be(PostStockTransferOutcomeEnum.InsufficientStock);
        insufficientNonBatch.ShortfallQty.Should().Be(2);

        // Non-batch request within non-batch stock only depletes non-batch lot
        var nonBatchResult = await sut.Handle(new PostStockTransferConsequenceCommand(
            BrgId, 3, SrcLayananId, DstLayananId, "TRST20004", TglMutasi, UserId,
            NoBatch: "   ", StrictBatchFilter: true), default);
        nonBatchResult.Outcome.Should().Be(PostStockTransferOutcomeEnum.Success);

        // Named-batch request (trimmed, case-insensitive) only depletes named batch B1
        var namedBatchResult = await sut.Handle(new PostStockTransferConsequenceCommand(
            BrgId, 4, SrcLayananId, DstLayananId, "TRST20005", TglMutasi, UserId,
            NoBatch: " b1 ", StrictBatchFilter: true), default);
        namedBatchResult.Outcome.Should().Be(PostStockTransferOutcomeEnum.Success);

        var srcBalances = _legacyRead.ListBalancesAtLocation(BrgId, SrcLayananId);
        srcBalances.Single(x => x.BrgMasukReffId == "DOSTLT205").QtySisa.Should().Be(1);
        srcBalances.Single(x => x.BrgMasukReffId == "DOSTLT206").QtySisa.Should().Be(1);

        var dstBalances = _legacyRead.ListBalancesAtLocation(BrgId, DstLayananId);
        dstBalances.Single(x => x.BrgMasukReffId == "DOSTLT206").QtySisa.Should().Be(3);
        dstBalances.Single(x => x.BrgMasukReffId == "DOSTLT205").QtySisa.Should().Be(4);
    }

    [Fact]
    public async Task Handle_ExplicitEmptyDate_MatchesOnlyNonEdLotsWithFifoTieBreaker()
    {
        StockLedgerV2SchemaFixture.EnsureSchema();
        using var trans = TransHelper.NewScope();

        _writer.InsertInbound(new LegacyInboundWriteRequest(
            BrgId, "DOSTLT207", SrcLayananId, 5, 100m,
            new DateTime(2027, 1, 1), TglMutasi.AddDays(-6), TglMutasi.AddDays(-6),
            "DOSTLT207", "DO", NoBatch: "", SatuanId: "TAB"));
        _writer.InsertInbound(new LegacyInboundWriteRequest(
            BrgId, "DOSTLT208", SrcLayananId, 3, 110m,
            StockLedgerSentinel.EmptyDate, TglMutasi.AddDays(-4), TglMutasi.AddDays(-4),
            "DOSTLT208", "DO", NoBatch: "", SatuanId: "TAB"));
        _writer.InsertInbound(new LegacyInboundWriteRequest(
            BrgId, "DOSTLT209", SrcLayananId, 4, 120m,
            StockLedgerSentinel.EmptyDate, TglMutasi.AddDays(-2), TglMutasi.AddDays(-2),
            "DOSTLT209", "DO", NoBatch: "", SatuanId: "TAB"));

        var sut = CreateHandler();
        var result = await sut.Handle(new PostStockTransferConsequenceCommand(
            BrgId, 5, SrcLayananId, DstLayananId, "TRST20006", TglMutasi, UserId,
            TglEd: StockLedgerSentinel.EmptyDate, NoBatch: "", StrictBatchFilter: true), default);

        result.Outcome.Should().Be(PostStockTransferOutcomeEnum.Success);
        result.Lines.Should().HaveCount(2);
        result.Lines[0].BrgMasukReffId.Should().Be("DOSTLT208");
        result.Lines[1].BrgMasukReffId.Should().Be("DOSTLT209");

        var srcBalances = _legacyRead.ListBalancesAtLocation(BrgId, SrcLayananId);
        srcBalances.Single(x => x.BrgMasukReffId == "DOSTLT207").QtySisa.Should().Be(5);
        srcBalances.Single(x => x.BrgMasukReffId == "DOSTLT208").QtySisa.Should().Be(0);
        srcBalances.Single(x => x.BrgMasukReffId == "DOSTLT209").QtySisa.Should().Be(2);
    }

    [Fact]
    public async Task Handle_SplitBatchSameBrgIdAndTrsReffId_TransfersAllLotsAndIsIdempotentOnRetry()
    {
        StockLedgerV2SchemaFixture.EnsureSchema();
        using var trans = TransHelper.NewScope();

        var ed1 = new DateTime(2027, 1, 1);
        var ed2 = new DateTime(2027, 6, 1);
        _writer.InsertInbound(new LegacyInboundWriteRequest(
            BrgId, "DOSTLT210", SrcLayananId, 5, 100m,
            ed1, TglMutasi.AddDays(-5), TglMutasi.AddDays(-5),
            "DOSTLT210", "DO", NoBatch: "B1", SatuanId: "TAB"));
        _writer.InsertInbound(new LegacyInboundWriteRequest(
            BrgId, "DOSTLT211", SrcLayananId, 4, 120m,
            ed2, TglMutasi.AddDays(-3), TglMutasi.AddDays(-3),
            "DOSTLT211", "DO", NoBatch: "B2", SatuanId: "TAB"));

        var sut = CreateHandler();
        var cmdLot1 = new PostStockTransferConsequenceCommand(
            BrgId, 3, SrcLayananId, DstLayananId, "TRST20007", TglMutasi, UserId,
            TglEd: ed1, NoBatch: "B1", StrictBatchFilter: true);
        var cmdLot2 = new PostStockTransferConsequenceCommand(
            BrgId, 2, SrcLayananId, DstLayananId, "TRST20007", TglMutasi, UserId,
            TglEd: ed2, NoBatch: "B2", StrictBatchFilter: true);

        var res1 = await sut.Handle(cmdLot1, default);
        var res2 = await sut.Handle(cmdLot2, default);

        res1.Outcome.Should().Be(PostStockTransferOutcomeEnum.Success);
        res2.Outcome.Should().Be(PostStockTransferOutcomeEnum.Success);

        var retry1 = await sut.Handle(cmdLot1, default);
        var retry2 = await sut.Handle(cmdLot2, default);

        retry1.Outcome.Should().Be(PostStockTransferOutcomeEnum.Idempotent);
        retry1.Lines.Should().ContainSingle();
        retry1.Lines[0].LegacyBukuOutId.Should().Be(res1.Lines[0].LegacyBukuOutId);

        retry2.Outcome.Should().Be(PostStockTransferOutcomeEnum.Idempotent);
        retry2.Lines.Should().ContainSingle();
        retry2.Lines[0].LegacyBukuOutId.Should().Be(res2.Lines[0].LegacyBukuOutId);

        var conflictAct = () => sut.Handle(cmdLot1 with { Qty = 4 }, default);
        await conflictAct.Should().ThrowAsync<InvalidOperationException>();

        var dstBalances = _legacyRead.ListBalancesAtLocation(BrgId, DstLayananId);
        dstBalances.Single(x => x.NoBatch == "B1").QtySisa.Should().Be(3);
        dstBalances.Single(x => x.NoBatch == "B2").QtySisa.Should().Be(2);

        _legacyRead.ListJournalsBySource("TRST20007", BrgId, SrcLayananId, "MT_OUT")
            .Sum(x => x.QtyOut).Should().Be(5);
        _legacyRead.ListJournalsBySource("TRST20007", BrgId, DstLayananId, "MT_IN")
            .Sum(x => x.QtyIn).Should().Be(5);
    }

    private PostStockTransferConsequenceHandler CreateHandler() =>
        new(_legacyRead, new LegacyOnlyUow(_writer));

    private sealed class LegacyOnlyUow(ILegacyStockWriterPort writer) : IStockConsequenceUnitOfWork
    {
        public void Commit(StockConsequenceDraft draft)
        {
            foreach (var op in draft.LegacyOperations)
            {
                switch (op)
                {
                    case LegacyInboundWriteOperation inbound:
                        writer.InsertInbound(inbound.Request);
                        break;
                    case LegacyOutboundBukuWriteOperation outbound:
                        writer.InsertOutboundBuku(outbound.Request);
                        break;
                    case LegacyStokDepleteWriteOperation deplete:
                        writer.DepleteStok(deplete.Request);
                        break;
                    case LegacyReverseBukuWriteOperation reverse:
                        writer.InsertReverseBuku(reverse.Request);
                        break;
                    case LegacyStokRestoreWriteOperation restore:
                        writer.RestoreStok(restore.Request);
                        break;
                }
            }
        }
    }
}
