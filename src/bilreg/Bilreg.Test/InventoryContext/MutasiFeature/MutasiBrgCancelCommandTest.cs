using Bilreg.Application.InventoryContext.MutasiFeature;
using Bilreg.Application.InventoryContext.MutasiFeature.UseCases;
using Bilreg.Application.InventoryContext.RequestStokFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature.UseCases;
using Bilreg.Application.Shared.AuditLogFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using Bilreg.Domain.Shared.AuditLogFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using MediatR;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.InventoryContext.MutasiFeature;

public class MutasiBrgCancelCommandTest
{
    private readonly Mock<IMutasiBrgRepo> _mutasiBrgRepoMock = new();
    private readonly Mock<IMediator> _mediatorMock = new();
    private readonly Mock<IAuditRepo> _auditRepoMock = new();
    private readonly Mock<IOrderMutasiRepo> _orderMutasiRepoMock = new();
    private readonly Mock<ITglJamProvider> _tglJamProviderMock = new();

    public MutasiBrgCancelCommandTest()
    {
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<PostStockTransferVoidConsequenceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PostStockTransferVoidConsequenceResult(
                PostStockTransferVoidOutcomeEnum.Success, [], 0m, string.Empty, string.Empty, string.Empty));
        _tglJamProviderMock.Setup(x => x.Now).Returns(new DateTime(2026, 11, 26, 11, 0, 0));
    }

    private MutasiBrgCancelHandler CreateSut() =>
        new(
            _mutasiBrgRepoMock.Object,
            _mediatorMock.Object,
            _auditRepoMock.Object,
            _orderMutasiRepoMock.Object,
            _tglJamProviderMock.Object);

    private static MutasiBrgModel CreateDispatchedMutasi(
        string id = "MT2600001A",
        string userId = "USER_DISPATCH",
        string orderMutasiId = "")
    {
        var mutasi = MutasiBrgModel.Create(
            id,
            DateTime.Now,
            new LayananReff("L01", "Apotek Asal"),
            new LayananReff("L02", "Poli Tujuan"),
            orderMutasiId: orderMutasiId,
            userId: "USER01");

        mutasi.AddItem(MutasiBrgItemModel.Create(
            1,
            new BrgReff("B001", "Paracetamol 500mg"),
            batchNo: "BATCH-01",
            expiredDate: "2026-12-31",
            qtyKirim: 10m,
            satuan: new SatuanType("STR", "Strip")));

        mutasi.Dispatch(userId);
        return mutasi;
    }

    [Fact]
    public async Task Handle_Success_ShouldCancelMutasi_AndCallRestoreStock_AndSaveChanges()
    {
        // Arrange
        var mutasi = CreateDispatchedMutasi("MT2600001A");
        _mutasiBrgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600001A")))
            .Returns(MayBe.From(mutasi));

        var sut = CreateSut();
        var command = new MutasiBrgCancelCommand("MT2600001A", "USER_CANCEL", "Salah kirim barang");

        // Act
        await sut.Handle(command, CancellationToken.None);

        // Assert
        mutasi.State.Should().Be(MutasiBrgStateEnum.Cancelled);
        mutasi.CancelReason.Should().Be("Salah kirim barang");
        _mediatorMock.Verify(x => x.Send(
            It.Is<PostStockTransferVoidConsequenceCommand>(c =>
                c.BrgId == "B001" &&
                c.SourceLayananId == "L01" &&
                c.DestLayananId == InventoryLocationIds.LogisticsTransitLayananId &&
                c.TrsReffId == "MT2600001A" &&
                c.ExpectedQty == 10m &&
                c.TglMutasi == new DateTime(2026, 11, 26, 11, 0, 0) &&
                c.UserId == "USER_CANCEL" &&
                c.NoBatch == "BATCH-01" &&
                c.TglEd == new DateTime(2026, 12, 31) &&
                c.StrictBatchFilter),
            It.IsAny<CancellationToken>()), Times.Once);
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(mutasi), Times.Once);
        _auditRepoMock.Verify(x => x.SaveChanges(It.Is<AuditLog>(a =>
            a.ActionType == "VOID" &&
            a.Reason == "Salah kirim barang" &&
            a.EntityId == "MT2600001A" &&
            a.EventTime == new DateTime(2026, 11, 26, 11, 0, 0))), Times.Once);
    }

    [Fact]
    public async Task Handle_Success_WithOrderMutasi_WhenOrderWasCompleted_ShouldReopenOrderMutasi()
    {
        // Arrange
        const string omId = "OM01";
        var mutasi = CreateDispatchedMutasi("MT2600001A", orderMutasiId: omId);

        var orderItem = new OrderMutasiItemModel(1, new BrgReff("B001", "Paracetamol 500mg"), 10m, new SatuanType("STR", "Strip"));
        var orderMutasi = OrderMutasiModel.Create(
            LayananType.Default with { LayananId = "L02", LayananName = "Poli Tujuan" },
            LayananType.Default with { LayananId = "L01", LayananName = "Apotek Asal" },
            "Order note",
            "USER_REQ",
            [orderItem]);

        orderMutasi.Submit(new LayananReff("L01", "Apotek Asal"), "USER_REQ");
        orderMutasi.Approve("USER_APPROVER");
        orderMutasi.Complete();

        _mutasiBrgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600001A")))
            .Returns(MayBe.From(mutasi));

        _orderMutasiRepoMock
            .Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == omId)))
            .Returns(MayBe.From(orderMutasi));

        var sut = CreateSut();
        var command = new MutasiBrgCancelCommand("MT2600001A", "USER_CANCEL", "Batalkan kiriman");

        // Act
        await sut.Handle(command, CancellationToken.None);

        // Assert
        mutasi.State.Should().Be(MutasiBrgStateEnum.Cancelled);
        mutasi.CancelReason.Should().Be("Batalkan kiriman");
        orderMutasi.State.Should().Be(OrderMutasiStateEnum.Approved);
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(orderMutasi), Times.Once);
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(mutasi), Times.Once);
    }

    [Fact]
    public async Task Handle_Success_WithOrderMutasi_PartialCancelFromCompleted_ShouldRevertFulfillmentToPartiallyFulfilled()
    {
        // Arrange: order 10, dispatched 6 + 4 = Completed; cancel the 4-qty mutasi -> PartiallyFulfilled (6 terpenuhi)
        const string omId = "OM02";
        var mutasi = MutasiBrgModel.Create(
            "MT2600002A",
            DateTime.Now,
            new LayananReff("L01", "Apotek Asal"),
            new LayananReff("L02", "Poli Tujuan"),
            orderMutasiId: omId,
            userId: "USER01");
        mutasi.AddItem(MutasiBrgItemModel.Create(
            1, new BrgReff("B001", "Paracetamol 500mg"), "BATCH-02", "2026-12-31", 4m, new SatuanType("STR", "Strip")));
        mutasi.Dispatch("USER_DISPATCH");

        var orderItem = new OrderMutasiItemModel(1, new BrgReff("B001", "Paracetamol 500mg"), 10m, new SatuanType("STR", "Strip"), qtyTerpenuhi: 10m);
        var orderMutasi = new OrderMutasiModel(
            omId, DateTime.Now, OrderMutasiStateEnum.Completed,
            new LayananReff("L02", "Poli Tujuan"), new LayananReff("L01", "Apotek Asal"),
            new ApprovalType("APP", DateTime.Now), ApprovalType.Default, "Note", AuditTrailType.Default, [orderItem]);

        _mutasiBrgRepoMock.Setup(x => x.LoadEntity(It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600002A")))
            .Returns(MayBe.From(mutasi));
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == omId)))
            .Returns(MayBe.From(orderMutasi));

        var sut = CreateSut();

        // Act
        await sut.Handle(new MutasiBrgCancelCommand("MT2600002A", "USER_CANCEL", "Batal parsial"), CancellationToken.None);

        // Assert
        orderMutasi.State.Should().Be(OrderMutasiStateEnum.PartiallyFulfilled);
        orderMutasi.ListItem.First().QtyTerpenuhi.Should().Be(6m);
        orderMutasi.ListItem.First().SisaBackorder.Should().Be(4m);
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(orderMutasi), Times.Once);
    }

    [Fact]
    public async Task Handle_Success_WithOrderMutasi_FullRevertFromPartiallyFulfilled_ShouldRevertToApproved()
    {
        // Arrange: order 10, dispatched 4 = PartiallyFulfilled; cancel the 4-qty mutasi -> Approved (0 terpenuhi)
        const string omId = "OM03";
        var mutasi = MutasiBrgModel.Create(
            "MT2600003A",
            DateTime.Now,
            new LayananReff("L01", "Apotek Asal"),
            new LayananReff("L02", "Poli Tujuan"),
            orderMutasiId: omId,
            userId: "USER01");
        mutasi.AddItem(MutasiBrgItemModel.Create(
            1, new BrgReff("B001", "Paracetamol 500mg"), "BATCH-01", "2026-12-31", 4m, new SatuanType("STR", "Strip")));
        mutasi.Dispatch("USER_DISPATCH");

        var orderItem = new OrderMutasiItemModel(1, new BrgReff("B001", "Paracetamol 500mg"), 10m, new SatuanType("STR", "Strip"), qtyTerpenuhi: 4m);
        var orderMutasi = new OrderMutasiModel(
            omId, DateTime.Now, OrderMutasiStateEnum.PartiallyFulfilled,
            new LayananReff("L02", "Poli Tujuan"), new LayananReff("L01", "Apotek Asal"),
            new ApprovalType("APP", DateTime.Now), ApprovalType.Default, "Note", AuditTrailType.Default, [orderItem]);

        _mutasiBrgRepoMock.Setup(x => x.LoadEntity(It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600003A")))
            .Returns(MayBe.From(mutasi));
        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == omId)))
            .Returns(MayBe.From(orderMutasi));

        var sut = CreateSut();

        // Act
        await sut.Handle(new MutasiBrgCancelCommand("MT2600003A", "USER_CANCEL", "Batal penuh"), CancellationToken.None);

        // Assert
        orderMutasi.State.Should().Be(OrderMutasiStateEnum.Approved);
        orderMutasi.ListItem.First().QtyTerpenuhi.Should().Be(0m);
        orderMutasi.ListItem.First().SisaBackorder.Should().Be(10m);
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(orderMutasi), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenMutasiNotFound_ShouldThrowKeyNotFoundException()
    {
        // Arrange
        _mutasiBrgRepoMock
            .Setup(x => x.LoadEntity(It.IsAny<IMutasiBrgKey>()))
            .Returns(MayBe<MutasiBrgModel>.None);

        var sut = CreateSut();
        var command = new MutasiBrgCancelCommand("NON_EXISTENT", "USER01", "Alasan pembatalan valid");

        // Act
        var act = () => sut.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("*NON_EXISTENT*");
    }

    [Fact]
    public async Task Handle_WhenStateIsNotDispatched_ShouldThrowInvalidOperationException()
    {
        // Arrange
        var mutasi = MutasiBrgModel.Create(
            "MT2600001A",
            DateTime.Now,
            new LayananReff("L01", "Apotek Asal"),
            new LayananReff("L02", "Poli Tujuan"),
            userId: "USER01"); // Draft state

        _mutasiBrgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600001A")))
            .Returns(MayBe.From(mutasi));

        var sut = CreateSut();
        var command = new MutasiBrgCancelCommand("MT2600001A", "USER01", "Alasan pembatalan valid");

        // Act
        var act = () => sut.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Dispatched*");
    }

    [Theory]
    [InlineData(PostStockTransferVoidOutcomeEnum.OriginalNotFound, "MT_OUT tidak ditemukan")]
    [InlineData(PostStockTransferVoidOutcomeEnum.InsufficientDestStock, "Stok TRANS tidak mencukupi")]
    [InlineData(PostStockTransferVoidOutcomeEnum.AbortedInconsistent, "Jurnal void parsial")]
    public async Task Handle_WhenTransferVoidFails_ShouldThrowInvalidOperationException_AndFailClosed(
        PostStockTransferVoidOutcomeEnum failureOutcome,
        string reason)
    {
        // Arrange
        var mutasi = CreateDispatchedMutasi("MT2600001A");
        _mutasiBrgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600001A")))
            .Returns(MayBe.From(mutasi));

        _mediatorMock
            .Setup(x => x.Send(It.IsAny<PostStockTransferVoidConsequenceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PostStockTransferVoidConsequenceResult(
                failureOutcome, [], 10m, reason, "B001", string.Empty));

        var sut = CreateSut();
        var command = new MutasiBrgCancelCommand("MT2600001A", "USER01", "Alasan pembatalan valid");

        // Act
        var act = () => sut.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage($"*{failureOutcome}*");

        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>()), Times.Never);
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(It.IsAny<OrderMutasiModel>()), Times.Never);
        _auditRepoMock.Verify(x => x.SaveChanges(It.IsAny<AuditLog>()), Times.Never);
    }

    [Theory]
    [InlineData("", "USER01", "Alasan valid")]
    [InlineData("   ", "USER01", "Alasan valid")]
    [InlineData("MT2600001A", "", "Alasan valid")]
    [InlineData("MT2600001A", "   ", "Alasan valid")]
    public async Task Handle_WhenInputInvalid_ShouldThrowArgumentException(string mutasiId, string userId, string reason)
    {
        // Arrange
        var sut = CreateSut();
        var command = new MutasiBrgCancelCommand(mutasiId, userId, reason);

        // Act
        var act = () => sut.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Theory]
    [InlineData("MT2600001A", "USER01", null)]
    [InlineData("MT2600001A", "USER01", "")]
    [InlineData("MT2600001A", "USER01", "   ")]
    [InlineData("MT2600001A", "USER01", "1234")]
    public async Task Handle_WhenReasonInvalid_ShouldThrowArgumentException(string id, string user, string? reason)
    {
        // Arrange
        var sut = CreateSut();
        var command = new MutasiBrgCancelCommand(id, user, reason!);

        // Act
        var act = () => sut.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Handle_WithCustomBusinessDate_UsesTglJamProviderNow()
    {
        // Arrange
        var businessNow = new DateTime(2024, 6, 6, 15, 0, 0);
        var tglJamMock = new Mock<ITglJamProvider>();
        tglJamMock.Setup(x => x.Now).Returns(businessNow);

        var mutasi = CreateDispatchedMutasi("MT2600001A");
        _mutasiBrgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600001A")))
            .Returns(MayBe.From(mutasi));

        AuditLog? savedAudit = null;
        _auditRepoMock
            .Setup(x => x.SaveChanges(It.IsAny<AuditLog>()))
            .Callback<AuditLog>(log => savedAudit = log);

        var sut = new MutasiBrgCancelHandler(
            _mutasiBrgRepoMock.Object,
            _mediatorMock.Object,
            _auditRepoMock.Object,
            _orderMutasiRepoMock.Object,
            tglJamMock.Object);

        // Act
        await sut.Handle(new MutasiBrgCancelCommand("MT2600001A", "USER_CANCEL", "Salah kirim barang"), CancellationToken.None);

        // Assert
        mutasi.AuditTrail.Voided.Timestamp.Should().Be(businessNow);
        savedAudit.Should().NotBeNull();
        savedAudit!.EventTime.Should().Be(businessNow);
    }

    [Fact]
    public async Task Handle_Success_NotifiesRequestStokRefreshForLayananTujuan()
    {
        // Arrange
        var mutasi = CreateDispatchedMutasi("MT2600001A");
        _mutasiBrgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600001A")))
            .Returns(MayBe.From(mutasi));

        var notifierMock = new Mock<IRequestStokRefreshNotifier>();
        var sut = new MutasiBrgCancelHandler(
            _mutasiBrgRepoMock.Object,
            _mediatorMock.Object,
            _auditRepoMock.Object,
            _orderMutasiRepoMock.Object,
            _tglJamProviderMock.Object,
            notifierMock.Object);

        // Act
        await sut.Handle(new MutasiBrgCancelCommand("MT2600001A", "USER_CANCEL", "Salah kirim barang"), CancellationToken.None);

        // Assert
        notifierMock.Verify(
            x => x.NotifyRefreshAsync("L02", "MutasiBrgCancel", It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
