using Bilreg.Application.InventoryContext.OpnameFeature.EventHandlers;
using Bilreg.Application.InventoryContext.OpnameFeature.Ports;
using Bilreg.Application.InventoryContext.OpnameFeature.UseCases.Commands;
using Bilreg.Application.InventoryContext.StockLedgerFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Application.InventoryContext.StockLedgerFeature.UseCases;
using Bilreg.Domain.InventoryContext.OpnameFeature;
using Bilreg.Domain.InventoryContext.StockLedgerFeature;
using FluentAssertions;
using MediatR;
using Moq;

namespace Bilreg.Test.InventoryContext.StockLedgerFeature;

public class PostStockAdjustmentConsequenceHandlerTests
{
    private readonly Mock<ILegacyStockReadPort> _legacyReadMock;
    private readonly Mock<IStockConsequenceUnitOfWork> _uowMock;
    private readonly Mock<IStockOpnameAdjustmentRepo> _adjustmentRepoMock;
    private readonly Mock<IOpnameItemInfoProvider> _itemInfoProviderMock;
    private readonly PostStockAdjustmentConsequenceHandler _sut;

    public PostStockAdjustmentConsequenceHandlerTests()
    {
        _legacyReadMock = new Mock<ILegacyStockReadPort>();
        _uowMock = new Mock<IStockConsequenceUnitOfWork>();
        _adjustmentRepoMock = new Mock<IStockOpnameAdjustmentRepo>();
        _itemInfoProviderMock = new Mock<IOpnameItemInfoProvider>();

        _sut = new PostStockAdjustmentConsequenceHandler(
            _legacyReadMock.Object,
            _uowMock.Object,
            _adjustmentRepoMock.Object,
            _itemInfoProviderMock.Object);
    }

    private static void AssertLegacyOnlyDraft(StockConsequenceDraft? draft)
    {
        draft.Should().NotBeNull();
        draft!.BatchUpserts.Should().BeEmpty();
        draft.MutasiInserts.Should().BeEmpty();
        draft.BindingInserts.Should().BeEmpty();
        draft.ScopeUpdates.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_SurplusAdjustment_PostsAdjustmentPlus_AndCreatesAudit()
    {
        // Arrange
        const string sessionId = "SO-SESSION-001";
        const string layananId = "FAR-01";
        const string brgId = "BRG-001";
        const string batchNo = "BATCH-A";
        const string expDate = "2027-12-31";
        const decimal adjQty = 10m;
        const decimal hpp = 2500m;
        const string satuanId = "TAB";
        const string executedBy = "USER-SPV";

        StockConsequenceDraft? capturedDraft = null;
        _uowMock.Setup(x => x.Commit(It.IsAny<StockConsequenceDraft>()))
            .Callback<StockConsequenceDraft>(d => capturedDraft = d);

        IEnumerable<StockOpnameAdjustmentModel>? capturedAdjustments = null;
        _adjustmentRepoMock.Setup(x => x.Insert(It.IsAny<IEnumerable<StockOpnameAdjustmentModel>>()))
            .Callback<IEnumerable<StockOpnameAdjustmentModel>>(a => capturedAdjustments = a);

        var command = new PostStockAdjustmentConsequenceCommand(
            sessionId,
            layananId,
            [
                new StockAdjustmentItemRequest(brgId, batchNo, expDate, adjQty, hpp, satuanId, executedBy)
            ]);

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.Outcome.Should().Be(PostStockAdjustmentOutcomeEnum.Success);
        result.SessionId.Should().Be(sessionId);
        result.Adjustments.Should().HaveCount(1);

        _adjustmentRepoMock.Verify(x => x.Insert(It.IsAny<IEnumerable<StockOpnameAdjustmentModel>>()), Times.Once);
        capturedAdjustments.Should().NotBeNull();
        var audit = capturedAdjustments!.Single();
        audit.SessionId.Should().Be(sessionId);
        audit.AdjustmentId.Should().StartWith("AJ").And.HaveLength(10);
        audit.BrgId.Should().Be(brgId);
        audit.BatchNo.Should().Be(batchNo);
        audit.AdjustmentQty.Should().Be(10m);
        audit.MovementKind.Should().Be((int)MovementKindEnum.AdjustmentPlus);
        audit.NilaiFinansial.Should().Be(25000m);
        audit.StokMutasiId.Should().Be(string.Empty);
        audit.LegacyBukuId.Should().StartWith("BK").And.HaveLength(10);

        _uowMock.Verify(x => x.Commit(It.IsAny<StockConsequenceDraft>()), Times.Once);
        AssertLegacyOnlyDraft(capturedDraft);

        capturedDraft!.LegacyOperations.OfType<LegacyInboundWriteOperation>().Should().ContainSingle(inOp =>
            inOp.Request.MovementKindString == "AJ_PLUS"
            && inOp.Request.Qty == 10m
            && inOp.Request.TrsReffId == audit.AdjustmentId
            && inOp.Request.PoReffId == audit.AdjustmentId
            && inOp.Request.BrgMasukReffId == audit.AdjustmentId
            && inOp.Request.Hpp == hpp
            && inOp.Request.LegacyBukuId == audit.LegacyBukuId
            && inOp.Request.LegacyStokId!.StartsWith("ST"));
    }

    [Fact]
    public async Task Handle_SurplusAdjustment_WhenInputHppIsZero_FallsBackToLegacyReadLocationHpp()
    {
        // Arrange
        const string sessionId = "SO-SESSION-HPP-FALLBACK";
        const string layananId = "FAR-01";
        const string brgId = "BRG-001";
        const string batchNo = "BATCH-ZERO-HPP";
        const string expDate = "2027-12-31";
        const decimal adjQty = 5m;
        const decimal zeroHpp = 0m;
        const decimal fallbackHpp = 4500m;
        const string satuanId = "TAB";
        const string executedBy = "USER-SPV";

        _legacyReadMock.Setup(x => x.ListBalancesAtLocation(brgId, layananId))
            .Returns([
                new LegacyStockBalanceReadModel("ST-LOC-01", brgId, "DO-HIST", layananId, DateTime.Parse(expDate), "BATCH-OLD", 10m, fallbackHpp, DateTime.Now)
            ]);

        StockConsequenceDraft? capturedDraft = null;
        _uowMock.Setup(x => x.Commit(It.IsAny<StockConsequenceDraft>()))
            .Callback<StockConsequenceDraft>(d => capturedDraft = d);

        IEnumerable<StockOpnameAdjustmentModel>? capturedAdjustments = null;
        _adjustmentRepoMock.Setup(x => x.Insert(It.IsAny<IEnumerable<StockOpnameAdjustmentModel>>()))
            .Callback<IEnumerable<StockOpnameAdjustmentModel>>(a => capturedAdjustments = a);

        var command = new PostStockAdjustmentConsequenceCommand(
            sessionId,
            layananId,
            [
                new StockAdjustmentItemRequest(brgId, batchNo, expDate, adjQty, zeroHpp, satuanId, executedBy)
            ]);

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.Outcome.Should().Be(PostStockAdjustmentOutcomeEnum.Success);
        _legacyReadMock.Verify(x => x.ListBalancesAtLocation(brgId, layananId), Times.Once);
        _itemInfoProviderMock.Verify(x => x.GetHpp(It.IsAny<string>()), Times.Never);

        capturedAdjustments.Should().NotBeNull();
        var audit = capturedAdjustments!.Single();
        audit.AdjustmentId.Should().StartWith("AJ").And.HaveLength(10);
        audit.Hpp.Should().Be(fallbackHpp);
        audit.NilaiFinansial.Should().Be(5m * fallbackHpp);
        audit.StokMutasiId.Should().Be(string.Empty);
        audit.LegacyBukuId.Should().StartWith("BK").And.HaveLength(10);

        AssertLegacyOnlyDraft(capturedDraft);
        capturedDraft!.LegacyOperations.OfType<LegacyInboundWriteOperation>().Should().ContainSingle(inOp =>
            inOp.Request.MovementKindString == "AJ_PLUS"
            && inOp.Request.Hpp == fallbackHpp
            && inOp.Request.PoReffId == audit.AdjustmentId
            && inOp.Request.BrgMasukReffId == audit.AdjustmentId
            && inOp.Request.TrsReffId == audit.AdjustmentId
            && inOp.Request.LegacyBukuId == audit.LegacyBukuId);
    }

    [Fact]
    public async Task Handle_SurplusAdjustment_WhenLocationHppZero_FallsBackToItemInfoProviderHpp()
    {
        // Arrange
        const string sessionId = "SO-SESSION-HPP-PROVIDER-FB";
        const string layananId = "FAR-01";
        const string brgId = "BRG-001";
        const string batchNo = "BATCH-ZERO-HPP";
        const string expDate = "2027-12-31";
        const decimal adjQty = 2m;
        const decimal fallbackProviderHpp = 7800m;

        _legacyReadMock.Setup(x => x.ListBalancesAtLocation(brgId, layananId))
            .Returns([
                new LegacyStockBalanceReadModel("ST-LOC-ZERO", brgId, "DO-ZERO", layananId, DateTime.Parse(expDate), "BATCH-Z", 3m, 0m, DateTime.Now)
            ]);
        _itemInfoProviderMock.Setup(x => x.GetHpp(brgId))
            .Returns(fallbackProviderHpp);

        StockConsequenceDraft? capturedDraft = null;
        _uowMock.Setup(x => x.Commit(It.IsAny<StockConsequenceDraft>()))
            .Callback<StockConsequenceDraft>(d => capturedDraft = d);

        IEnumerable<StockOpnameAdjustmentModel>? capturedAdjustments = null;
        _adjustmentRepoMock.Setup(x => x.Insert(It.IsAny<IEnumerable<StockOpnameAdjustmentModel>>()))
            .Callback<IEnumerable<StockOpnameAdjustmentModel>>(a => capturedAdjustments = a);

        var command = new PostStockAdjustmentConsequenceCommand(
            sessionId,
            layananId,
            [
                new StockAdjustmentItemRequest(brgId, batchNo, expDate, adjQty, 0m, "TAB", "USER-SPV")
            ]);

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.Outcome.Should().Be(PostStockAdjustmentOutcomeEnum.Success);
        _legacyReadMock.Verify(x => x.ListBalancesAtLocation(brgId, layananId), Times.Once);
        _legacyReadMock.Verify(x => x.ListBalances(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        _itemInfoProviderMock.Verify(x => x.GetHpp(brgId), Times.Once);

        capturedAdjustments.Should().NotBeNull();
        var audit = capturedAdjustments!.Single();
        audit.Hpp.Should().Be(fallbackProviderHpp);
        audit.NilaiFinansial.Should().Be(adjQty * fallbackProviderHpp);
        audit.StokMutasiId.Should().Be(string.Empty);
        audit.LegacyBukuId.Should().StartWith("BK").And.HaveLength(10);

        AssertLegacyOnlyDraft(capturedDraft);
        capturedDraft!.LegacyOperations.OfType<LegacyInboundWriteOperation>().Should().ContainSingle(inOp =>
            inOp.Request.Hpp == fallbackProviderHpp
            && inOp.Request.PoReffId == audit.AdjustmentId
            && inOp.Request.BrgMasukReffId == audit.AdjustmentId
            && inOp.Request.TrsReffId == audit.AdjustmentId
            && inOp.Request.LegacyBukuId == audit.LegacyBukuId);
    }

    [Fact]
    public async Task Handle_DeficitAdjustment_TuplePreferred_MultiRowSameBatchAndEd_AllocatesDeterministically()
    {
        // Arrange
        const string sessionId = "SO-SESSION-002";
        const string layananId = "FAR-01";
        const string brgId = "BRG-002";
        const string batchNo = "BATCH-B1";
        const string expDate = "2027-06-30";
        var parsedEd = DateTime.Parse(expDate);
        const decimal adjQty = -8m; // Spans 2 tb_stok rows with same (BatchNo, TglEd)
        const decimal itemHpp = 5000m;
        const string satuanId = "BTL";
        const string executedBy = "USER-MGR";

        var rowOld = new LegacyStockBalanceReadModel(
            "ST001", brgId, "DO-001", layananId, parsedEd, "batch-b1", 5m, 4800m, new DateTime(2026, 1, 1), "PO-001", "BTL");
        var rowNew = new LegacyStockBalanceReadModel(
            "ST002", brgId, "DO-002", layananId, parsedEd, batchNo, 10m, 5100m, new DateTime(2026, 2, 1), "PO-002", "BTL");
        var rowOtherBatchEarlierEd = new LegacyStockBalanceReadModel(
            "ST000", brgId, "DO-000", layananId, new DateTime(2026, 5, 1), "OTHER-BATCH", 20m, 4000m, new DateTime(2025, 12, 1), "PO-000", "BTL");

        _legacyReadMock.Setup(x => x.ListBalancesAtLocation(brgId, layananId))
            .Returns([rowNew, rowOtherBatchEarlierEd, rowOld]);

        StockConsequenceDraft? capturedDraft = null;
        _uowMock.Setup(x => x.Commit(It.IsAny<StockConsequenceDraft>()))
            .Callback<StockConsequenceDraft>(d => capturedDraft = d);

        IEnumerable<StockOpnameAdjustmentModel>? capturedAdjustments = null;
        _adjustmentRepoMock.Setup(x => x.Insert(It.IsAny<IEnumerable<StockOpnameAdjustmentModel>>()))
            .Callback<IEnumerable<StockOpnameAdjustmentModel>>(a => capturedAdjustments = a);

        var command = new PostStockAdjustmentConsequenceCommand(
            sessionId,
            layananId,
            [
                new StockAdjustmentItemRequest(brgId, batchNo, expDate, adjQty, itemHpp, satuanId, executedBy)
            ]);

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.Outcome.Should().Be(PostStockAdjustmentOutcomeEnum.Success);
        result.Adjustments.Should().HaveCount(1);

        _adjustmentRepoMock.Verify(x => x.Insert(It.IsAny<IEnumerable<StockOpnameAdjustmentModel>>()), Times.Once);
        capturedAdjustments.Should().NotBeNull();
        var audit = capturedAdjustments!.Single();
        audit.SessionId.Should().Be(sessionId);
        audit.AdjustmentId.Should().StartWith("AJ").And.HaveLength(10);
        audit.AdjustmentQty.Should().Be(-8m);
        audit.MovementKind.Should().Be((int)MovementKindEnum.AdjustmentMinus);
        audit.NilaiFinansial.Should().Be(-40000m);
        audit.StokMutasiId.Should().Be(string.Empty);
        audit.LegacyBukuId.Should().StartWith("BK").And.HaveLength(10);

        _uowMock.Verify(x => x.Commit(It.IsAny<StockConsequenceDraft>()), Times.Once);
        AssertLegacyOnlyDraft(capturedDraft);

        var depletions = capturedDraft!.LegacyOperations.OfType<LegacyStokDepleteWriteOperation>().ToList();
        depletions.Should().HaveCount(2);
        depletions[0].Request.LegacyStokId.Should().Be("ST001");
        depletions[0].Request.QtyOut.Should().Be(5m);
        depletions[1].Request.LegacyStokId.Should().Be("ST002");
        depletions[1].Request.QtyOut.Should().Be(3m);

        var outBukus = capturedDraft.LegacyOperations.OfType<LegacyOutboundBukuWriteOperation>().ToList();
        outBukus.Should().HaveCount(2);
        outBukus[0].Request.BrgMasukReffId.Should().Be("DO-001");
        outBukus[0].Request.PoReffId.Should().Be("PO-001");
        outBukus[0].Request.Hpp.Should().Be(4800m);
        outBukus[0].Request.QtyOut.Should().Be(5m);
        outBukus[0].Request.MovementKindString.Should().Be("AJ_MIN");
        outBukus[0].Request.TrsReffId.Should().Be(audit.AdjustmentId);
        outBukus[0].Request.LegacyBukuId.Should().Be(audit.LegacyBukuId);

        outBukus[1].Request.BrgMasukReffId.Should().Be("DO-002");
        outBukus[1].Request.PoReffId.Should().Be("PO-002");
        outBukus[1].Request.Hpp.Should().Be(5100m);
        outBukus[1].Request.QtyOut.Should().Be(3m);
        outBukus[1].Request.LegacyBukuId.Should().StartWith("BK").And.HaveLength(10);
    }

    [Fact]
    public async Task Handle_DeficitAdjustment_WithInsufficientBatchBalance_FallsBackToFEFO()
    {
        // Arrange: TD-BUG05-01 Tuple Preferred with FEFO Fallback
        const string sessionId = "SO-SESSION-003";
        const string layananId = "FAR-01";
        const string brgId = "BRG-003";
        const string targetBatchNo = "BATCH-TARGET";
        const string targetExpDate = "2028-12-31"; // Late expiry
        var targetEd = DateTime.Parse(targetExpDate);
        const decimal adjQty = -10m; // Need 10 units deficit
        const decimal hpp = 1000m;

        var edFallback1 = new DateTime(2026, 6, 1);
        var edFallback2 = new DateTime(2027, 1, 1);

        // Candidates returned in non-FEFO order
        _legacyReadMock.Setup(x => x.ListBalancesAtLocation(brgId, layananId))
            .Returns([
                new LegacyStockBalanceReadModel("ST-TGT", brgId, "DO-TARGET", layananId, targetEd, targetBatchNo, 3m, hpp, new DateTime(2026, 1, 1), "PO-TGT", "TAB"),
                new LegacyStockBalanceReadModel("ST-FB2", brgId, "DO-FB2", layananId, edFallback2, "BATCH-FB2", 10m, hpp, new DateTime(2026, 1, 1), "PO-FB2", "TAB"),
                new LegacyStockBalanceReadModel("ST-FB1", brgId, "DO-FB1", layananId, edFallback1, "BATCH-FB1", 4m, hpp, new DateTime(2026, 1, 1), "PO-FB1", "TAB"),
                new LegacyStockBalanceReadModel("ST-ZERO", brgId, "DO-ZERO", layananId, edFallback1, "BATCH-Z", 0m, hpp, new DateTime(2025, 1, 1), "PO-Z", "TAB")
            ]);

        StockConsequenceDraft? capturedDraft = null;
        _uowMock.Setup(x => x.Commit(It.IsAny<StockConsequenceDraft>()))
            .Callback<StockConsequenceDraft>(d => capturedDraft = d);

        IEnumerable<StockOpnameAdjustmentModel>? capturedAdjustments = null;
        _adjustmentRepoMock.Setup(x => x.Insert(It.IsAny<IEnumerable<StockOpnameAdjustmentModel>>()))
            .Callback<IEnumerable<StockOpnameAdjustmentModel>>(a => capturedAdjustments = a);

        var command = new PostStockAdjustmentConsequenceCommand(
            sessionId,
            layananId,
            [
                new StockAdjustmentItemRequest(brgId, targetBatchNo, targetExpDate, adjQty, hpp, "TAB", "SPV")
            ]);

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.Outcome.Should().Be(PostStockAdjustmentOutcomeEnum.Success);

        _adjustmentRepoMock.Verify(x => x.Insert(It.IsAny<IEnumerable<StockOpnameAdjustmentModel>>()), Times.Once);
        capturedAdjustments.Should().NotBeNull();
        var audit = capturedAdjustments!.Single();
        audit.SessionId.Should().Be(sessionId);
        audit.AdjustmentId.Should().StartWith("AJ").And.HaveLength(10);
        audit.AdjustmentQty.Should().Be(-10m);
        audit.StokMutasiId.Should().Be(string.Empty);
        audit.LegacyBukuId.Should().StartWith("BK").And.HaveLength(10);

        AssertLegacyOnlyDraft(capturedDraft);

        var depletions = capturedDraft!.LegacyOperations.OfType<LegacyStokDepleteWriteOperation>().ToList();
        depletions.Should().HaveCount(3);
        // Preferred first (3 units)
        depletions[0].Request.LegacyStokId.Should().Be("ST-TGT");
        depletions[0].Request.QtyOut.Should().Be(3m);
        // FEFO fallback 1 (earliest ED 2026-06-01, 4 units)
        depletions[1].Request.LegacyStokId.Should().Be("ST-FB1");
        depletions[1].Request.QtyOut.Should().Be(4m);
        // FEFO fallback 2 (next ED 2027-01-01, remaining 3 units)
        depletions[2].Request.LegacyStokId.Should().Be("ST-FB2");
        depletions[2].Request.QtyOut.Should().Be(3m);

        var outBukus = capturedDraft.LegacyOperations.OfType<LegacyOutboundBukuWriteOperation>().ToList();
        outBukus.Should().HaveCount(3);
        outBukus.Sum(x => x.Request.QtyOut).Should().Be(10m);
        outBukus.Should().OnlyContain(outOp =>
            outOp.Request.MovementKindString == "AJ_MIN"
            && outOp.Request.TrsReffId == audit.AdjustmentId);
    }

    [Fact]
    public async Task Handle_DeficitAdjustment_WhenInsufficientStock_ThrowsInvalidOperationException()
    {
        // Arrange
        const string sessionId = "SO-SESSION-INSUFFICIENT";
        const string layananId = "FAR-01";
        const string brgId = "BRG-004";

        _legacyReadMock.Setup(x => x.ListBalancesAtLocation(brgId, layananId))
            .Returns([
                new LegacyStockBalanceReadModel("ST-ONLY", brgId, "DO-1", layananId, new DateTime(2027, 1, 1), "B-1", 4m, 1000m, new DateTime(2026, 1, 1))
            ]);

        var command = new PostStockAdjustmentConsequenceCommand(
            sessionId,
            layananId,
            [
                new StockAdjustmentItemRequest(brgId, "B-1", "2027-01-01", -10m, 1000m, "TAB", "SPV")
            ]);

        // Act
        Func<Task> act = async () => await _sut.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Insufficient stock*Shortfall: 6*");

        _uowMock.Verify(x => x.Commit(It.IsAny<StockConsequenceDraft>()), Times.Never);
        _adjustmentRepoMock.Verify(x => x.Insert(It.IsAny<IEnumerable<StockOpnameAdjustmentModel>>()), Times.Never);
    }

    [Fact]
    public async Task Handle_MultipleDeficitItems_TracksDepletionAcrossItemsInSameCommand()
    {
        // Arrange
        const string sessionId = "SO-SESSION-MULTI-DEFICIT";
        const string layananId = "FAR-01";
        const string brgId = "BRG-005";
        var ed1 = new DateTime(2026, 8, 1);
        var ed2 = new DateTime(2027, 8, 1);

        _legacyReadMock.Setup(x => x.ListBalancesAtLocation(brgId, layananId))
            .Returns([
                new LegacyStockBalanceReadModel("ST-1", brgId, "DO-1", layananId, ed1, "B-A", 5m, 1000m, new DateTime(2026, 1, 1), "PO-1", "TAB"),
                new LegacyStockBalanceReadModel("ST-2", brgId, "DO-2", layananId, ed2, "B-B", 5m, 1200m, new DateTime(2026, 2, 1), "PO-2", "TAB")
            ]);

        StockConsequenceDraft? capturedDraft = null;
        _uowMock.Setup(x => x.Commit(It.IsAny<StockConsequenceDraft>()))
            .Callback<StockConsequenceDraft>(d => capturedDraft = d);

        var command = new PostStockAdjustmentConsequenceCommand(
            sessionId,
            layananId,
            [
                new StockAdjustmentItemRequest(brgId, "B-A", "2026-08-01", -4m, 1000m, "TAB", "SPV"),
                new StockAdjustmentItemRequest(brgId, "B-A", "2026-08-01", -3m, 1000m, "TAB", "SPV")
            ]);

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.Outcome.Should().Be(PostStockAdjustmentOutcomeEnum.Success);
        result.Adjustments.Should().HaveCount(2);
        result.Adjustments.Should().OnlyContain(a => a.StokMutasiId == string.Empty && a.LegacyBukuId.StartsWith("BK"));

        AssertLegacyOnlyDraft(capturedDraft);
        var depletions = capturedDraft!.LegacyOperations.OfType<LegacyStokDepleteWriteOperation>().ToList();
        depletions.Should().HaveCount(3);
        depletions[0].Request.Should().Be(new LegacyStokDepleteRequest("ST-1", 4m));
        depletions[1].Request.Should().Be(new LegacyStokDepleteRequest("ST-1", 1m));
        depletions[2].Request.Should().Be(new LegacyStokDepleteRequest("ST-2", 2m));
    }

    [Fact]
    public async Task Handle_FailureDuringExecution_RollsBackAtomically()
    {
        // Arrange
        const string sessionId = "SO-SESSION-ROLLBACK";
        const string layananId = "FAR-01";
        const string brgId = "BRG-004";

        // UoW failure throws exception
        _uowMock.Setup(x => x.Commit(It.IsAny<StockConsequenceDraft>()))
            .Throws(new InvalidOperationException("Simulated UoW SQL Failure"));

        var command = new PostStockAdjustmentConsequenceCommand(
            sessionId,
            layananId,
            [
                new StockAdjustmentItemRequest(brgId, "BATCH-X", "2027-01-01", 10m, 100m, "TAB", "SPV")
            ]);

        // Act
        Func<Task> act = async () => await _sut.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Simulated UoW SQL Failure");

        // Adjustment repo should NOT have been called after UoW failure
        _adjustmentRepoMock.Verify(x => x.Insert(It.IsAny<IEnumerable<StockOpnameAdjustmentModel>>()), Times.Never);
    }

    [Fact]
    public async Task StockOpnameApprovedEventHandler_TransformsEventAndDispatchesCommand()
    {
        // Arrange
        var mediatorMock = new Mock<IMediator>();
        var eventHandler = new StockOpnameApprovedEventHandler(mediatorMock.Object);

        var domainEvent = new StockOpnameApprovedEvent(
            SessionId: "SESSION-EVT-01",
            LayananId: "LY-01",
            ApprovedBy: "MGR-01",
            ApprovedAt: DateTime.Now,
            Items:
            [
                new StockOpnameApprovedItem("BRG-A", "BATCH-1", "2026-12-31", 5m, 1000m, "TAB"),
                new StockOpnameApprovedItem("BRG-B", "BATCH-2", "2027-06-30", -3m, 2000m, "AMP"),
                new StockOpnameApprovedItem("BRG-C", "BATCH-3", "2027-01-01", 0m, 500m, "BTL") // Zero variance, should be filtered
            ]);

        PostStockAdjustmentConsequenceCommand? capturedCmd = null;
        mediatorMock.Setup(x => x.Send(It.IsAny<PostStockAdjustmentConsequenceCommand>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<PostStockAdjustmentConsequenceResult>, CancellationToken>((cmd, _) =>
                capturedCmd = (PostStockAdjustmentConsequenceCommand)cmd)
            .ReturnsAsync(new PostStockAdjustmentConsequenceResult(PostStockAdjustmentOutcomeEnum.Success, "SESSION-EVT-01", []));

        // Act
        await eventHandler.HandleAsync(domainEvent, CancellationToken.None);

        // Assert
        mediatorMock.Verify(x => x.Send(It.IsAny<PostStockAdjustmentConsequenceCommand>(), It.IsAny<CancellationToken>()), Times.Once);
        capturedCmd.Should().NotBeNull();
        capturedCmd!.SessionId.Should().Be("SESSION-EVT-01");
        capturedCmd.LayananId.Should().Be("LY-01");
        capturedCmd.Items.Should().HaveCount(2); // Only non-zero variance items

        var itemA = capturedCmd.Items.Single(x => x.BrgId == "BRG-A");
        itemA.AdjustmentQty.Should().Be(5m);
        itemA.ExecutedBy.Should().Be("MGR-01");

        var itemB = capturedCmd.Items.Single(x => x.BrgId == "BRG-B");
        itemB.AdjustmentQty.Should().Be(-3m);
        itemB.ExecutedBy.Should().Be("MGR-01");
    }
}
