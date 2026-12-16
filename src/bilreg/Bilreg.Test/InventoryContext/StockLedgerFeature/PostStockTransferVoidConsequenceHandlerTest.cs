using Bilreg.Application.InventoryContext.StockLedgerFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Application.InventoryContext.StockLedgerFeature.UseCases;
using Bilreg.Infrastructure.InventoryContext.StockLedgerFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Nuna.Lib.TransactionHelper;
using System.Data.SqlClient;

namespace Bilreg.Test.InventoryContext.StockLedgerFeature;

[Collection(StockLedgerSqlCollection.Name)]
public class PostStockTransferVoidConsequenceHandlerTest
{
    private readonly IOptions<DatabaseOptions> _db = ConnStringHelper.GetTestEnv();
    private readonly LegacyStockWriterPort _writer;
    private readonly LegacyStockReadPort _legacyRead;

    private const string BrgId = "BRGSTLV30001";
    private const string SrcLayananId = "LY001";
    private const string DstLayananId = "TRANS";
    private const string UserId = "tester";
    private static readonly DateTime TglTransfer = new(2026, 6, 5, 10, 0, 0);
    private static readonly DateTime TglVoid = new(2026, 6, 7, 14, 30, 0);

    public PostStockTransferVoidConsequenceHandlerTest()
    {
        _writer = new LegacyStockWriterPort(_db);
        _legacyRead = new LegacyStockReadPort(_db);
    }

    [Fact]
    public async Task Handle_NormalTwoLegVoid_DepletesDestAndRestoresSourceWithBusinessTimestamp()
    {
        StockLedgerV2SchemaFixture.EnsureSchema();
        using var trans = TransHelper.NewScope();

        _writer.InsertInbound(new LegacyInboundWriteRequest(
            BrgId, "DOSTLV301", SrcLayananId, 10, 150m,
            new DateTime(2027, 4, 1), TglTransfer.AddDays(-5), TglTransfer.AddDays(-5),
            "DOSTLV301", "DO", NoBatch: "B100", SatuanId: "TAB"));

        var transferHandler = new PostStockTransferConsequenceHandler(_legacyRead, new LegacyOnlyUow(_writer));
        var transferResult = await transferHandler.Handle(
            new PostStockTransferConsequenceCommand(
                BrgId, 6, SrcLayananId, DstLayananId, "TRSTV3001", TglTransfer, UserId),
            default);
        transferResult.Outcome.Should().Be(PostStockTransferOutcomeEnum.Success);

        var sut = CreateHandler();
        var voidResult = await sut.Handle(
            new PostStockTransferVoidConsequenceCommand(
                BrgId, SrcLayananId, DstLayananId, "TRSTV3001", 6, TglVoid, UserId),
            default);

        voidResult.Outcome.Should().Be(PostStockTransferVoidOutcomeEnum.Success);
        voidResult.Lines.Should().ContainSingle();
        voidResult.Lines[0].QtyReversed.Should().Be(6);

        _legacyRead.ListBalancesAtLocation(BrgId, SrcLayananId).Sum(x => x.QtySisa).Should().Be(10);
        _legacyRead.ListBalancesAtLocation(BrgId, DstLayananId).Sum(x => x.QtySisa).Should().Be(0);

        var inVoids = _legacyRead.ListJournalsBySource("TRSTV3001", BrgId, DstLayananId, "MT_IN_V");
        inVoids.Should().ContainSingle();
        inVoids[0].QtyOut.Should().Be(6);
        inVoids[0].QtyIn.Should().Be(0);
        inVoids[0].TglMutasi.Should().Be(TglVoid);

        var outVoids = _legacyRead.ListJournalsBySource("TRSTV3001", BrgId, SrcLayananId, "MT_OUT_V");
        outVoids.Should().ContainSingle();
        outVoids[0].QtyIn.Should().Be(6);
        outVoids[0].QtyOut.Should().Be(0);
        outVoids[0].TglMutasi.Should().Be(TglVoid);
    }

    [Fact]
    public async Task Handle_WhenSourceStokRowWasDeleted_RecreatesSourceStokFromBukuProvenance()
    {
        StockLedgerV2SchemaFixture.EnsureSchema();
        using var trans = TransHelper.NewScope();

        var inbound = _writer.InsertInbound(new LegacyInboundWriteRequest(
            BrgId, "DOSTLV302", SrcLayananId, 5, 200m,
            new DateTime(2027, 8, 1), TglTransfer.AddDays(-2), TglTransfer.AddDays(-2),
            "DOSTLV302", "DO", NoBatch: "B200", SatuanId: "BOX"));

        var transferHandler = new PostStockTransferConsequenceHandler(_legacyRead, new LegacyOnlyUow(_writer));
        var transferResult = await transferHandler.Handle(
            new PostStockTransferConsequenceCommand(
                BrgId, 5, SrcLayananId, DstLayananId, "TRSTV3002", TglTransfer, UserId),
            default);
        transferResult.Outcome.Should().Be(PostStockTransferOutcomeEnum.Success);

        // Simulate legacy behavior where depleted tb_stok row (fn_qty = 0) was deleted
        using (var conn = new SqlConnection(ConnStringHelper.Get(_db.Value)))
        {
            conn.Execute("DELETE FROM tb_stok WHERE fs_kd_trs = @id", new { id = inbound.LegacyStokId });
        }

        _legacyRead.ListBalancesAtLocation(BrgId, SrcLayananId).Should().BeEmpty();

        var sut = CreateHandler();
        var voidResult = await sut.Handle(
            new PostStockTransferVoidConsequenceCommand(
                BrgId, SrcLayananId, DstLayananId, "TRSTV3002", 5, TglVoid, UserId),
            default);

        voidResult.Outcome.Should().Be(PostStockTransferVoidOutcomeEnum.Success);

        var restoredSrc = _legacyRead.ListBalancesAtLocation(BrgId, SrcLayananId);
        restoredSrc.Should().ContainSingle();
        restoredSrc[0].QtySisa.Should().Be(5);
        restoredSrc[0].BrgMasukReffId.Should().Be("DOSTLV302");
        restoredSrc[0].NoBatch.Should().Be("B200");
        restoredSrc[0].Hpp.Should().Be(200m);
        restoredSrc[0].TglEd.Date.Should().Be(new DateTime(2027, 8, 1));
    }

    [Fact]
    public async Task Handle_IdempotentRetry_ReturnsRecordedLegsWithoutDoubleReversal()
    {
        StockLedgerV2SchemaFixture.EnsureSchema();
        using var trans = TransHelper.NewScope();

        _writer.InsertInbound(new LegacyInboundWriteRequest(
            BrgId, "DOSTLV303", SrcLayananId, 8, 100m,
            new DateTime(2027, 5, 1), TglTransfer.AddDays(-2), TglTransfer.AddDays(-2),
            "DOSTLV303", "DO"));

        var transferHandler = new PostStockTransferConsequenceHandler(_legacyRead, new LegacyOnlyUow(_writer));
        await transferHandler.Handle(
            new PostStockTransferConsequenceCommand(
                BrgId, 4, SrcLayananId, DstLayananId, "TRSTV3003", TglTransfer, UserId),
            default);

        var sut = CreateHandler();
        var cmd = new PostStockTransferVoidConsequenceCommand(
            BrgId, SrcLayananId, DstLayananId, "TRSTV3003", 4, TglVoid, UserId);

        var first = await sut.Handle(cmd, default);
        first.Outcome.Should().Be(PostStockTransferVoidOutcomeEnum.Success);

        var second = await sut.Handle(cmd, default);
        second.Outcome.Should().Be(PostStockTransferVoidOutcomeEnum.Idempotent);
        second.Lines.Should().ContainSingle();
        second.Lines[0].LegacyBukuOutVoidId.Should().Be(first.Lines[0].LegacyBukuOutVoidId);
        second.Lines[0].LegacyBukuInVoidId.Should().Be(first.Lines[0].LegacyBukuInVoidId);

        _legacyRead.ListBalancesAtLocation(BrgId, SrcLayananId).Sum(x => x.QtySisa).Should().Be(8);
        _legacyRead.ListBalancesAtLocation(BrgId, DstLayananId).Sum(x => x.QtySisa).Should().Be(0);
    }

    [Fact]
    public async Task Handle_WhenOriginalMtOutMissing_FailsClosedWithoutSpeculativeRestore()
    {
        StockLedgerV2SchemaFixture.EnsureSchema();
        using var trans = TransHelper.NewScope();

        _writer.InsertInbound(new LegacyInboundWriteRequest(
            BrgId, "DOSTLV304", DstLayananId, 5, 100m,
            new DateTime(2027, 5, 1), TglTransfer.AddDays(-2), TglTransfer.AddDays(-2),
            "DOSTLV304", "DO"));

        var sut = CreateHandler();
        var result = await sut.Handle(
            new PostStockTransferVoidConsequenceCommand(
                BrgId, SrcLayananId, DstLayananId, "TRSTV3004", 5, TglVoid, UserId),
            default);

        result.Outcome.Should().Be(PostStockTransferVoidOutcomeEnum.OriginalNotFound);
        _legacyRead.ListBalancesAtLocation(BrgId, SrcLayananId).Should().BeEmpty();
        _legacyRead.ListBalancesAtLocation(BrgId, DstLayananId).Sum(x => x.QtySisa).Should().Be(5);
        _legacyRead.ListJournalsBySource("TRSTV3004", BrgId, null, "MT_IN_V").Should().BeEmpty();
        _legacyRead.ListJournalsBySource("TRSTV3004", BrgId, null, "MT_OUT_V").Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_WhenDestStockInsufficient_FailsClosedWithoutMutatingSourceOrDest()
    {
        StockLedgerV2SchemaFixture.EnsureSchema();
        using var trans = TransHelper.NewScope();

        _writer.InsertInbound(new LegacyInboundWriteRequest(
            BrgId, "DOSTLV305", SrcLayananId, 10, 100m,
            new DateTime(2027, 5, 1), TglTransfer.AddDays(-3), TglTransfer.AddDays(-3),
            "DOSTLV305", "DO"));

        var transferHandler = new PostStockTransferConsequenceHandler(_legacyRead, new LegacyOnlyUow(_writer));
        var transferResult = await transferHandler.Handle(
            new PostStockTransferConsequenceCommand(
                BrgId, 6, SrcLayananId, DstLayananId, "TRSTV3005", TglTransfer, UserId),
            default);
        transferResult.Outcome.Should().Be(PostStockTransferOutcomeEnum.Success);

        // Consume 2 from TRANS so only 4 remain (less than 6 needed for void)
        _writer.DepleteStok(new LegacyStokDepleteRequest(transferResult.Lines[0].LegacyStokInId, 2));

        var sut = CreateHandler();
        var result = await sut.Handle(
            new PostStockTransferVoidConsequenceCommand(
                BrgId, SrcLayananId, DstLayananId, "TRSTV3005", 6, TglVoid, UserId),
            default);

        result.Outcome.Should().Be(PostStockTransferVoidOutcomeEnum.InsufficientDestStock);
        result.ShortfallQty.Should().Be(2);
        result.FailedBrgMasukReffId.Should().Be("DOSTLV305");

        _legacyRead.ListBalancesAtLocation(BrgId, SrcLayananId).Sum(x => x.QtySisa).Should().Be(4);
        _legacyRead.ListBalancesAtLocation(BrgId, DstLayananId).Sum(x => x.QtySisa).Should().Be(4);
        _legacyRead.ListJournalsBySource("TRSTV3005", BrgId, null, "MT_IN_V").Should().BeEmpty();
        _legacyRead.ListJournalsBySource("TRSTV3005", BrgId, null, "MT_OUT_V").Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_WhenPartialVoidExists_ReturnsAbortedInconsistentWithoutWriting()
    {
        StockLedgerV2SchemaFixture.EnsureSchema();
        using var trans = TransHelper.NewScope();

        _writer.InsertInbound(new LegacyInboundWriteRequest(
            BrgId, "DOSTLV306", SrcLayananId, 10, 100m,
            new DateTime(2027, 5, 1), TglTransfer.AddDays(-3), TglTransfer.AddDays(-3),
            "DOSTLV306", "DO"));

        var transferHandler = new PostStockTransferConsequenceHandler(_legacyRead, new LegacyOnlyUow(_writer));
        await transferHandler.Handle(
            new PostStockTransferConsequenceCommand(
                BrgId, 5, SrcLayananId, DstLayananId, "TRSTV3006", TglTransfer, UserId),
            default);

        // Simulate partial/orphaned MT_IN_V without MT_OUT_V
        _writer.InsertReverseBuku(new LegacyReverseBukuWriteRequest(
            BrgId, "DOSTLV306", DstLayananId, 0m, 5m, 100m,
            new DateTime(2027, 5, 1), TglVoid, "TRSTV3006", "MT_IN_V"));

        var sut = CreateHandler();
        var result = await sut.Handle(
            new PostStockTransferVoidConsequenceCommand(
                BrgId, SrcLayananId, DstLayananId, "TRSTV3006", 5, TglVoid, UserId),
            default);

        result.Outcome.Should().Be(PostStockTransferVoidOutcomeEnum.AbortedInconsistent);
        _legacyRead.ListBalancesAtLocation(BrgId, SrcLayananId).Sum(x => x.QtySisa).Should().Be(5);
        _legacyRead.ListJournalsBySource("TRSTV3006", BrgId, SrcLayananId, "MT_OUT_V").Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_TrsReffIdOver10Chars_ThrowsArgumentException()
    {
        var sut = CreateHandler();
        var cmd = new PostStockTransferVoidConsequenceCommand(
            BrgId, SrcLayananId, DstLayananId, "TRSTV300012", 1, TglVoid, UserId);

        var act = () => sut.Handle(cmd, default);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Handle_SameSourceAndDestLayanan_ThrowsArgumentException()
    {
        var sut = CreateHandler();
        var cmd = new PostStockTransferVoidConsequenceCommand(
            BrgId, SrcLayananId, SrcLayananId, "TRSTV3007", 1, TglVoid, UserId);

        var act = () => sut.Handle(cmd, default);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    private PostStockTransferVoidConsequenceHandler CreateHandler() =>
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
