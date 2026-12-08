using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.InventoryContext.MutasiFeature;
using Bilreg.Application.InventoryContext.MutasiFeature.UseCases;
using Bilreg.Application.InventoryContext.RequestStokFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Test.InventoryContext.MutasiFeature;

public class OrderMutasiLifecycleCommandsTest
{
    private readonly Mock<IOrderMutasiRepo> _orderMutasiRepoMock = new();
    private readonly Mock<ILayananRepo> _layananRepoMock = new();

    private static readonly LayananType UnitPeminta = LayananType.Default with { LayananId = "LAY01", LayananName = "Unit Peminta" };
    private static readonly LayananType UnitTujuan = LayananType.Default with { LayananId = "LAY02", LayananName = "Unit Tujuan" };

    private static OrderMutasiModel CreateTestOrder(
        string id = "OM001",
        OrderMutasiStateEnum state = OrderMutasiStateEnum.Draft,
        decimal initialQty = 10m,
        decimal fulfilledQty = 0m)
    {
        var item = new OrderMutasiItemModel(
            noUrut: 1,
            brg: new BrgReff("BRG01", "Paracetamol 500mg"),
            qty: initialQty,
            satuan: new SatuanType("SAT01", "Tablet"),
            stokCurrent: 5m,
            qtyTerpenuhi: fulfilledQty);

        var order = OrderMutasiModel.Create(
            layananOrder: UnitPeminta,
            layananTujuan: UnitTujuan,
            orderNote: "Test Note",
            userId: "USER01",
            listItem: [item]);

        // Manipulate internal State if needed
        if (state == OrderMutasiStateEnum.Submitted)
        {
            order.Submit(UnitTujuan.ToReff(), "USER01", OrderMutasiPriorityEnum.Rutin, "Note");
        }
        else if (state == OrderMutasiStateEnum.Approved)
        {
            order.Submit(UnitTujuan.ToReff(), "USER01", OrderMutasiPriorityEnum.Rutin, "Note");
            order.Approve("APPROVER01");
        }
        else if (state == OrderMutasiStateEnum.PartiallyFulfilled)
        {
            order.Submit(UnitTujuan.ToReff(), "USER01", OrderMutasiPriorityEnum.Rutin, "Note");
            order.Approve("APPROVER01");
            order.RecordFulfillment(new BrgKey("BRG01"), fulfilledQty > 0 ? fulfilledQty : 3m, "FULFILLER01");
        }

        return order;
    }

    #region UPDATE ITEM QTY COMMAND TESTS
    [Fact]
    public async Task UpdateItemQty_WhenValid_UpdatesQuantityAndSaves()
    {
        // Arrange
        var order = CreateTestOrder("OM001", OrderMutasiStateEnum.Draft, initialQty: 10m);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM001")))
            .Returns(MayBe.From(order));

        var sut = new OrderMutasiUpdateItemQtyHandler(_orderMutasiRepoMock.Object);
        var cmd = new OrderMutasiUpdateItemQtyCommand("OM001", "BRG01", 25m, "USER02");

        // Act
        await sut.Handle(cmd, CancellationToken.None);

        // Assert
        order.ListItem.First(x => x.Brg.BrgId == "BRG01").Qty.Should().Be(25m);
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(order), Times.Once);
    }

    [Fact]
    public async Task UpdateItemQty_WhenQtyZero_RemovesItem()
    {
        // Arrange
        var order = CreateTestOrder("OM001", OrderMutasiStateEnum.Draft, initialQty: 10m);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM001")))
            .Returns(MayBe.From(order));

        var sut = new OrderMutasiUpdateItemQtyHandler(_orderMutasiRepoMock.Object);
        var cmd = new OrderMutasiUpdateItemQtyCommand("OM001", "BRG01", 0m, "USER02");

        // Act
        await sut.Handle(cmd, CancellationToken.None);

        // Assert
        order.ListItem.Should().BeEmpty();
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(order), Times.Once);
    }

    [Fact]
    public async Task UpdateItemQty_WhenOrderNotFound_ThrowsKeyNotFoundException()
    {
        // Arrange
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.IsAny<IOrderMutasiKey>()))
            .Returns(MayBe<OrderMutasiModel>.None);

        var sut = new OrderMutasiUpdateItemQtyHandler(_orderMutasiRepoMock.Object);
        var cmd = new OrderMutasiUpdateItemQtyCommand("NOT_FOUND", "BRG01", 5m, "USER01");

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>();
    }
    #endregion

    #region REMOVE ITEM COMMAND TESTS
    [Fact]
    public async Task RemoveItem_WhenValid_RemovesItemAndSaves()
    {
        // Arrange
        var order = CreateTestOrder("OM001", OrderMutasiStateEnum.Draft);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM001")))
            .Returns(MayBe.From(order));

        var sut = new OrderMutasiRemoveItemHandler(_orderMutasiRepoMock.Object);
        var cmd = new OrderMutasiRemoveItemCommand("OM001", "BRG01", "USER01");

        // Act
        await sut.Handle(cmd, CancellationToken.None);

        // Assert
        order.ListItem.Should().BeEmpty();
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(order), Times.Once);
    }

    [Fact]
    public async Task RemoveItem_WhenOrderNotFound_ThrowsKeyNotFoundException()
    {
        // Arrange
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.IsAny<IOrderMutasiKey>()))
            .Returns(MayBe<OrderMutasiModel>.None);

        var sut = new OrderMutasiRemoveItemHandler(_orderMutasiRepoMock.Object);
        var cmd = new OrderMutasiRemoveItemCommand("NOT_FOUND", "BRG01", "USER01");

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>();
    }
    #endregion

    #region SUBMIT COMMAND TESTS
    [Fact]
    public async Task Submit_WhenValidRutin_SetsSubmittedStateAndPriority()
    {
        // Arrange
        var order = CreateTestOrder("OM001", OrderMutasiStateEnum.Draft);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM001")))
            .Returns(MayBe.From(order));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "LAY02")))
            .Returns(MayBe.From(UnitTujuan));

        var sut = new OrderMutasiSubmitHandler(_orderMutasiRepoMock.Object, _layananRepoMock.Object);
        var cmd = new OrderMutasiSubmitCommand("OM001", "LAY02", "USER01", OrderMutasiPriorityEnum.Rutin, "Catatan Rutin", false);

        // Act
        await sut.Handle(cmd, CancellationToken.None);

        // Assert
        order.State.Should().Be(OrderMutasiStateEnum.Submitted);
        order.Priority.Should().Be(OrderMutasiPriorityEnum.Rutin);
        order.OrderNote.Should().Be("Catatan Rutin");
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(order), Times.Once);
    }

    [Fact]
    public async Task Submit_WhenAutoApproveTrue_SetsApprovedStateDirectly()
    {
        // Arrange
        var order = CreateTestOrder("OM001", OrderMutasiStateEnum.Draft);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM001")))
            .Returns(MayBe.From(order));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "LAY02")))
            .Returns(MayBe.From(UnitTujuan));

        var sut = new OrderMutasiSubmitHandler(_orderMutasiRepoMock.Object, _layananRepoMock.Object);
        var cmd = new OrderMutasiSubmitCommand("OM001", "LAY02", "SUPERVISOR01", OrderMutasiPriorityEnum.Cito, "Urgensi Cito", true);

        // Act
        await sut.Handle(cmd, CancellationToken.None);

        // Assert
        order.State.Should().Be(OrderMutasiStateEnum.Approved);
        order.Priority.Should().Be(OrderMutasiPriorityEnum.Cito);
        order.Approval.Should().NotBeNull();
        order.Approval!.UserId.Should().Be("SUPERVISOR01");
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(order), Times.Once);
    }

    [Fact]
    public async Task Submit_WhenLayananTujuanEqualsLayananOrder_ThrowsInvalidOperationException()
    {
        // Arrange
        var order = CreateTestOrder("OM001", OrderMutasiStateEnum.Draft);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM001")))
            .Returns(MayBe.From(order));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "LAY01")))
            .Returns(MayBe.From(UnitPeminta));

        var sut = new OrderMutasiSubmitHandler(_orderMutasiRepoMock.Object, _layananRepoMock.Object);
        var cmd = new OrderMutasiSubmitCommand("OM001", "LAY01", "USER01");

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*tidak boleh sama*");
    }

    [Fact]
    public async Task Submit_WhenLayananTujuanNotFound_ThrowsKeyNotFoundException()
    {
        // Arrange
        var order = CreateTestOrder("OM001", OrderMutasiStateEnum.Draft);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM001")))
            .Returns(MayBe.From(order));
        _layananRepoMock.Setup(x => x.LoadEntity(It.IsAny<ILayananKey>()))
            .Returns(MayBe<LayananType>.None);

        var sut = new OrderMutasiSubmitHandler(_orderMutasiRepoMock.Object, _layananRepoMock.Object);
        var cmd = new OrderMutasiSubmitCommand("OM001", "UNKNOWN", "USER01");

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("*LayananTujuan UNKNOWN not found*");
    }
    #endregion

    #region CANCEL COMMAND TESTS
    [Fact]
    public async Task Cancel_WhenDraftOrSubmittedOrApprovedWithoutFulfillment_CancelsSuccessfully()
    {
        // Arrange
        var order = CreateTestOrder("OM001", OrderMutasiStateEnum.Approved, initialQty: 10m, fulfilledQty: 0m);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM001")))
            .Returns(MayBe.From(order));

        var sut = new OrderMutasiCancelHandler(_orderMutasiRepoMock.Object);
        var cmd = new OrderMutasiCancelCommand("OM001", "Alasan pembatalan", "USER01");

        // Act
        await sut.Handle(cmd, CancellationToken.None);

        // Assert
        order.State.Should().Be(OrderMutasiStateEnum.Cancelled);
        order.DecisionReason.Should().Be("Alasan pembatalan");
        order.OrderNote.Should().Be("Note");
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(order), Times.Once);
    }

    [Fact]
    public async Task Cancel_WhenOrderHasPartialFulfillment_ThrowsInvalidOperationException()
    {
        // Arrange
        var order = CreateTestOrder("OM001", OrderMutasiStateEnum.PartiallyFulfilled, initialQty: 10m, fulfilledQty: 3m);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM001")))
            .Returns(MayBe.From(order));

        var sut = new OrderMutasiCancelHandler(_orderMutasiRepoMock.Object);
        var cmd = new OrderMutasiCancelCommand("OM001", "Batal", "USER01");

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*ForceClose*");
    }
    #endregion

    #region FORCE CLOSE COMMAND TESTS
    [Fact]
    public async Task ForceClose_WhenApprovedOrPartiallyFulfilled_ForcesCloseSuccessfully()
    {
        // Arrange
        var order = CreateTestOrder("OM001", OrderMutasiStateEnum.PartiallyFulfilled, initialQty: 10m, fulfilledQty: 3m);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM001")))
            .Returns(MayBe.From(order));

        var sut = new OrderMutasiForceCloseHandler(_orderMutasiRepoMock.Object);
        var cmd = new OrderMutasiForceCloseCommand("OM001", "Stok distributor kosong, sisa backorder ditutup", "USER01");

        // Act
        await sut.Handle(cmd, CancellationToken.None);

        // Assert
        order.State.Should().Be(OrderMutasiStateEnum.ForceClosed);
        order.DecisionReason.Should().Be("Stok distributor kosong, sisa backorder ditutup");
        order.OrderNote.Should().Be("Note");
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(order), Times.Once);
    }

    [Fact]
    public async Task ForceClose_WhenInDraftState_ThrowsArgumentException()
    {
        // Arrange
        var order = CreateTestOrder("OM001", OrderMutasiStateEnum.Draft);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM001")))
            .Returns(MayBe.From(order));

        var sut = new OrderMutasiForceCloseHandler(_orderMutasiRepoMock.Object);
        var cmd = new OrderMutasiForceCloseCommand("OM001", "Reason", "USER01");

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*Status invalid*");
    }

    [Fact]
    public async Task ForceClose_WhenReasonEmpty_ThrowsArgumentException()
    {
        // Arrange
        var order = CreateTestOrder("OM001", OrderMutasiStateEnum.Approved);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM001")))
            .Returns(MayBe.From(order));

        var sut = new OrderMutasiForceCloseHandler(_orderMutasiRepoMock.Object);
        var cmd = new OrderMutasiForceCloseCommand("OM001", "  ", "USER01");

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task LifecycleHandlers_WithCustomBusinessDate_UseTglJamProviderNow()
    {
        var businessNow = new DateTime(2024, 6, 6, 16, 0, 0);
        var tglJamMock = new Mock<ITglJamProvider>();
        tglJamMock.Setup(x => x.Now).Returns(businessNow);

        // Submit
        var draftOrder = CreateTestOrder("OM001", OrderMutasiStateEnum.Draft);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM001")))
            .Returns(MayBe.From(draftOrder));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == UnitTujuan.LayananId)))
            .Returns(MayBe.From(UnitTujuan));

        var submitSut = new OrderMutasiSubmitHandler(_orderMutasiRepoMock.Object, _layananRepoMock.Object, tglJamMock.Object);
        await submitSut.Handle(new OrderMutasiSubmitCommand("OM001", UnitTujuan.LayananId, "USER01"), CancellationToken.None);
        draftOrder.OrderMutasiDate.Should().Be(businessNow);
        draftOrder.AuditTrail.Modified.Timestamp.Should().Be(businessNow);

        // Cancel
        var submittedOrder = CreateTestOrder("OM002", OrderMutasiStateEnum.Submitted);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM002")))
            .Returns(MayBe.From(submittedOrder));

        var cancelSut = new OrderMutasiCancelHandler(_orderMutasiRepoMock.Object, tglJamMock.Object);
        await cancelSut.Handle(new OrderMutasiCancelCommand("OM002", "Batal", "USER01"), CancellationToken.None);
        submittedOrder.AuditTrail.Voided.Timestamp.Should().Be(businessNow);

        // ForceClose
        var partialOrder = CreateTestOrder("OM003", OrderMutasiStateEnum.PartiallyFulfilled, initialQty: 10m, fulfilledQty: 3m);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM003")))
            .Returns(MayBe.From(partialOrder));

        var forceCloseSut = new OrderMutasiForceCloseHandler(_orderMutasiRepoMock.Object, tglJamMock.Object);
        await forceCloseSut.Handle(new OrderMutasiForceCloseCommand("OM003", "Tutup paksa", "USER01"), CancellationToken.None);
        partialOrder.AuditTrail.Modified.Timestamp.Should().Be(businessNow);
    }

    [Fact]
    public async Task ForceClose_WithUnauthorizedActingLayananId_ThrowsInvalidOperationException()
    {
        var order = CreateTestOrder("OM001", OrderMutasiStateEnum.Approved);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM001")))
            .Returns(MayBe.From(order));

        var sut = new OrderMutasiForceCloseHandler(_orderMutasiRepoMock.Object);
        var cmd = new OrderMutasiForceCloseCommand("OM001", "Alasan cukup panjang", "USER01", ActingLayananId: "LAY99");

        var act = () => sut.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*tidak berwenang*");
    }

    [Fact]
    public async Task AllFiveOrderMutasiHandlers_WithCustomBusinessDate_UseTglJamProviderNow()
    {
        var businessNow = new DateTime(2024, 7, 10, 9, 30, 0);
        var tglJamMock = new Mock<ITglJamProvider>();
        tglJamMock.Setup(x => x.Now).Returns(businessNow);

        // 1. Approve
        var toApprove = CreateTestOrder("OM-APP", OrderMutasiStateEnum.Submitted);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM-APP")))
            .Returns(MayBe.From(toApprove));
        await new OrderMutasiApproveHandler(_orderMutasiRepoMock.Object, tglJamMock.Object)
            .Handle(new OrderMutasiApproveCommand("OM-APP", "APPROVER01"), CancellationToken.None);
        toApprove.Approval.Timestamp.Should().Be(businessNow);
        toApprove.AuditTrail.Modified.Timestamp.Should().Be(businessNow);

        // 2. Reject
        var toReject = CreateTestOrder("OM-REJ", OrderMutasiStateEnum.Submitted);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM-REJ")))
            .Returns(MayBe.From(toReject));
        await new OrderMutasiRejectHandler(_orderMutasiRepoMock.Object, tglJamMock.Object)
            .Handle(new OrderMutasiRejectCommand("OM-REJ", "Stok unit sudah mencukupi", "APPROVER01"), CancellationToken.None);
        toReject.Rejection.Timestamp.Should().Be(businessNow);
        toReject.DecisionReason.Should().Be("Stok unit sudah mencukupi");
        toReject.OrderNote.Should().Be("Note");
        toReject.AuditTrail.Modified.Timestamp.Should().Be(businessNow);

        // 3. UpdateItemQty
        var toUpdate = CreateTestOrder("OM-UPD", OrderMutasiStateEnum.Draft);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM-UPD")))
            .Returns(MayBe.From(toUpdate));
        await new OrderMutasiUpdateItemQtyHandler(_orderMutasiRepoMock.Object, tglJamMock.Object)
            .Handle(new OrderMutasiUpdateItemQtyCommand("OM-UPD", "BRG01", 15m, "USER02"), CancellationToken.None);
        toUpdate.AuditTrail.Modified.Timestamp.Should().Be(businessNow);

        // 4. RemoveItem
        var toRemove = CreateTestOrder("OM-REM", OrderMutasiStateEnum.Draft);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM-REM")))
            .Returns(MayBe.From(toRemove));
        await new OrderMutasiRemoveItemHandler(_orderMutasiRepoMock.Object, tglJamMock.Object)
            .Handle(new OrderMutasiRemoveItemCommand("OM-REM", "BRG01", "USER02"), CancellationToken.None);
        toRemove.AuditTrail.Modified.Timestamp.Should().Be(businessNow);

        // 5. AddItem (creates new draft with businessNow)
        var brgRepoMock = new Mock<Bilreg.Application.BrgContext.BrgFeature.IBrgRepo>();
        var satuanRepoMock = new Mock<Bilreg.Application.BrgContext.BrgFeature.ISatuanRepo>();
        var mockBrg = new Mock<IBrg>();
        mockBrg.Setup(x => x.BrgId).Returns("BRG01");
        mockBrg.Setup(x => x.BrgName).Returns("Paracetamol");
        mockBrg.Setup(x => x.IsAktif).Returns(true);
        mockBrg.Setup(x => x.ToReff()).Returns(new BrgReff("BRG01", "Paracetamol"));
        brgRepoMock.Setup(x => x.LoadEntity(It.IsAny<IBrgKey>()))
            .Returns(MayBe.From(mockBrg.Object));
        satuanRepoMock.Setup(x => x.LoadEntity(It.IsAny<ISatuanKey>()))
            .Returns(MayBe.From(new SatuanType("TAB", "Tablet")));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == UnitPeminta.LayananId)))
            .Returns(MayBe.From(UnitPeminta));
        _orderMutasiRepoMock.Setup(x => x.ListDraftState()).Returns([]);

        OrderMutasiModel? savedDraft = null;
        _orderMutasiRepoMock.Setup(x => x.SaveChanges(It.IsAny<OrderMutasiModel>()))
            .Callback<OrderMutasiModel>(m => savedDraft = m);

        await new OrderMutasiAddItemHandler(
                _orderMutasiRepoMock.Object,
                brgRepoMock.Object,
                satuanRepoMock.Object,
                _layananRepoMock.Object,
                tglJamProvider: tglJamMock.Object)
            .Handle(new OrderMutasiAddItemCommand("BRG01", 5m, "TAB", UnitPeminta.LayananId, "USER01"), CancellationToken.None);

        savedDraft.Should().NotBeNull();
        savedDraft!.OrderMutasiDate.Should().Be(businessNow);
        savedDraft.AuditTrail.Created.Timestamp.Should().Be(businessNow);
    }

    [Fact]
    public async Task LifecycleHandlers_Success_NotifyRequestStokRefreshForLayananOrder()
    {
        var notifierMock = new Mock<IRequestStokRefreshNotifier>();

        // 1. Submit
        var draft = CreateTestOrder("OM001", OrderMutasiStateEnum.Draft);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM001")))
            .Returns(MayBe.From(draft));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "LAY02")))
            .Returns(MayBe.From(UnitTujuan));

        await new OrderMutasiSubmitHandler(_orderMutasiRepoMock.Object, _layananRepoMock.Object, refreshNotifier: notifierMock.Object)
            .Handle(new OrderMutasiSubmitCommand("OM001", "LAY02", "USER01"), CancellationToken.None);

        // 2. Approve
        var submitted = CreateTestOrder("OM002", OrderMutasiStateEnum.Submitted);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM002")))
            .Returns(MayBe.From(submitted));

        await new OrderMutasiApproveHandler(_orderMutasiRepoMock.Object, refreshNotifier: notifierMock.Object)
            .Handle(new OrderMutasiApproveCommand("OM002", "APP01"), CancellationToken.None);

        // 3. Cancel
        var submittedToCancel = CreateTestOrder("OM003", OrderMutasiStateEnum.Submitted);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM003")))
            .Returns(MayBe.From(submittedToCancel));

        await new OrderMutasiCancelHandler(_orderMutasiRepoMock.Object, refreshNotifier: notifierMock.Object)
            .Handle(new OrderMutasiCancelCommand("OM003", "Tidak jadi", "USER01"), CancellationToken.None);

        // 4. ForceClose
        var partial = CreateTestOrder("OM004", OrderMutasiStateEnum.PartiallyFulfilled, initialQty: 10m, fulfilledQty: 3m);
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM004")))
            .Returns(MayBe.From(partial));

        await new OrderMutasiForceCloseHandler(_orderMutasiRepoMock.Object, refreshNotifier: notifierMock.Object)
            .Handle(new OrderMutasiForceCloseCommand("OM004", "Stok habis", "SPV01"), CancellationToken.None);

        notifierMock.Verify(x => x.NotifyRefreshAsync(UnitPeminta.LayananId, "OrderMutasiSubmit", It.IsAny<CancellationToken>()), Times.Once);
        notifierMock.Verify(x => x.NotifyRefreshAsync(UnitPeminta.LayananId, "OrderMutasiApprove", It.IsAny<CancellationToken>()), Times.Once);
        notifierMock.Verify(x => x.NotifyRefreshAsync(UnitPeminta.LayananId, "OrderMutasiCancel", It.IsAny<CancellationToken>()), Times.Once);
        notifierMock.Verify(x => x.NotifyRefreshAsync(UnitPeminta.LayananId, "OrderMutasiForceClose", It.IsAny<CancellationToken>()), Times.Once);
    }
    #endregion
}
