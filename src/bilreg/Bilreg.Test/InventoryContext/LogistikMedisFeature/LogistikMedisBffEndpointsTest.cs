using System.Data;
using System.Data.SqlClient;
using System.Reflection;
using Bilreg.Api.Controllers.InventoryContext.LogistikMedisFeature;
using Bilreg.Application.InventoryContext.LogistikMedisFeature;
using Bilreg.Application.InventoryContext.LogistikMedisFeature.UseCases;
using Bilreg.Application.InventoryContext.MutasiFeature;
using Bilreg.Application.InventoryContext.RequestStokFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Nuna.Lib.ActionResultHelper;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.InventoryContext.LogistikMedisFeature;

public class LogistikMedisBffEndpointsTest
{
    private readonly Mock<ILogistikMedisBffDal> _bffDalMock = new();
    private readonly Mock<IOrderMutasiRepo> _orderMutasiRepoMock = new();
    private readonly Mock<ISqlDatabase> _sqlDatabaseMock = new();
    private readonly Mock<ITglJamProvider> _tglJamProviderMock = new();

    [Fact]
    public async Task IncomingOrderMutasiList_BatchLoadsItemsAndStok_SortsCitoFirst_AndComputesBackorder()
    {
        // ARRANGE
        _bffDalMock.Setup(x => x.ListIncomingOrderMutasiActive("GD01")).Returns(
        [
            new LogistikMedisOrderMutasiHeaderRowDto(
                "OM-RUTIN-OLD", new DateTime(2026, 11, 20, 8, 0, 0),
                OrderMutasiStateEnum.Approved, OrderMutasiPriorityEnum.Rutin,
                "LY01", "Poli Anak", "GD01", "Gudang Farmasi", "Rutin lama", "USR1"),
            new LogistikMedisOrderMutasiHeaderRowDto(
                "OM-CITO", new DateTime(2026, 11, 22, 10, 0, 0),
                OrderMutasiStateEnum.PartiallyFulfilled, OrderMutasiPriorityEnum.Cito,
                "LY02", "IGD", "GD01", "Gudang Farmasi", "Urgent", "USR2"),
            new LogistikMedisOrderMutasiHeaderRowDto(
                "OM-ZERO-SISA", new DateTime(2026, 11, 21, 9, 0, 0),
                OrderMutasiStateEnum.PartiallyFulfilled, OrderMutasiPriorityEnum.Rutin,
                "LY03", "Poli Bedah", "GD01", "Gudang Farmasi", "Sudah habis", "USR3"),
        ]);

        _bffDalMock.Setup(x => x.ListIncomingOrderMutasiHistory("GD01", It.IsAny<DateTime>(), It.IsAny<DateTime>())).Returns(
        [
            new LogistikMedisOrderMutasiHeaderRowDto(
                "OM-FC", new DateTime(2026, 11, 19, 14, 0, 0),
                OrderMutasiStateEnum.ForceClosed, OrderMutasiPriorityEnum.Rutin,
                "LY01", "Poli Anak", "GD01", "Gudang Farmasi", "Note awal", "USR1", "Stok gudang kosong"),
        ]);

        _bffDalMock.Setup(x => x.ListOrderMutasiItems(It.IsAny<IEnumerable<string>>())).Returns(
        [
            new LogistikMedisOrderMutasiItemRowDto("OM-RUTIN-OLD", 1, "BRG01", "Paracetamol", 2m, 20m, 0m, "TAB", "Tablet"),
            new LogistikMedisOrderMutasiItemRowDto("OM-CITO", 1, "BRG02", "Amoxicillin", 1m, 30m, 10m, "TAB", "Tablet"),
            new LogistikMedisOrderMutasiItemRowDto("OM-ZERO-SISA", 1, "BRG01", "Paracetamol", 0m, 10m, 10m, "TAB", "Tablet"),
            new LogistikMedisOrderMutasiItemRowDto("OM-FC", 1, "BRG03", "Spuit 3cc", 0m, 50m, 20m, "PCS", "Pieces"),
        ]);

        _bffDalMock.Setup(x => x.ListStokSaldoBatch(It.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { "GD01" }))))
            .Returns(
            [
                new LogistikMedisStokSaldoBatchRowDto("GD01", "BRG01", 100m),
                new LogistikMedisStokSaldoBatchRowDto("GD01", "BRG02", 15m),
            ]);

        var sut = new LogistikMedisIncomingOrderMutasiListHandler(_bffDalMock.Object);

        // ACT
        var result = await sut.Handle(
            new LogistikMedisIncomingOrderMutasiListQuery("GD01", "2026-11-01", "2026-11-27"),
            CancellationToken.None);

        // ASSERT
        result.ActiveQueue.Should().HaveCount(2);
        result.ActiveQueue[0].OrderMutasiId.Should().Be("OM-CITO");
        result.ActiveQueue[0].TotalSisaBackorder.Should().Be(20m);
        result.ActiveQueue[0].ListItem[0].SisaBackorder.Should().Be(20m);
        result.ActiveQueue[0].ListItem[0].StokTersediaPenyedia.Should().Be(15m);

        result.ActiveQueue[1].OrderMutasiId.Should().Be("OM-RUTIN-OLD");
        result.ActiveQueue[1].ListItem[0].StokTersediaPenyedia.Should().Be(100m);

        result.HistoryList.Should().HaveCount(1);
        result.HistoryList[0].OrderMutasiId.Should().Be("OM-FC");
        result.HistoryList[0].DecisionReason.Should().Be("Stok gudang kosong");

        _bffDalMock.Verify(x => x.ListOrderMutasiItems(It.IsAny<IEnumerable<string>>()), Times.Once);
        _bffDalMock.Verify(x => x.ListStokSaldoBatch(It.IsAny<IEnumerable<string>>()), Times.Once);
    }

    [Fact]
    public async Task IncomingOrderMutasiList_WhenEmpty_SkipsBatchQueries()
    {
        _bffDalMock.Setup(x => x.ListIncomingOrderMutasiActive("GD01")).Returns([]);
        _bffDalMock.Setup(x => x.ListIncomingOrderMutasiHistory("GD01", It.IsAny<DateTime>(), It.IsAny<DateTime>())).Returns([]);

        var sut = new LogistikMedisIncomingOrderMutasiListHandler(_bffDalMock.Object);

        var result = await sut.Handle(
            new LogistikMedisIncomingOrderMutasiListQuery("GD01", "2026-11-01", "2026-11-27"),
            CancellationToken.None);

        result.ActiveQueue.Should().BeEmpty();
        result.HistoryList.Should().BeEmpty();
        _bffDalMock.Verify(x => x.ListOrderMutasiItems(It.IsAny<IEnumerable<string>>()), Times.Never);
        _bffDalMock.Verify(x => x.ListStokSaldoBatch(It.IsAny<IEnumerable<string>>()), Times.Never);
    }

    [Fact]
    public async Task ApprovalQueue_BatchLoadsMinMaxAndStok_ComputesSaranQty_AndSortsCitoFirst()
    {
        // ARRANGE
        IEnumerable<string>? capturedFilter = null;
        _bffDalMock
            .Setup(x => x.ListApprovalQueuePending(It.IsAny<IEnumerable<string>>(), false))
            .Callback<IEnumerable<string>, bool>((ids, _) => capturedFilter = ids.ToList())
            .Returns(
            [
                new LogistikMedisOrderMutasiHeaderRowDto(
                    "OM-RUTIN", new DateTime(2026, 11, 20, 8, 0, 0),
                    OrderMutasiStateEnum.Submitted, OrderMutasiPriorityEnum.Rutin,
                    "LY01", "Poli Anak", "GD01", "Gudang Farmasi", "Stok menipis", "USR1"),
                new LogistikMedisOrderMutasiHeaderRowDto(
                    "OM-CITO", new DateTime(2026, 11, 22, 9, 0, 0),
                    OrderMutasiStateEnum.Submitted, OrderMutasiPriorityEnum.Cito,
                    "LY02", "IGD", "GD01", "Gudang Farmasi", "Cito IGD", "USR2"),
            ]);

        _bffDalMock
            .Setup(x => x.ListApprovalQueueHistory(It.IsAny<IEnumerable<string>>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), false))
            .Returns(
            [
                new LogistikMedisOrderMutasiHeaderRowDto(
                    "OM-REJ", new DateTime(2026, 11, 18, 11, 0, 0),
                    OrderMutasiStateEnum.Rejected, OrderMutasiPriorityEnum.Rutin,
                    "LY01", "Poli Anak", "GD01", "Gudang Farmasi", "Note asli", "USR1",
                    DecisionReason: "Melebihi batas maksimal",
                    RejectionUserId: "SPV01",
                    RejectionDate: new DateTime(2026, 11, 18, 12, 0, 0)),
            ]);

        _bffDalMock.Setup(x => x.ListOrderMutasiItems(It.IsAny<IEnumerable<string>>())).Returns(
        [
            new LogistikMedisOrderMutasiItemRowDto("OM-RUTIN", 1, "BRG01", "Paracetamol", 5m, 50m, 0m, "TAB", "Tablet"),
            new LogistikMedisOrderMutasiItemRowDto("OM-CITO", 1, "BRG02", "Amoxicillin", 2m, 40m, 0m, "TAB", "Tablet"),
            new LogistikMedisOrderMutasiItemRowDto("OM-REJ", 1, "BRG01", "Paracetamol", 10m, 100m, 0m, "TAB", "Tablet"),
        ]);

        _bffDalMock.Setup(x => x.ListBarangLayananBatch(It.IsAny<IEnumerable<string>>())).Returns(
        [
            new LogistikMedisBarangLayananBatchRowDto("LY01", "BRG01", 10m, 40m),
            new LogistikMedisBarangLayananBatchRowDto("LY02", "BRG02", 5m, 30m),
        ]);

        _bffDalMock.Setup(x => x.ListStokSaldoBatch(It.IsAny<IEnumerable<string>>())).Returns(
        [
            new LogistikMedisStokSaldoBatchRowDto("LY01", "BRG01", 12m),
        ]);

        var sut = new LogistikMedisApprovalQueueHandler(_bffDalMock.Object);

        // ACT
        var result = await sut.Handle(
            new LogistikMedisApprovalQueueQuery("2026-11-01", "2026-11-27", "LY01, LY02, LY01"),
            CancellationToken.None);

        // ASSERT
        capturedFilter.Should().BeEquivalentTo(["LY01", "LY02"]);

        result.PendingList.Should().HaveCount(2);
        result.PendingList[0].OrderMutasiId.Should().Be("OM-CITO");
        result.PendingList[0].ListItem[0].StokCurrent.Should().Be(2m); // fallback to snapshot
        result.PendingList[0].ListItem[0].MinStok.Should().Be(5m);
        result.PendingList[0].ListItem[0].MaxStok.Should().Be(30m);
        result.PendingList[0].ListItem[0].SaranQty.Should().Be(28m);

        result.PendingList[1].OrderMutasiId.Should().Be("OM-RUTIN");
        result.PendingList[1].ListItem[0].StokCurrent.Should().Be(12m); // live tb_stok
        result.PendingList[1].ListItem[0].SaranQty.Should().Be(28m); // 40 - 12

        result.CompletedList.Should().HaveCount(1);
        result.CompletedList[0].OrderMutasiId.Should().Be("OM-REJ");
        result.CompletedList[0].DecisionReason.Should().Be("Melebihi batas maksimal");
        result.CompletedList[0].RejectionUserId.Should().Be("SPV01");
        result.CompletedList[0].RejectionDate.Should().Be("2026-11-18 12:00:00");

        _bffDalMock.Verify(x => x.ListOrderMutasiItems(It.IsAny<IEnumerable<string>>()), Times.Once);
        _bffDalMock.Verify(x => x.ListBarangLayananBatch(It.IsAny<IEnumerable<string>>()), Times.Once);
        _bffDalMock.Verify(x => x.ListStokSaldoBatch(It.IsAny<IEnumerable<string>>()), Times.Once);
    }

    [Fact]
    public async Task ApprovalQueue_ScopedSingleService_PassesOnlyThatServiceToDal()
    {
        _bffDalMock.Setup(x => x.ListApprovalQueuePending(
            It.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { "LY01" })), false)).Returns([]);
        _bffDalMock.Setup(x => x.ListApprovalQueueHistory(
            It.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { "LY01" })),
            It.IsAny<DateTime>(), It.IsAny<DateTime>(), false)).Returns([]);

        var sut = new LogistikMedisApprovalQueueHandler(_bffDalMock.Object);

        var result = await sut.Handle(
            new LogistikMedisApprovalQueueQuery("2026-11-01", "2026-11-27", "LY01"),
            CancellationToken.None);

        result.PendingList.Should().BeEmpty();
        result.CompletedList.Should().BeEmpty();
        _bffDalMock.Verify(x => x.ListApprovalQueuePending(
            It.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { "LY01" })), false), Times.Once);
        _bffDalMock.Verify(x => x.ListApprovalQueueHistory(
            It.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { "LY01" })),
            It.IsAny<DateTime>(), It.IsAny<DateTime>(), false), Times.Once);
    }

    [Fact]
    public async Task ApprovalQueue_ScopedMultipleServices_PassesAllDistinctServicesToDal()
    {
        _bffDalMock.Setup(x => x.ListApprovalQueuePending(
            It.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { "LY01", "LY02" })), false)).Returns([]);
        _bffDalMock.Setup(x => x.ListApprovalQueueHistory(
            It.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { "LY01", "LY02" })),
            It.IsAny<DateTime>(), It.IsAny<DateTime>(), false)).Returns([]);

        var sut = new LogistikMedisApprovalQueueHandler(_bffDalMock.Object);

        var result = await sut.Handle(
            new LogistikMedisApprovalQueueQuery("2026-11-01", "2026-11-27", "LY01, LY02, LY01"),
            CancellationToken.None);

        result.PendingList.Should().BeEmpty();
        result.CompletedList.Should().BeEmpty();
        _bffDalMock.Verify(x => x.ListApprovalQueuePending(
            It.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { "LY01", "LY02" })), false), Times.Once);
        _bffDalMock.Verify(x => x.ListApprovalQueueHistory(
            It.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { "LY01", "LY02" })),
            It.IsAny<DateTime>(), It.IsAny<DateTime>(), false), Times.Once);
    }

    [Fact]
    public async Task ApprovalQueue_EmptyScopedServices_ReturnsEmptyWithoutDalCall()
    {
        var sut = new LogistikMedisApprovalQueueHandler(_bffDalMock.Object);

        var result = await sut.Handle(
            new LogistikMedisApprovalQueueQuery("2026-11-01", "2026-11-27", "   "),
            CancellationToken.None);

        result.PendingList.Should().BeEmpty();
        result.CompletedList.Should().BeEmpty();
        _bffDalMock.Verify(x => x.ListApprovalQueuePending(
            It.IsAny<IEnumerable<string>>(), It.IsAny<bool>()), Times.Never);
        _bffDalMock.Verify(x => x.ListApprovalQueueHistory(
            It.IsAny<IEnumerable<string>>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public async Task ApprovalQueue_InvalidScope_ReturnsEmptyWithoutDalCall()
    {
        var sut = new LogistikMedisApprovalQueueHandler(_bffDalMock.Object);

        var result = await sut.Handle(
            new LogistikMedisApprovalQueueQuery(
                "2026-11-01", "2026-11-27", "LY01", (LogistikMedisApprovalQueueScope)999),
            CancellationToken.None);

        result.PendingList.Should().BeEmpty();
        result.CompletedList.Should().BeEmpty();
        _bffDalMock.Verify(x => x.ListApprovalQueuePending(
            It.IsAny<IEnumerable<string>>(), It.IsAny<bool>()), Times.Never);
        _bffDalMock.Verify(x => x.ListApprovalQueueHistory(
            It.IsAny<IEnumerable<string>>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public async Task ApprovalQueue_AuthorizedAllServices_PassesUnfilteredFlagToDal()
    {
        _bffDalMock.Setup(x => x.ListApprovalQueuePending(
            It.Is<IEnumerable<string>>(ids => !ids.Any()), true)).Returns([]);
        _bffDalMock.Setup(x => x.ListApprovalQueueHistory(
            It.Is<IEnumerable<string>>(ids => !ids.Any()),
            It.IsAny<DateTime>(), It.IsAny<DateTime>(), true)).Returns([]);

        var sut = new LogistikMedisApprovalQueueHandler(_bffDalMock.Object);

        var result = await sut.Handle(
            new LogistikMedisApprovalQueueQuery(
                "2026-11-01", "2026-11-27", null,
                LogistikMedisApprovalQueueScope.AllServices, true),
            CancellationToken.None);

        result.PendingList.Should().BeEmpty();
        result.CompletedList.Should().BeEmpty();
        _bffDalMock.Verify(x => x.ListApprovalQueuePending(
            It.Is<IEnumerable<string>>(ids => !ids.Any()), true), Times.Once);
        _bffDalMock.Verify(x => x.ListApprovalQueueHistory(
            It.Is<IEnumerable<string>>(ids => !ids.Any()),
            It.IsAny<DateTime>(), It.IsAny<DateTime>(), true), Times.Once);
    }

    [Fact]
    public async Task ApprovalQueue_UnauthorizedAllServices_ReturnsEmptyWithoutDalCall()
    {
        var sut = new LogistikMedisApprovalQueueHandler(_bffDalMock.Object);

        var result = await sut.Handle(
            new LogistikMedisApprovalQueueQuery(
                "2026-11-01", "2026-11-27", null,
                LogistikMedisApprovalQueueScope.AllServices, false),
            CancellationToken.None);

        result.PendingList.Should().BeEmpty();
        result.CompletedList.Should().BeEmpty();
        _bffDalMock.Verify(x => x.ListApprovalQueuePending(
            It.IsAny<IEnumerable<string>>(), It.IsAny<bool>()), Times.Never);
        _bffDalMock.Verify(x => x.ListApprovalQueueHistory(
            It.IsAny<IEnumerable<string>>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public async Task ApproveCommand_WithAdjustments_RemovesOmittedUpdatesQtyApprovesAndSavesAtomically()
    {
        // ARRANGE
        var businessNow = new DateTime(2026, 11, 27, 10, 30, 0);
        _tglJamProviderMock.Setup(x => x.Now).Returns(businessNow);

        var order = CreateSubmittedOrder("OM-01",
            ("BRG01", 20m),
            ("BRG02", 10m));

        _orderMutasiRepoMock
            .Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM-01")))
            .Returns(MayBe.From(order));

        _sqlDatabaseMock
            .Setup(x => x.ExecuteTransaction(It.IsAny<Action<SqlConnection, SqlTransaction>>()))
            .Callback<Action<SqlConnection, SqlTransaction>>(act => act(null!, null!));

        var sut = new LogistikMedisOrderMutasiApproveHandler(
            _orderMutasiRepoMock.Object,
            _sqlDatabaseMock.Object,
            _tglJamProviderMock.Object);

        // ACT
        var res = await sut.Handle(
            new LogistikMedisOrderMutasiApproveCommand(
                "OM-01",
                "SPV01",
                [new LogistikMedisOrderMutasiApproveItemRequest("BRG01", 15m)]),
            CancellationToken.None);

        // ASSERT
        res.State.Should().Be("Approved");
        res.TotalItem.Should().Be(1);
        res.TotalQty.Should().Be(15m);

        order.State.Should().Be(OrderMutasiStateEnum.Approved);
        order.Approval.UserId.Should().Be("SPV01");
        order.Approval.Timestamp.Should().Be(businessNow);
        order.ListItem.Should().HaveCount(1);
        order.ListItem.First().Brg.BrgId.Should().Be("BRG01");
        order.ListItem.First().Qty.Should().Be(15m);

        _sqlDatabaseMock.Verify(x => x.ExecuteTransaction(It.IsAny<Action<SqlConnection, SqlTransaction>>()), Times.Once);
        _orderMutasiRepoMock.Verify(
            x => x.SaveChanges(order, It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()),
            Times.Once);
    }

    [Fact]
    public async Task ApproveCommand_WithEmptyItemsList_ThrowsInvalidOperationException()
    {
        var order = CreateSubmittedOrder("OM-01", ("BRG01", 20m));
        _orderMutasiRepoMock
            .Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM-01")))
            .Returns(MayBe.From(order));

        var sut = new LogistikMedisOrderMutasiApproveHandler(
            _orderMutasiRepoMock.Object,
            _sqlDatabaseMock.Object,
            _tglJamProviderMock.Object);

        var act = async () => await sut.Handle(
            new LogistikMedisOrderMutasiApproveCommand("OM-01", "SPV01", []),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _sqlDatabaseMock.Verify(x => x.ExecuteTransaction(It.IsAny<Action<SqlConnection, SqlTransaction>>()), Times.Never);
    }

    [Fact]
    public async Task ApproveCommand_WithZeroQty_ThrowsArgumentException()
    {
        var order = CreateSubmittedOrder("OM-01", ("BRG01", 20m));
        _orderMutasiRepoMock
            .Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM-01")))
            .Returns(MayBe.From(order));

        var sut = new LogistikMedisOrderMutasiApproveHandler(
            _orderMutasiRepoMock.Object,
            _sqlDatabaseMock.Object,
            _tglJamProviderMock.Object);

        var act = async () => await sut.Handle(
            new LogistikMedisOrderMutasiApproveCommand(
                "OM-01",
                "SPV01",
                [new LogistikMedisOrderMutasiApproveItemRequest("BRG01", 0m)]),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task LogistikMedisController_ExposesAuthorizeAndDelegatesNewEndpointsToMediator()
    {
        // Controller-level [Authorize] check
        typeof(LogistikMedisController).GetCustomAttribute<AuthorizeAttribute>().Should().NotBeNull();

        var mediatorMock = new Mock<IMediator>();
        mediatorMock
            .Setup(x => x.Send(It.IsAny<LogistikMedisIncomingOrderMutasiListQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LogistikMedisIncomingOrderMutasiListResponse([], []));
        mediatorMock
            .Setup(x => x.Send(It.IsAny<LogistikMedisApprovalQueueQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LogistikMedisApprovalQueueResponse([], []));
        mediatorMock
            .Setup(x => x.Send(It.IsAny<LogistikMedisOrderMutasiApproveCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LogistikMedisOrderMutasiApproveResponse("OM-01", "Approved", 1, 10m));
        mediatorMock
            .Setup(x => x.Send(It.IsAny<LogistikMedisCrossUnitStockQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LogistikMedisCrossUnitStockResponse([]));

        var controller = new LogistikMedisController(mediatorMock.Object);

        var res1 = await controller.ListIncomingOrderMutasi("GD01", "2026-11-01", "2026-11-27");
        res1.Should().BeOfType<OkObjectResult>();

        var res2 = await controller.ListApprovalQueue("2026-11-01", "2026-11-27", "LY01,LY02");
        res2.Should().BeOfType<OkObjectResult>();

        var res3 = await controller.ApproveOrderMutasiWithAdjustments(
            new LogistikMedisOrderMutasiApproveCommand("OM-01", "SPV01"));
        res3.Should().BeOfType<OkObjectResult>();

        var res4 = await controller.StokLintasUnit("BRG01, BRG02, BRG01", "LY01");
        res4.Should().BeOfType<OkObjectResult>();
        mediatorMock.Verify(
            x => x.Send(
                It.Is<LogistikMedisCrossUnitStockQuery>(q =>
                    q.BrgIds.SequenceEqual(new[] { "BRG01", "BRG02" }) &&
                    q.ExcludeLayananId == "LY01"),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task LogistikMedisController_StokKanvas_ForwardsOptionalGroupRekDkToMediator()
    {
        var mediatorMock = new Mock<IMediator>();
        mediatorMock
            .Setup(x => x.Send(It.IsAny<LogistikMedisStokKanvasQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<LogistikMedisStokKanvasResponse>());

        var controller = new LogistikMedisController(mediatorMock.Object);

        var resWithoutGroup = await controller.StokKanvas("LY01");
        resWithoutGroup.Should().BeOfType<OkObjectResult>();

        var resWithGroup = await controller.StokKanvas("LY01", "spuit", "BHP");
        resWithGroup.Should().BeOfType<OkObjectResult>();

        mediatorMock.Verify(
            x => x.Send(
                It.Is<LogistikMedisStokKanvasQuery>(q =>
                    q.LayananId == "LY01" &&
                    q.Keyword == null &&
                    q.GroupRekDk == null),
                It.IsAny<CancellationToken>()),
            Times.Once);

        mediatorMock.Verify(
            x => x.Send(
                It.Is<LogistikMedisStokKanvasQuery>(q =>
                    q.LayananId == "LY01" &&
                    q.Keyword == "spuit" &&
                    q.GroupRekDk == "BHP"),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task StokKanvasEndpoint_WithGroupRekDkBhp_ReturnsOnlyBhp_AndWithoutGroupRekDk_ReturnsAllCategories()
    {
        _bffDalMock.Setup(x => x.ListStokBatch("LY01")).Returns(
        [
            new LogistikMedisStokBatchRowDto("OBT-001", "Paracetamol 500mg", "TAB", "Tablet", "OBT", "B1", "2027-01-01", 500m, 10m),
            new LogistikMedisStokBatchRowDto("BHP-001", "Spuit 3cc", "PCS", "Pieces", "BHP", "B2", "2027-02-01", 1000m, 20m),
            new LogistikMedisStokBatchRowDto("ATK-001", "Kertas Thermal", "ROL", "Roll", "ATK", "", "3000-01-01", 12000m, 5m),
        ]);
        _bffDalMock.Setup(x => x.ListBarangLayanan("LY01")).Returns([]);
        _bffDalMock.Setup(x => x.ListPendingOrderQty("LY01")).Returns([]);
        _bffDalMock.Setup(x => x.ListIncomingMutasiQty("LY01")).Returns([]);

        var handler = new LogistikMedisStokKanvasHandler(_bffDalMock.Object);
        var mediatorMock = new Mock<IMediator>();
        mediatorMock
            .Setup(x => x.Send(It.IsAny<LogistikMedisStokKanvasQuery>(), It.IsAny<CancellationToken>()))
            .Returns((LogistikMedisStokKanvasQuery q, CancellationToken ct) => handler.Handle(q, ct));

        var controller = new LogistikMedisController(mediatorMock.Object);

        var bhpResult = await controller.StokKanvas("LY01", groupRekDk: "BHP");
        var bhpOk = bhpResult.Should().BeOfType<OkObjectResult>().Subject;
        var bhpJsend = bhpOk.Value.Should().BeOfType<JSendOk>().Subject;
        var bhpItems = ((IEnumerable<LogistikMedisStokKanvasResponse>)bhpJsend.data!).ToList();
        bhpItems.Should().ContainSingle(x => x.BrgId == "BHP-001" && x.GroupRekDkId == "BHP");

        var allResult = await controller.StokKanvas("LY01");
        var allOk = allResult.Should().BeOfType<OkObjectResult>().Subject;
        var allJsend = allOk.Value.Should().BeOfType<JSendOk>().Subject;
        var allItems = ((IEnumerable<LogistikMedisStokKanvasResponse>)allJsend.data!).ToList();
        allItems.Select(x => x.GroupRekDkId).Should().BeEquivalentTo(["OBT", "BHP", "ATK"]);
    }

    [Fact]
    public async Task ApproveOrderMutasiWithAdjustments_NotifiesRequestStokRefresh()
    {
        var order = CreateSubmittedOrder("OM-01", ("BRG01", 10m));
        _orderMutasiRepoMock
            .Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM-01")))
            .Returns(MayBe.From(order));

        var notifierMock = new Mock<IRequestStokRefreshNotifier>();
        var sut = new LogistikMedisOrderMutasiApproveHandler(
            _orderMutasiRepoMock.Object,
            refreshNotifier: notifierMock.Object);

        var response = await sut.Handle(
            new LogistikMedisOrderMutasiApproveCommand("OM-01", "SPV01"),
            CancellationToken.None);

        response.State.Should().Be("Approved");
        notifierMock.Verify(
            x => x.NotifyRefreshAsync("LY01", "OrderMutasiApprove", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    private static OrderMutasiModel CreateSubmittedOrder(string id, params (string BrgId, decimal Qty)[] items)
    {
        var orderItems = items.Select((x, idx) => new OrderMutasiItemModel(
            noUrut: idx + 1,
            brg: new BrgReff(x.BrgId, $"Barang {x.BrgId}"),
            qty: x.Qty,
            satuan: new SatuanType("TAB", "Tablet"),
            stokCurrent: 5m)).ToList();

        return new OrderMutasiModel(
            orderMutasiId: id,
            orderMutasiDate: new DateTime(2026, 11, 25, 8, 0, 0),
            state: OrderMutasiStateEnum.Submitted,
            layananOrder: new LayananReff("LY01", "Poli Anak"),
            layananTujuan: new LayananReff("GD01", "Gudang Farmasi"),
            approval: ApprovalType.Default,
            rejection: ApprovalType.Default,
            orderNote: "Stok menipis",
            auditTrail: AuditTrailType.Create("USR1", new DateTime(2026, 11, 25, 8, 0, 0)),
            listItem: orderItems,
            priority: OrderMutasiPriorityEnum.Rutin);
    }
}
