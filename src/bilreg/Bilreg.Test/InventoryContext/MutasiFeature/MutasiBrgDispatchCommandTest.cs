using Bilreg.Application.InventoryContext.MutasiFeature;
using Bilreg.Application.InventoryContext.MutasiFeature.UseCases;
using Bilreg.Application.InventoryContext.RequestStokFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature.UseCases;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using Bilreg.Domain.InventoryContext.StockLedgerFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using MediatR;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.InventoryContext.MutasiFeature;

public class MutasiBrgDispatchCommandTest
{
    private readonly Mock<IMutasiBrgRepo> _mutasiBrgRepoMock = new();
    private readonly Mock<IMediator> _mediatorMock = new();
    private readonly Mock<IOrderMutasiRepo> _orderMutasiRepoMock = new();
    private readonly Mock<ITglJamProvider> _tglJamProviderMock = new();

    public MutasiBrgDispatchCommandTest()
    {
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<PostStockTransferConsequenceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PostStockTransferConsequenceResult(
                PostStockTransferOutcomeEnum.Success, [], 0m, string.Empty, string.Empty, string.Empty));
        _tglJamProviderMock.Setup(x => x.Now).Returns(new DateTime(2026, 11, 26, 10, 0, 0));
    }

    private MutasiBrgDispatchHandler CreateSut() =>
        new(
            _mutasiBrgRepoMock.Object,
            _mediatorMock.Object,
            _orderMutasiRepoMock.Object,
            _tglJamProviderMock.Object);

    private static MutasiBrgModel CreateDraftMutasi(
        string id = "MT2600001A",
        string orderMutasiId = "",
        decimal qty = 10m)
    {
        var mutasi = MutasiBrgModel.Create(
            id,
            DateTime.Now,
            new LayananReff("L01", "Apotek Asal"),
            new LayananReff("L02", "Poli Tujuan"),
            orderMutasiId: orderMutasiId,
            dispatchNote: "Test Dispatch",
            userId: "USER01");

        mutasi.AddItem(MutasiBrgItemModel.Create(
            1,
            new BrgReff("B001", "Paracetamol 500mg"),
            batchNo: "BATCH-01",
            expiredDate: "2026-12-31",
            qtyKirim: qty,
            satuan: new SatuanType("STR", "Strip")));

        return mutasi;
    }

    [Fact]
    public async Task Handle_Success_ShouldDispatchMutasi_AndCallStockDeduction_AndSaveChanges()
    {
        // Arrange
        var mutasi = CreateDraftMutasi("MT2600001A");
        _mutasiBrgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600001A")))
            .Returns(MayBe.From(mutasi));

        var sut = CreateSut();
        var command = new MutasiBrgDispatchCommand("MT2600001A", "USER_DISPATCH");

        // Act
        await sut.Handle(command, CancellationToken.None);

        // Assert
        mutasi.State.Should().Be(MutasiBrgStateEnum.Dispatched);
        mutasi.IssuerUserId.Should().Be("USER_DISPATCH");
        mutasi.MutasiBrgDate.Should().Be(new DateTime(2026, 11, 26, 10, 0, 0));
        _mediatorMock.Verify(x => x.Send(
            It.Is<PostStockTransferConsequenceCommand>(c =>
                c.BrgId == "B001" &&
                c.Qty == 10m &&
                c.SourceLayananId == "L01" &&
                c.DestLayananId == InventoryLocationIds.LogisticsTransitLayananId &&
                c.TrsReffId == "MT2600001A" &&
                c.TglMutasi == new DateTime(2026, 11, 26, 10, 0, 0) &&
                c.UserId == "USER_DISPATCH" &&
                c.TglEd == new DateTime(2026, 12, 31) &&
                c.NoBatch == "BATCH-01" &&
                c.StrictBatchFilter),
            It.IsAny<CancellationToken>()), Times.Once);
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(mutasi), Times.Once);
    }

    [Fact]
    public async Task Handle_Success_WithOrderMutasi_WhenItemsFullyFulfilled_ShouldCompleteOrderMutasi()
    {
        // Arrange
        const string omId = "OM01";
        var mutasi = CreateDraftMutasi("MT2600001A", orderMutasiId: omId, qty: 10m);

        var orderItem = new OrderMutasiItemModel(1, new BrgReff("B001", "Paracetamol 500mg"), 10m, new SatuanType("STR", "Strip"));
        var orderMutasi = OrderMutasiModel.Create(
            LayananType.Default with { LayananId = "L02", LayananName = "Poli Tujuan" },
            LayananType.Default with { LayananId = "L01", LayananName = "Apotek Asal" },
            "Order note",
            "USER_REQ",
            [orderItem]);

        orderMutasi.Submit(new LayananReff("L01", "Apotek Asal"), "USER_REQ");
        orderMutasi.Approve("USER_APPROVER");

        _mutasiBrgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600001A")))
            .Returns(MayBe.From(mutasi));

        _orderMutasiRepoMock
            .Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == omId)))
            .Returns(MayBe.From(orderMutasi));

        var sut = CreateSut();
        var command = new MutasiBrgDispatchCommand("MT2600001A", "USER_DISPATCH");

        // Act
        await sut.Handle(command, CancellationToken.None);

        // Assert
        mutasi.State.Should().Be(MutasiBrgStateEnum.Dispatched);
        orderMutasi.State.Should().Be(OrderMutasiStateEnum.Completed);
        orderMutasi.ListItem.First().QtyTerpenuhi.Should().Be(10m);
        orderMutasi.ListItem.First().SisaBackorder.Should().Be(0m);
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(orderMutasi), Times.Once);
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(mutasi), Times.Once);
    }

    [Fact]
    public async Task Handle_Success_WithOrderMutasi_WhenItemsPartiallyFulfilled_ShouldTransitionToPartiallyFulfilled_AndCompleteOnSecondDispatch()
    {
        // Arrange
        const string omId = "OM01";
        var mutasi1 = CreateDraftMutasi("MT2600001A", orderMutasiId: omId, qty: 4m); // stage 1: 4 of 10
        var mutasi2 = CreateDraftMutasi("MT2600002A", orderMutasiId: omId, qty: 6m); // stage 2: 6 of 10

        var orderItem = new OrderMutasiItemModel(1, new BrgReff("B001", "Paracetamol 500mg"), 10m, new SatuanType("STR", "Strip")); // 10 requested
        var orderMutasi = OrderMutasiModel.Create(
            LayananType.Default with { LayananId = "L02", LayananName = "Poli Tujuan" },
            LayananType.Default with { LayananId = "L01", LayananName = "Apotek Asal" },
            "Order note",
            "USER_REQ",
            [orderItem]);

        orderMutasi.Submit(new LayananReff("L01", "Apotek Asal"), "USER_REQ");
        orderMutasi.Approve("USER_APPROVER");

        _mutasiBrgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600001A")))
            .Returns(MayBe.From(mutasi1));
        _mutasiBrgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600002A")))
            .Returns(MayBe.From(mutasi2));

        _orderMutasiRepoMock
            .Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == omId)))
            .Returns(MayBe.From(orderMutasi));

        var sut = CreateSut();

        // Act Stage 1
        await sut.Handle(new MutasiBrgDispatchCommand("MT2600001A", "USER_DISPATCH"), CancellationToken.None);

        // Assert Stage 1
        mutasi1.State.Should().Be(MutasiBrgStateEnum.Dispatched);
        orderMutasi.State.Should().Be(OrderMutasiStateEnum.PartiallyFulfilled);
        orderMutasi.ListItem.First().QtyTerpenuhi.Should().Be(4m);
        orderMutasi.ListItem.First().SisaBackorder.Should().Be(6m);

        // Act Stage 2
        await sut.Handle(new MutasiBrgDispatchCommand("MT2600002A", "USER_DISPATCH"), CancellationToken.None);

        // Assert Stage 2
        mutasi2.State.Should().Be(MutasiBrgStateEnum.Dispatched);
        orderMutasi.State.Should().Be(OrderMutasiStateEnum.Completed);
        orderMutasi.ListItem.First().QtyTerpenuhi.Should().Be(10m);
        orderMutasi.ListItem.First().SisaBackorder.Should().Be(0m);
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(orderMutasi), Times.Exactly(2));
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(mutasi1), Times.Once);
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(mutasi2), Times.Once);
    }

    [Fact]
    public async Task Handle_WithOrderMutasi_WhenOverFulfillment_ShouldThrowArgumentException()
    {
        // Arrange
        const string omId = "OM02";
        var mutasi = CreateDraftMutasi("MT2600003A", orderMutasiId: omId, qty: 12m); // 12 > 10

        var orderItem = new OrderMutasiItemModel(1, new BrgReff("B001", "Paracetamol 500mg"), 10m, new SatuanType("STR", "Strip"));
        var orderMutasi = OrderMutasiModel.Create(
            LayananType.Default with { LayananId = "L02", LayananName = "Poli Tujuan" },
            LayananType.Default with { LayananId = "L01", LayananName = "Apotek Asal" },
            "Order note",
            "USER_REQ",
            [orderItem]);
        orderMutasi.Submit(new LayananReff("L01", "Apotek Asal"), "USER_REQ");
        orderMutasi.Approve("USER_APPROVER");

        _mutasiBrgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600003A")))
            .Returns(MayBe.From(mutasi));
        _orderMutasiRepoMock
            .Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == omId)))
            .Returns(MayBe.From(orderMutasi));

        var sut = CreateSut();

        // Act
        var act = () => sut.Handle(new MutasiBrgDispatchCommand("MT2600003A", "USER_DISPATCH"), CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*melebihi sisa permintaan*");
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(It.IsAny<OrderMutasiModel>()), Times.Never);
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenMutasiNotFound_ShouldThrowKeyNotFoundException()
    {
        // Arrange
        _mutasiBrgRepoMock
            .Setup(x => x.LoadEntity(It.IsAny<IMutasiBrgKey>()))
            .Returns(MayBe<MutasiBrgModel>.None);

        var sut = CreateSut();
        var command = new MutasiBrgDispatchCommand("NON_EXISTENT", "USER01");

        // Act
        var act = () => sut.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("*NON_EXISTENT*");
    }

    [Fact]
    public async Task Handle_WhenStateIsNotDraft_ShouldThrowInvalidOperationException()
    {
        // Arrange
        var mutasi = CreateDraftMutasi("MT2600001A");
        mutasi.Dispatch("USER_PREV");

        _mutasiBrgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600001A")))
            .Returns(MayBe.From(mutasi));

        var sut = CreateSut();
        var command = new MutasiBrgDispatchCommand("MT2600001A", "USER01");

        // Act
        var act = () => sut.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Draft*");
    }

    [Fact]
    public async Task Handle_WhenMutasiHasNoItems_ShouldThrowInvalidOperationException()
    {
        // Arrange
        var mutasi = MutasiBrgModel.Create(
            "MT2600001A",
            DateTime.Now,
            new LayananReff("L01", "Apotek Asal"),
            new LayananReff("L02", "Poli Tujuan"),
            userId: "USER01"); // No items added

        _mutasiBrgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600001A")))
            .Returns(MayBe.From(mutasi));

        var sut = CreateSut();
        var command = new MutasiBrgDispatchCommand("MT2600001A", "USER01");

        // Act
        var act = () => sut.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*minimal 1 item*");
    }

    [Fact]
    public async Task Handle_WhenTransferConsequenceFails_ShouldThrowInvalidOperationException_AndNotCommit()
    {
        // Arrange
        var mutasi = CreateDraftMutasi("MT2600001A");
        _mutasiBrgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600001A")))
            .Returns(MayBe.From(mutasi));

        _mediatorMock
            .Setup(x => x.Send(It.IsAny<PostStockTransferConsequenceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PostStockTransferConsequenceResult(
                PostStockTransferOutcomeEnum.InsufficientStock, [], 10m, "Stok kurang", "B001", string.Empty));

        var sut = CreateSut();
        var command = new MutasiBrgDispatchCommand("MT2600001A", "USER01");

        // Act
        var act = () => sut.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*B001*BATCH-01*InsufficientStock*");

        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenItemHasNoExpiredDate_ShouldSendSentinelEmptyDate()
    {
        // Arrange
        var mutasi = MutasiBrgModel.Create(
            "MT2600009A",
            DateTime.Now,
            new LayananReff("L01", "Apotek Asal"),
            new LayananReff("L02", "Poli Tujuan"),
            userId: "USER01");
        mutasi.AddItem(MutasiBrgItemModel.Create(
            1, new BrgReff("B002", "Kasa Steril"), batchNo: "", expiredDate: "", qtyKirim: 5m, satuan: new SatuanType("PCS", "Pieces")));

        _mutasiBrgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600009A")))
            .Returns(MayBe.From(mutasi));

        var sut = CreateSut();

        // Act
        await sut.Handle(new MutasiBrgDispatchCommand("MT2600009A", "USER_DISPATCH"), CancellationToken.None);

        // Assert
        _mediatorMock.Verify(x => x.Send(
            It.Is<PostStockTransferConsequenceCommand>(c =>
                c.BrgId == "B002" &&
                c.TglEd == StockLedgerSentinel.EmptyDate &&
                c.NoBatch == "" &&
                c.StrictBatchFilter),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("", "USER01")]
    [InlineData("   ", "USER01")]
    [InlineData("MT2600001A", "")]
    [InlineData("MT2600001A", "   ")]
    public async Task Handle_WhenInputInvalid_ShouldThrowArgumentException(string mutasiId, string userId)
    {
        // Arrange
        var sut = CreateSut();
        var command = new MutasiBrgDispatchCommand(mutasiId, userId);

        // Act
        var act = () => sut.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Handle_WithCustomBusinessDate_UsesTglJamProviderNow()
    {
        // Arrange
        var businessNow = new DateTime(2024, 6, 6, 13, 0, 0);
        var tglJamMock = new Mock<ITglJamProvider>();
        tglJamMock.Setup(x => x.Now).Returns(businessNow);

        var mutasi = CreateDraftMutasi("MT2600001A");
        _mutasiBrgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600001A")))
            .Returns(MayBe.From(mutasi));

        var sut = new MutasiBrgDispatchHandler(
            _mutasiBrgRepoMock.Object,
            _mediatorMock.Object,
            _orderMutasiRepoMock.Object,
            tglJamMock.Object);

        // Act
        await sut.Handle(new MutasiBrgDispatchCommand("MT2600001A", "USER_DISPATCH"), CancellationToken.None);

        // Assert
        mutasi.MutasiBrgDate.Should().Be(businessNow);
        mutasi.AuditTrail.Modified.Timestamp.Should().Be(businessNow);
    }

    [Fact]
    public async Task Handle_Success_NotifiesRequestStokRefreshForLayananTujuan()
    {
        // Arrange
        var mutasi = CreateDraftMutasi("MT2600001A");
        _mutasiBrgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600001A")))
            .Returns(MayBe.From(mutasi));

        var notifierMock = new Mock<IRequestStokRefreshNotifier>();
        var sut = new MutasiBrgDispatchHandler(
            _mutasiBrgRepoMock.Object,
            _mediatorMock.Object,
            _orderMutasiRepoMock.Object,
            _tglJamProviderMock.Object,
            notifierMock.Object);

        // Act
        await sut.Handle(new MutasiBrgDispatchCommand("MT2600001A", "USER_DISPATCH"), CancellationToken.None);

        // Assert
        notifierMock.Verify(
            x => x.NotifyRefreshAsync("L02", "MutasiBrgDispatch", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Theory]
    [InlineData(OrderMutasiStateEnum.Completed)]
    [InlineData(OrderMutasiStateEnum.ForceClosed)]
    [InlineData(OrderMutasiStateEnum.Cancelled)]
    public async Task Handle_WhenLinkedOrderMutasiIsTerminal_ShouldThrowInvalidOperationException_BeforePostingStockTransfer(
        OrderMutasiStateEnum terminalState)
    {
        // Arrange
        const string omId = "OM_TERM";
        var mutasi = CreateDraftMutasi("MT2600099A", orderMutasiId: omId, qty: 5m);
        var terminalOrder = new OrderMutasiModel(
            orderMutasiId: omId,
            orderMutasiDate: DateTime.Now.AddDays(-1),
            state: terminalState,
            layananOrder: new LayananReff("L02", "Poli Tujuan"),
            layananTujuan: new LayananReff("L01", "Apotek Asal"),
            approval: new ApprovalType("USER_APPROVER", DateTime.Now),
            rejection: ApprovalType.Default,
            orderNote: "Order note",
            auditTrail: AuditTrailType.Default,
            listItem: []);

        _mutasiBrgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600099A")))
            .Returns(MayBe.From(mutasi));
        _orderMutasiRepoMock
            .Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == omId)))
            .Returns(MayBe.From(terminalOrder));

        var sut = CreateSut();

        // Act
        var act = () => sut.Handle(new MutasiBrgDispatchCommand("MT2600099A", "USER_DISPATCH"), CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage($"*{terminalState}*");
        _mediatorMock.Verify(
            x => x.Send(It.IsAny<PostStockTransferConsequenceCommand>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>()), Times.Never);
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(It.IsAny<OrderMutasiModel>()), Times.Never);
    }
}
