using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.InventoryContext.LogistikMedisFeature;
using Bilreg.Application.InventoryContext.LogistikMedisFeature.UseCases;
using Bilreg.Application.InventoryContext.MutasiFeature;
using Bilreg.Application.InventoryContext.RequestStokFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Application.InventoryContext.StockLedgerFeature.UseCases;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using FluentAssertions;
using MediatR;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.InventoryContext.LogistikMedisFeature;

public class LogistikMedisBatchCommandsTest
{
    private readonly Mock<IOrderMutasiRepo> _orderMutasiRepoMock = new();
    private readonly Mock<IMutasiBrgRepo> _mutasiBrgRepoMock = new();
    private readonly Mock<IMediator> _mediatorMock = new();
    private readonly Mock<ILayananRepo> _layananRepoMock = new();
    private readonly Mock<IBrgRepo> _brgRepoMock = new();
    private readonly Mock<ISatuanRepo> _satuanRepoMock = new();
    private readonly Mock<ILogistikMedisBffDal> _bffDalMock = new();

    public LogistikMedisBatchCommandsTest()
    {
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<PostStockTransferConsequenceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PostStockTransferConsequenceResult(
                PostStockTransferOutcomeEnum.Success, [], 0m, string.Empty, string.Empty, string.Empty));

        SetupLayanan("LY01", "Poli Anak");
        SetupLayanan("GD01", "Gudang Farmasi");
        SetupSatuan("TAB", "Tablet");
        SetupSatuan("PCS", "Pieces");
    }

    private LogistikMedisOrderMutasiSubmitBatchHandler CreateSubmitBatchHandler() =>
        new(
            _orderMutasiRepoMock.Object,
            _layananRepoMock.Object,
            _brgRepoMock.Object,
            _satuanRepoMock.Object,
            _bffDalMock.Object);

    private LogistikMedisMutasiKeluarDispatchBatchHandler CreateDispatchBatchHandler() =>
        new(
            _mutasiBrgRepoMock.Object,
            _mediatorMock.Object,
            _layananRepoMock.Object,
            _brgRepoMock.Object,
            _satuanRepoMock.Object,
            _bffDalMock.Object,
            _orderMutasiRepoMock.Object);

    private void SetupLayanan(string id, string name, string layananDkId = "-")
    {
        var layanan = LayananType.Default with
        {
            LayananId = id,
            LayananName = name,
            LayananDk = new LayananDkReff(layananDkId, layananDkId == "41" ? "Laboratorium" : "-")
        };
        _layananRepoMock
            .Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == id)))
            .Returns(MayBe.From(layanan));
    }

    private void SetupSatuan(string id, string name)
    {
        var satuan = new SatuanType(id, name);
        _satuanRepoMock
            .Setup(x => x.LoadEntity(It.Is<ISatuanKey>(k => k.SatuanId == id)))
            .Returns(MayBe.From(satuan));
    }

    private void SetupBrg(string id, string name, bool isAktif, string? groupRekDkId)
    {
        var mock = new Mock<IBrg>();
        mock.Setup(x => x.BrgId).Returns(id);
        mock.Setup(x => x.BrgName).Returns(name);
        mock.Setup(x => x.IsAktif).Returns(isAktif);
        if (groupRekDkId is not null)
            mock.Setup(x => x.GroupRekDk).Returns(new GroupRekDkType(groupRekDkId, groupRekDkId));
        mock.Setup(x => x.ToReff()).Returns(new BrgReff(id, name));

        _brgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == id)))
            .Returns(MayBe.From(mock.Object));
    }

    private OrderMutasiModel SetupApprovedOrderMutasi(
        string layananOrderId = "LY01",
        string layananTujuanId = "GD01",
        params (string BrgId, string BrgName, decimal Qty, string SatuanId, string SatuanName)[] items)
    {
        var orderItems = items
            .Select((item, idx) => new OrderMutasiItemModel(
                idx + 1,
                new BrgReff(item.BrgId, item.BrgName),
                item.Qty,
                new SatuanType(item.SatuanId, item.SatuanName)))
            .ToList();

        var orderMutasi = OrderMutasiModel.Create(
            LayananType.Default with { LayananId = layananOrderId, LayananName = layananOrderId },
            LayananType.Default with { LayananId = layananTujuanId, LayananName = layananTujuanId },
            "Order Test",
            "USER_REQ",
            orderItems);
        orderMutasi.Submit(new LayananReff(layananTujuanId, layananTujuanId), "USER_REQ");
        orderMutasi.Approve("USER_APP");

        _orderMutasiRepoMock
            .Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == orderMutasi.OrderMutasiId)))
            .Returns(MayBe.From(orderMutasi));

        return orderMutasi;
    }

    #region SubmitBatch OrderMutasi

    [Fact]
    public async Task SubmitBatch_Success_CreatesAndSubmitsOrderWithActualStokCurrent()
    {
        SetupBrg("BRG01", "Paracetamol", true, "OBT");
        SetupBrg("BRG02", "Spuit 3cc", true, "BHP");

        _bffDalMock
            .Setup(x => x.ListStokBatch("LY01"))
            .Returns(
            [
                new LogistikMedisStokBatchRowDto("BRG01", "Paracetamol", "TAB", "Tablet", "OBT", "B1", "2026-12-31", 100m, 12m),
                new LogistikMedisStokBatchRowDto("BRG01", "Paracetamol", "TAB", "Tablet", "OBT", "B2", "2027-06-30", 100m, 8m),
            ]);

        OrderMutasiModel? savedOrder = null;
        _orderMutasiRepoMock
            .Setup(x => x.SaveChanges(It.IsAny<OrderMutasiModel>()))
            .Callback<OrderMutasiModel>(o => savedOrder = o);

        var sut = CreateSubmitBatchHandler();
        var cmd = new LogistikMedisOrderMutasiSubmitBatchCommand(
            LayananOrderId: "LY01",
            LayananTujuanId: "GD01",
            UserId: "USER01",
            Priority: "Cito",
            OrderNote: "Stok menipis",
            ListItem:
            [
                new LogistikMedisOrderMutasiSubmitItemRequest("BRG01", 30m, "TAB"),
                new LogistikMedisOrderMutasiSubmitItemRequest("BRG02", 50m, "PCS"),
            ]);

        var response = await sut.Handle(cmd, CancellationToken.None);

        response.OrderMutasiId.Should().NotBeNullOrWhiteSpace();
        savedOrder.Should().NotBeNull();
        savedOrder!.OrderMutasiId.Should().Be(response.OrderMutasiId);
        savedOrder.State.Should().Be(OrderMutasiStateEnum.Submitted);
        savedOrder.Priority.Should().Be(OrderMutasiPriorityEnum.Cito);
        savedOrder.LayananOrder.LayananId.Should().Be("LY01");
        savedOrder.LayananTujuan.LayananId.Should().Be("GD01");
        savedOrder.OrderNote.Should().Be("Stok menipis");
        savedOrder.ListItem.Should().HaveCount(2);
        savedOrder.ListItem.First(x => x.Brg.BrgId == "BRG01").StokCurrent.Should().Be(20m);
        savedOrder.ListItem.First(x => x.Brg.BrgId == "BRG02").StokCurrent.Should().Be(0m);
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(It.IsAny<OrderMutasiModel>()), Times.Once);
    }

    [Fact]
    public async Task SubmitBatch_SameLayananOrderAndTujuan_ThrowsInvalidOperationException()
    {
        var sut = CreateSubmitBatchHandler();
        var cmd = new LogistikMedisOrderMutasiSubmitBatchCommand(
            "LY01",
            "LY01",
            "USER01",
            "Rutin",
            "-",
            [new LogistikMedisOrderMutasiSubmitItemRequest("BRG01", 5m, "TAB")]);

        var act = () => sut.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(It.IsAny<OrderMutasiModel>()), Times.Never);
    }

    [Fact]
    public async Task SubmitBatch_EmptyListItem_ThrowsArgumentException()
    {
        var sut = CreateSubmitBatchHandler();
        var cmd = new LogistikMedisOrderMutasiSubmitBatchCommand(
            "LY01",
            "GD01",
            "USER01",
            "Rutin",
            "-",
            []);

        var act = () => sut.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task SubmitBatch_InvalidPriority_ThrowsArgumentException()
    {
        var sut = CreateSubmitBatchHandler();
        var cmd = new LogistikMedisOrderMutasiSubmitBatchCommand(
            "LY01",
            "GD01",
            "USER01",
            "URGENT",
            "-",
            [new LogistikMedisOrderMutasiSubmitItemRequest("BRG01", 5m, "TAB")]);

        var act = () => sut.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task SubmitBatch_InactiveBrg_ThrowsInvalidOperationException()
    {
        SetupBrg("BRG-NON", "Obat Non Aktif", false, "OBT");
        var sut = CreateSubmitBatchHandler();
        var cmd = new LogistikMedisOrderMutasiSubmitBatchCommand(
            "LY01",
            "GD01",
            "USER01",
            "Rutin",
            "-",
            [new LogistikMedisOrderMutasiSubmitItemRequest("BRG-NON", 5m, "TAB")]);

        var act = () => sut.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Theory]
    [InlineData("OBT", "Paracetamol")]
    [InlineData("ATK", "Kertas Resep")]
    [InlineData(null, "Barang Tanpa Kategori")]
    public async Task SubmitBatch_LabUnitWithNonBhpItem_ThrowsInvalidOperationException_AndDoesNotPersist(
        string? groupRekDkId,
        string brgName)
    {
        SetupLayanan("LAB01", "Lab Patologi Klinik", "41");
        SetupBrg("BRG-NON", brgName, true, groupRekDkId);

        var sut = CreateSubmitBatchHandler();
        var cmd = new LogistikMedisOrderMutasiSubmitBatchCommand(
            LayananOrderId: "LAB01",
            LayananTujuanId: "GD01",
            UserId: "USER01",
            Priority: "Rutin",
            OrderNote: "Request Lab",
            ListItem: [new LogistikMedisOrderMutasiSubmitItemRequest("BRG-NON", 5m, "PCS")]);

        var act = () => sut.Handle(cmd, CancellationToken.None);

        var ex = (await act.Should().ThrowAsync<InvalidOperationException>()).Which;
        ex.Message.Should().Contain("Laboratorium");
        ex.Message.Should().Contain("BHP");
        ex.Message.Should().Contain(brgName);
        ex.Message.Should().Contain("BRG-NON");
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(It.IsAny<OrderMutasiModel>()), Times.Never);
    }

    [Fact]
    public async Task SubmitBatch_LabUnitWithMixedBhpAndNonBhpItems_ThrowsInvalidOperationException_AndDoesNotPersist()
    {
        SetupLayanan("LAB01", "Lab Patologi Klinik", "41");
        SetupBrg("BRG-BHP", "Reagen Lab", true, "BHP");
        SetupBrg("BRG-OBT", "Paracetamol", true, "OBT");

        var sut = CreateSubmitBatchHandler();
        var cmd = new LogistikMedisOrderMutasiSubmitBatchCommand(
            LayananOrderId: "LAB01",
            LayananTujuanId: "GD01",
            UserId: "USER01",
            Priority: "Rutin",
            OrderNote: "Request Lab Campuran",
            ListItem:
            [
                new LogistikMedisOrderMutasiSubmitItemRequest("BRG-BHP", 10m, "PCS"),
                new LogistikMedisOrderMutasiSubmitItemRequest("BRG-OBT", 5m, "TAB")
            ]);

        var act = () => sut.Handle(cmd, CancellationToken.None);

        var ex = (await act.Should().ThrowAsync<InvalidOperationException>()).Which;
        ex.Message.Should().Contain("Laboratorium");
        ex.Message.Should().Contain("BHP");
        ex.Message.Should().Contain("Paracetamol");
        ex.Message.Should().Contain("BRG-OBT");
        ex.Message.Should().NotContain("BRG-BHP");
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(It.IsAny<OrderMutasiModel>()), Times.Never);
    }

    [Theory]
    [InlineData("BHP")]
    [InlineData("bhp")]
    public async Task SubmitBatch_LabUnitWithBhpItem_SucceedsAndPersists(string groupRekDkId)
    {
        SetupLayanan("LAB01", "Lab Patologi Klinik", "41");
        SetupBrg("BRG-BHP", "Reagen Lab", true, groupRekDkId);
        _bffDalMock.Setup(x => x.ListStokBatch("LAB01")).Returns([]);

        OrderMutasiModel? savedOrder = null;
        _orderMutasiRepoMock
            .Setup(x => x.SaveChanges(It.IsAny<OrderMutasiModel>()))
            .Callback<OrderMutasiModel>(o => savedOrder = o);

        var sut = CreateSubmitBatchHandler();
        var cmd = new LogistikMedisOrderMutasiSubmitBatchCommand(
            LayananOrderId: "LAB01",
            LayananTujuanId: "GD01",
            UserId: "USER01",
            Priority: "Rutin",
            OrderNote: "Request BHP Lab",
            ListItem: [new LogistikMedisOrderMutasiSubmitItemRequest("BRG-BHP", 10m, "PCS")]);

        var response = await sut.Handle(cmd, CancellationToken.None);

        response.OrderMutasiId.Should().NotBeNullOrWhiteSpace();
        savedOrder.Should().NotBeNull();
        savedOrder!.ListItem.Should().ContainSingle(x => x.Brg.BrgId == "BRG-BHP");
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(It.IsAny<OrderMutasiModel>()), Times.Once);
    }

    [Theory]
    [InlineData("OBT")]
    [InlineData("ATK")]
    public async Task SubmitBatch_NonLabUnitWithNonBhpItem_SucceedsAndPersists(string groupRekDkId)
    {
        SetupLayanan("LY01", "Poli Anak", "01");
        SetupBrg("BRG01", "Barang Non BHP", true, groupRekDkId);
        _bffDalMock.Setup(x => x.ListStokBatch("LY01")).Returns([]);

        var sut = CreateSubmitBatchHandler();
        var cmd = new LogistikMedisOrderMutasiSubmitBatchCommand(
            LayananOrderId: "LY01",
            LayananTujuanId: "GD01",
            UserId: "USER01",
            Priority: "Rutin",
            OrderNote: "Request Non-Lab",
            ListItem: [new LogistikMedisOrderMutasiSubmitItemRequest("BRG01", 5m, "PCS")]);

        var response = await sut.Handle(cmd, CancellationToken.None);

        response.OrderMutasiId.Should().NotBeNullOrWhiteSpace();
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(It.IsAny<OrderMutasiModel>()), Times.Once);
    }

    #endregion

    #region DispatchBatch MutasiKeluar

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-")]
    [InlineData(" - ")]
    public async Task DispatchBatch_EmptyOrDashOrderMutasiId_ThrowsArgumentException(string invalidOrderMutasiId)
    {
        var sut = CreateDispatchBatchHandler();
        var cmd = new LogistikMedisMutasiKeluarDispatchBatchCommand(
            LayananAsalId: "GD01",
            LayananTujuanId: "LY01",
            UserId: "USER01",
            DispatchNote: "Tanpa order",
            OrderMutasiId: invalidOrderMutasiId,
            ListItem: [new LogistikMedisMutasiKeluarDispatchItemRequest("BRG01", "B1", "2026-12-31", 5m, "TAB")]);

        var act = () => sut.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
        _mutasiBrgRepoMock.Verify(
            x => x.SaveChanges(It.IsAny<MutasiBrgModel>()),
            Times.Never);
    }

    [Fact]
    public async Task DispatchBatch_OrderMutasiNotFound_ThrowsKeyNotFoundException()
    {
        SetupBrg("BRG01", "Paracetamol", true, "OBT");
        _orderMutasiRepoMock
            .Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "OM-MISSING")))
            .Returns(MayBe<OrderMutasiModel>.None);

        var sut = CreateDispatchBatchHandler();
        var cmd = new LogistikMedisMutasiKeluarDispatchBatchCommand(
            LayananAsalId: "GD01",
            LayananTujuanId: "LY01",
            UserId: "USER01",
            DispatchNote: "Order tidak ada",
            OrderMutasiId: "OM-MISSING",
            ListItem: [new LogistikMedisMutasiKeluarDispatchItemRequest("BRG01", "B1", "2026-12-31", 5m, "TAB")]);

        var act = () => sut.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<KeyNotFoundException>();
        _mutasiBrgRepoMock.Verify(
            x => x.SaveChanges(It.IsAny<MutasiBrgModel>()),
            Times.Never);
    }

    [Fact]
    public async Task DispatchBatch_SuccessWithFefoResolution_DispatchesDeductsStockAndSavesInTransaction()
    {
        SetupBrg("BRG01", "Paracetamol", true, "OBT");
        SetupBrg("ATK01", "Kertas Resep", true, "ATK");
        var orderMutasi = SetupApprovedOrderMutasi(
            "LY01",
            "GD01",
            ("BRG01", "Paracetamol", 10m, "TAB", "Tablet"),
            ("ATK01", "Kertas Resep", 5m, "PCS", "Pieces"));

        _bffDalMock
            .Setup(x => x.ListStokBatch("GD01"))
            .Returns(
            [
                new LogistikMedisStokBatchRowDto("BRG01", "Paracetamol", "TAB", "Tablet", "OBT", "FEFO-01", "2026-10-15", 100m, 25m),
                new LogistikMedisStokBatchRowDto("BRG01", "Paracetamol", "TAB", "Tablet", "OBT", "FEFO-02", "2027-01-20", 100m, 40m),
            ]);

        MutasiBrgModel? savedMutasi = null;
        _mutasiBrgRepoMock
            .Setup(x => x.SaveChanges(It.IsAny<MutasiBrgModel>()))
            .Callback<MutasiBrgModel>(m => savedMutasi = m);

        var sut = CreateDispatchBatchHandler();
        var cmd = new LogistikMedisMutasiKeluarDispatchBatchCommand(
            LayananAsalId: "GD01",
            LayananTujuanId: "LY01",
            UserId: "USER01",
            DispatchNote: "Kirim rutin",
            OrderMutasiId: orderMutasi.OrderMutasiId,
            ListItem:
            [
                new LogistikMedisMutasiKeluarDispatchItemRequest("BRG01", "", "", 10m, "TAB"),
                new LogistikMedisMutasiKeluarDispatchItemRequest("ATK01", "", "", 5m, "PCS"),
            ]);

        var response = await sut.Handle(cmd, CancellationToken.None);

        response.MutasiBrgId.Should().NotBeNullOrWhiteSpace();
        savedMutasi.Should().NotBeNull();
        savedMutasi!.MutasiBrgId.Should().Be(response.MutasiBrgId);
        savedMutasi.State.Should().Be(MutasiBrgStateEnum.Dispatched);
        savedMutasi.IssuerUserId.Should().Be("USER01");
        savedMutasi.ListItem.Should().HaveCount(2);
        savedMutasi.ListItem[0].BatchNo.Should().Be("FEFO-01");
        savedMutasi.ListItem[0].ExpiredDate.Should().Be("2026-10-15");

        _mediatorMock.Verify(x => x.Send(
            It.Is<PostStockTransferConsequenceCommand>(c =>
                c.SourceLayananId == "GD01" &&
                c.DestLayananId == InventoryLocationIds.LogisticsTransitLayananId &&
                c.TrsReffId == savedMutasi.MutasiBrgId &&
                c.StrictBatchFilter),
            It.IsAny<CancellationToken>()), Times.Exactly(2));
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(savedMutasi), Times.Once);
    }

    [Fact]
    public async Task DispatchBatch_SameLayananAsalAndTujuan_ThrowsArgumentException()
    {
        var sut = CreateDispatchBatchHandler();
        var cmd = new LogistikMedisMutasiKeluarDispatchBatchCommand(
            "GD01",
            "GD01",
            "USER01",
            "Note",
            "OM-01",
            [new LogistikMedisMutasiKeluarDispatchItemRequest("BRG01", "B1", "2026-12-31", 5m, "TAB")]);

        var act = () => sut.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
        _mediatorMock.Verify(x => x.Send(It.IsAny<PostStockTransferConsequenceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>()), Times.Never);
    }

    [Fact]
    public async Task DispatchBatch_PharmacyWithoutExpiredDateAndNoFefoStock_ThrowsArgumentException()
    {
        SetupBrg("BRG01", "Paracetamol", true, "OBT");
        _bffDalMock.Setup(x => x.ListStokBatch("GD01")).Returns([]);

        var sut = CreateDispatchBatchHandler();
        var cmd = new LogistikMedisMutasiKeluarDispatchBatchCommand(
            "GD01",
            "LY01",
            "USER01",
            "Note",
            "OM-01",
            [new LogistikMedisMutasiKeluarDispatchItemRequest("BRG01", "", "", 5m, "TAB")]);

        var act = () => sut.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
        _mediatorMock.Verify(x => x.Send(It.IsAny<PostStockTransferConsequenceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>()), Times.Never);
    }

    [Fact]
    public async Task DispatchBatch_PharmacyWithNamedBatchAndNoEdStock_SucceedsAndNormalizesExpiredDate()
    {
        SetupBrg("BRG01", "Gelang Pasien", true, "BHP");
        var orderMutasi = SetupApprovedOrderMutasi(
            "LY01",
            "GD01",
            ("BRG01", "Gelang Pasien", 5m, "PCS", "Pieces"));
        _bffDalMock
            .Setup(x => x.ListStokBatch("GD01"))
            .Returns([new LogistikMedisStokBatchRowDto("BRG01", "Gelang Pasien", "PCS", "Pieces", "BHP", "BATCH-NOED", "3000-01-01", 100m, 10m)]);

        MutasiBrgModel? savedMutasi = null;
        _mutasiBrgRepoMock
            .Setup(x => x.SaveChanges(It.IsAny<MutasiBrgModel>()))
            .Callback<MutasiBrgModel>(m => savedMutasi = m);

        var sut = CreateDispatchBatchHandler();
        var cmd = new LogistikMedisMutasiKeluarDispatchBatchCommand(
            "GD01",
            "LY01",
            "USER01",
            "Note",
            orderMutasi.OrderMutasiId,
            [new LogistikMedisMutasiKeluarDispatchItemRequest("BRG01", "BATCH-NOED", "", 5m, "PCS")]);

        var response = await sut.Handle(cmd, CancellationToken.None);

        response.MutasiBrgId.Should().NotBeNullOrWhiteSpace();
        savedMutasi.Should().NotBeNull();
        savedMutasi!.ListItem.Should().ContainSingle();
        savedMutasi.ListItem[0].BatchNo.Should().Be("BATCH-NOED");
        savedMutasi.ListItem[0].ExpiredDate.Should().Be(string.Empty);
    }

    [Fact]
    public async Task DispatchBatch_AutoFefoSplitsAcrossMultipleBatches_CreatesMultipleItemsInSingleMutasi()
    {
        SetupBrg("BRG01", "Paracetamol", true, "OBT");
        var orderMutasi = SetupApprovedOrderMutasi(
            "LY01",
            "GD01",
            ("BRG01", "Paracetamol", 5m, "TAB", "Tablet"));
        _bffDalMock
            .Setup(x => x.ListStokBatch("GD01"))
            .Returns(
            [
                new LogistikMedisStokBatchRowDto("BRG01", "Paracetamol", "TAB", "Tablet", "OBT", "FEFO-01", "2026-10-15", 100m, 3m),
                new LogistikMedisStokBatchRowDto("BRG01", "Paracetamol", "TAB", "Tablet", "OBT", "FEFO-02", "2027-01-20", 100m, 4m),
            ]);

        MutasiBrgModel? savedMutasi = null;
        _mutasiBrgRepoMock
            .Setup(x => x.SaveChanges(It.IsAny<MutasiBrgModel>()))
            .Callback<MutasiBrgModel>(m => savedMutasi = m);

        var sut = CreateDispatchBatchHandler();
        var cmd = new LogistikMedisMutasiKeluarDispatchBatchCommand(
            LayananAsalId: "GD01",
            LayananTujuanId: "LY01",
            UserId: "USER01",
            DispatchNote: "Kirim lintas batch",
            OrderMutasiId: orderMutasi.OrderMutasiId,
            ListItem: [new LogistikMedisMutasiKeluarDispatchItemRequest("BRG01", "", "", 5m, "TAB")]);

        var response = await sut.Handle(cmd, CancellationToken.None);

        response.MutasiBrgId.Should().NotBeNullOrWhiteSpace();
        savedMutasi.Should().NotBeNull();
        savedMutasi!.ListItem.Should().HaveCount(2);
        savedMutasi.ListItem[0].BatchNo.Should().Be("FEFO-01");
        savedMutasi.ListItem[0].ExpiredDate.Should().Be("2026-10-15");
        savedMutasi.ListItem[0].QtyKirim.Should().Be(3m);
        savedMutasi.ListItem[1].BatchNo.Should().Be("FEFO-02");
        savedMutasi.ListItem[1].ExpiredDate.Should().Be("2027-01-20");
        savedMutasi.ListItem[1].QtyKirim.Should().Be(2m);
    }

    [Fact]
    public async Task DispatchBatch_AutoFefoInsufficientTotalStock_ThrowsInvalidOperationException()
    {
        SetupBrg("BRG01", "Paracetamol", true, "OBT");
        _bffDalMock
            .Setup(x => x.ListStokBatch("GD01"))
            .Returns(
            [
                new LogistikMedisStokBatchRowDto("BRG01", "Paracetamol", "TAB", "Tablet", "OBT", "FEFO-01", "2026-10-15", 100m, 1m),
                new LogistikMedisStokBatchRowDto("BRG01", "Paracetamol", "TAB", "Tablet", "OBT", "FEFO-02", "2027-01-20", 100m, 3m),
            ]);

        var sut = CreateDispatchBatchHandler();
        var cmd = new LogistikMedisMutasiKeluarDispatchBatchCommand(
            LayananAsalId: "GD01",
            LayananTujuanId: "LY01",
            UserId: "USER01",
            DispatchNote: "Kirim melebihi stok",
            OrderMutasiId: "OM-01",
            ListItem: [new LogistikMedisMutasiKeluarDispatchItemRequest("BRG01", "", "", 5m, "TAB")]);

        var act = () => sut.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _mediatorMock.Verify(x => x.Send(It.IsAny<PostStockTransferConsequenceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>()), Times.Never);
    }

    [Fact]
    public async Task DispatchBatch_EmptyListItem_ThrowsArgumentException()
    {
        var sut = CreateDispatchBatchHandler();
        var cmd = new LogistikMedisMutasiKeluarDispatchBatchCommand(
            "GD01",
            "LY01",
            "USER01",
            "Note",
            "OM-01",
            []);

        var act = () => sut.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task DispatchBatch_InactiveBrg_ThrowsInvalidOperationException()
    {
        SetupBrg("BRG-NON", "Obat Non Aktif", false, "OBT");
        var sut = CreateDispatchBatchHandler();
        var cmd = new LogistikMedisMutasiKeluarDispatchBatchCommand(
            "GD01",
            "LY01",
            "USER01",
            "Note",
            "OM-01",
            [new LogistikMedisMutasiKeluarDispatchItemRequest("BRG-NON", "B1", "2026-12-31", 5m, "TAB")]);

        var act = () => sut.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _mediatorMock.Verify(x => x.Send(It.IsAny<PostStockTransferConsequenceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>()), Times.Never);
    }

    [Fact]
    public async Task SubmitBatch_WithCustomBusinessDate_UsesTglJamProviderNow()
    {
        SetupBrg("BRG01", "Paracetamol", true, "OBT");
        _bffDalMock.Setup(x => x.ListStokBatch("LY01")).Returns([]);

        var businessNow = new DateTime(2024, 6, 6, 10, 30, 0);
        var tglJamMock = new Mock<ITglJamProvider>();
        tglJamMock.Setup(x => x.Now).Returns(businessNow);

        OrderMutasiModel? savedOrder = null;
        _orderMutasiRepoMock
            .Setup(x => x.SaveChanges(It.IsAny<OrderMutasiModel>()))
            .Callback<OrderMutasiModel>(o => savedOrder = o);

        var sut = new LogistikMedisOrderMutasiSubmitBatchHandler(
            _orderMutasiRepoMock.Object,
            _layananRepoMock.Object,
            _brgRepoMock.Object,
            _satuanRepoMock.Object,
            _bffDalMock.Object,
            tglJamMock.Object);

        var cmd = new LogistikMedisOrderMutasiSubmitBatchCommand(
            LayananOrderId: "LY01",
            LayananTujuanId: "GD01",
            UserId: "USER01",
            Priority: "Rutin",
            OrderNote: "Request bisnis date",
            ListItem: [new LogistikMedisOrderMutasiSubmitItemRequest("BRG01", 10m, "TAB")]);

        await sut.Handle(cmd, CancellationToken.None);

        savedOrder.Should().NotBeNull();
        savedOrder!.OrderMutasiDate.Should().Be(businessNow);
        savedOrder.AuditTrail.Created.Timestamp.Should().Be(businessNow);
        savedOrder.AuditTrail.Modified.Timestamp.Should().Be(businessNow);
    }

    [Fact]
    public async Task DispatchBatch_WithCustomBusinessDate_UsesTglJamProviderNow()
    {
        SetupBrg("BRG01", "Paracetamol", true, "OBT");
        var orderMutasi = SetupApprovedOrderMutasi(
            "LY01",
            "GD01",
            ("BRG01", "Paracetamol", 5m, "TAB", "Tablet"));

        var businessNow = new DateTime(2024, 6, 6, 11, 15, 0);
        var tglJamMock = new Mock<ITglJamProvider>();
        tglJamMock.Setup(x => x.Now).Returns(businessNow);

        MutasiBrgModel? savedMutasi = null;
        _mutasiBrgRepoMock
            .Setup(x => x.SaveChanges(It.IsAny<MutasiBrgModel>()))
            .Callback<MutasiBrgModel>(m => savedMutasi = m);

        var sut = new LogistikMedisMutasiKeluarDispatchBatchHandler(
            _mutasiBrgRepoMock.Object,
            _mediatorMock.Object,
            _layananRepoMock.Object,
            _brgRepoMock.Object,
            _satuanRepoMock.Object,
            _bffDalMock.Object,
            _orderMutasiRepoMock.Object,
            tglJamMock.Object);

        var cmd = new LogistikMedisMutasiKeluarDispatchBatchCommand(
            LayananAsalId: "GD01",
            LayananTujuanId: "LY01",
            UserId: "USER01",
            DispatchNote: "Kirim bisnis date",
            OrderMutasiId: orderMutasi.OrderMutasiId,
            ListItem: [new LogistikMedisMutasiKeluarDispatchItemRequest("BRG01", "B1", "2026-12-31", 5m, "TAB")]);

        await sut.Handle(cmd, CancellationToken.None);

        savedMutasi.Should().NotBeNull();
        savedMutasi!.MutasiBrgDate.Should().Be(businessNow);
        savedMutasi.AuditTrail.Created.Timestamp.Should().Be(businessNow);
        savedMutasi.AuditTrail.Modified.Timestamp.Should().Be(businessNow);
    }

    [Fact]
    public async Task DispatchBatch_WithOrderMutasi_FefoMultiBatch_AggregatesQtyAndCompletesOrder()
    {
        SetupBrg("BRG01", "Paracetamol", true, "OBT");
        _bffDalMock
            .Setup(x => x.ListStokBatch("GD01"))
            .Returns(
            [
                new LogistikMedisStokBatchRowDto("BRG01", "Paracetamol", "TAB", "Tablet", "OBT", "FEFO-01", "2026-10-15", 100m, 3m),
                new LogistikMedisStokBatchRowDto("BRG01", "Paracetamol", "TAB", "Tablet", "OBT", "FEFO-02", "2027-01-20", 100m, 4m),
            ]);

        var orderItem = new OrderMutasiItemModel(1, new BrgReff("BRG01", "Paracetamol"), 5m, new SatuanType("TAB", "Tablet"));
        var orderMutasi = OrderMutasiModel.Create(
            LayananType.Default with { LayananId = "LY01", LayananName = "Poli Umum" },
            LayananType.Default with { LayananId = "GD01", LayananName = "Gudang Farmasi" },
            "Order FEFO",
            "USER_REQ",
            [orderItem]);
        orderMutasi.Submit(new LayananReff("GD01", "Gudang Farmasi"), "USER_REQ");
        orderMutasi.Approve("USER_APP");

        _orderMutasiRepoMock
            .Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == orderMutasi.OrderMutasiId)))
            .Returns(MayBe.From(orderMutasi));

        var sut = CreateDispatchBatchHandler();
        var cmd = new LogistikMedisMutasiKeluarDispatchBatchCommand(
            LayananAsalId: "GD01",
            LayananTujuanId: "LY01",
            UserId: "USER01",
            DispatchNote: "Kirim FEFO",
            OrderMutasiId: orderMutasi.OrderMutasiId,
            ListItem: [new LogistikMedisMutasiKeluarDispatchItemRequest("BRG01", "", "", 5m, "TAB")]);

        await sut.Handle(cmd, CancellationToken.None);

        orderMutasi.State.Should().Be(OrderMutasiStateEnum.Completed);
        orderMutasi.ListItem.First().QtyTerpenuhi.Should().Be(5m);
        orderMutasi.ListItem.First().SisaBackorder.Should().Be(0m);
        _orderMutasiRepoMock.Verify(
            x => x.SaveChanges(orderMutasi),
            Times.Once);
    }

    [Fact]
    public async Task DispatchBatch_WithOrderMutasi_TwoStagePartialFulfillment_TransitionsApprovedToPartiallyFulfilledToCompleted()
    {
        SetupBrg("BRG01", "Paracetamol", true, "OBT");

        var orderItem = new OrderMutasiItemModel(1, new BrgReff("BRG01", "Paracetamol"), 10m, new SatuanType("TAB", "Tablet"));
        var orderMutasi = OrderMutasiModel.Create(
            LayananType.Default with { LayananId = "LY01", LayananName = "Poli Umum" },
            LayananType.Default with { LayananId = "GD01", LayananName = "Gudang Farmasi" },
            "Order 2 tahap",
            "USER_REQ",
            [orderItem]);
        orderMutasi.Submit(new LayananReff("GD01", "Gudang Farmasi"), "USER_REQ");
        orderMutasi.Approve("USER_APP");

        _orderMutasiRepoMock
            .Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == orderMutasi.OrderMutasiId)))
            .Returns(MayBe.From(orderMutasi));

        var sut = CreateDispatchBatchHandler();

        await sut.Handle(new LogistikMedisMutasiKeluarDispatchBatchCommand(
            "GD01", "LY01", "USER01", "Tahap 1", orderMutasi.OrderMutasiId,
            [new LogistikMedisMutasiKeluarDispatchItemRequest("BRG01", "B1", "2026-12-31", 4m, "TAB")]), CancellationToken.None);

        orderMutasi.State.Should().Be(OrderMutasiStateEnum.PartiallyFulfilled);
        orderMutasi.ListItem.First().QtyTerpenuhi.Should().Be(4m);
        orderMutasi.ListItem.First().SisaBackorder.Should().Be(6m);

        await sut.Handle(new LogistikMedisMutasiKeluarDispatchBatchCommand(
            "GD01", "LY01", "USER01", "Tahap 2", orderMutasi.OrderMutasiId,
            [new LogistikMedisMutasiKeluarDispatchItemRequest("BRG01", "B2", "2026-12-31", 6m, "TAB")]), CancellationToken.None);

        orderMutasi.State.Should().Be(OrderMutasiStateEnum.Completed);
        orderMutasi.ListItem.First().QtyTerpenuhi.Should().Be(10m);
        orderMutasi.ListItem.First().SisaBackorder.Should().Be(0m);
        _orderMutasiRepoMock.Verify(
            x => x.SaveChanges(orderMutasi),
            Times.Exactly(2));
    }

    [Fact]
    public async Task DispatchBatch_WithOrderMutasi_OverFulfillment_ThrowsArgumentException()
    {
        SetupBrg("BRG01", "Paracetamol", true, "OBT");

        var orderItem = new OrderMutasiItemModel(1, new BrgReff("BRG01", "Paracetamol"), 5m, new SatuanType("TAB", "Tablet"));
        var orderMutasi = OrderMutasiModel.Create(
            LayananType.Default with { LayananId = "LY01", LayananName = "Poli Umum" },
            LayananType.Default with { LayananId = "GD01", LayananName = "Gudang Farmasi" },
            "Order over",
            "USER_REQ",
            [orderItem]);
        orderMutasi.Submit(new LayananReff("GD01", "Gudang Farmasi"), "USER_REQ");
        orderMutasi.Approve("USER_APP");

        _orderMutasiRepoMock
            .Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == orderMutasi.OrderMutasiId)))
            .Returns(MayBe.From(orderMutasi));

        var sut = CreateDispatchBatchHandler();
        var cmd = new LogistikMedisMutasiKeluarDispatchBatchCommand(
            "GD01", "LY01", "USER01", "Kirim berlebih", orderMutasi.OrderMutasiId,
            [new LogistikMedisMutasiKeluarDispatchItemRequest("BRG01", "B1", "2026-12-31", 8m, "TAB")]);

        var act = () => sut.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*melebihi sisa permintaan*");
        _orderMutasiRepoMock.Verify(
            x => x.SaveChanges(It.IsAny<OrderMutasiModel>()),
            Times.Never);
    }

    [Fact]
    public async Task SubmitBatch_WithAutoApproveTrue_ApprovesOrderImmediately_AndReadsStokViaPort_AndNotifiesRefresh()
    {
        SetupBrg("BRG01", "Paracetamol", true, "OBT");
        var legacyReadPortMock = new Mock<ILegacyStockReadPort>();
        legacyReadPortMock
            .Setup(x => x.ListLocationStockItems("LY01"))
            .Returns(
            [
                new LegacyLocationStockItemReadModel("BRG01", "Paracetamol", "TAB", "Tablet", "OBT", "B1", new DateTime(2026, 12, 31), 15m, 100m),
                new LegacyLocationStockItemReadModel("BRG01", "Paracetamol", "TAB", "Tablet", "OBT", "B2", new DateTime(2027, 6, 30), 10m, 100m),
            ]);

        var notifierMock = new Mock<IRequestStokRefreshNotifier>();
        OrderMutasiModel? savedOrder = null;
        _orderMutasiRepoMock
            .Setup(x => x.SaveChanges(It.IsAny<OrderMutasiModel>()))
            .Callback<OrderMutasiModel>(o => savedOrder = o);

        var sut = new LogistikMedisOrderMutasiSubmitBatchHandler(
            _orderMutasiRepoMock.Object,
            _layananRepoMock.Object,
            _brgRepoMock.Object,
            _satuanRepoMock.Object,
            _bffDalMock.Object,
            legacyStockReadPort: legacyReadPortMock.Object,
            refreshNotifier: notifierMock.Object);

        var cmd = new LogistikMedisOrderMutasiSubmitBatchCommand(
            LayananOrderId: "LY01",
            LayananTujuanId: "GD01",
            UserId: "USER01",
            Priority: "Rutin",
            OrderNote: "Auto approve",
            ListItem: [new LogistikMedisOrderMutasiSubmitItemRequest("BRG01", 30m, "TAB")],
            AutoApprove: true);

        var response = await sut.Handle(cmd, CancellationToken.None);

        response.OrderMutasiId.Should().NotBeNullOrWhiteSpace();
        savedOrder.Should().NotBeNull();
        savedOrder!.State.Should().Be(OrderMutasiStateEnum.Approved);
        savedOrder.Approval.UserId.Should().Be("USER01");
        savedOrder.ListItem.Single().StokCurrent.Should().Be(25m);

        legacyReadPortMock.Verify(x => x.ListLocationStockItems("LY01"), Times.Once);
        _bffDalMock.Verify(x => x.ListStokBatch(It.IsAny<string>()), Times.Never);
        notifierMock.Verify(
            x => x.NotifyRefreshAsync("LY01", "OrderMutasiSubmitBatch", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task SubmitBatch_WhenRefreshNotifierThrows_DoesNotFailCommand()
    {
        SetupBrg("BRG01", "Paracetamol", true, "OBT");
        _bffDalMock.Setup(x => x.ListStokBatch("LY01")).Returns([]);

        var notifierMock = new Mock<IRequestStokRefreshNotifier>();
        notifierMock
            .Setup(x => x.NotifyRefreshAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("SignalR down"));

        var sut = new LogistikMedisOrderMutasiSubmitBatchHandler(
            _orderMutasiRepoMock.Object,
            _layananRepoMock.Object,
            _brgRepoMock.Object,
            _satuanRepoMock.Object,
            _bffDalMock.Object,
            refreshNotifier: notifierMock.Object);

        var cmd = new LogistikMedisOrderMutasiSubmitBatchCommand(
            "LY01", "GD01", "USER01", "Rutin", "-",
            [new LogistikMedisOrderMutasiSubmitItemRequest("BRG01", 5m, "TAB")]);

        var response = await sut.Handle(cmd, CancellationToken.None);

        response.OrderMutasiId.Should().NotBeNullOrWhiteSpace();
        _orderMutasiRepoMock.Verify(x => x.SaveChanges(It.IsAny<OrderMutasiModel>()), Times.Once);
    }

    [Fact]
    public async Task DispatchBatch_Success_NotifiesRequestStokRefreshForLayananTujuan()
    {
        SetupBrg("BRG01", "Paracetamol", true, "OBT");
        var orderMutasi = SetupApprovedOrderMutasi(
            "LY01",
            "GD01",
            ("BRG01", "Paracetamol", 5m, "TAB", "Tablet"));
        var notifierMock = new Mock<IRequestStokRefreshNotifier>();

        var sut = new LogistikMedisMutasiKeluarDispatchBatchHandler(
            _mutasiBrgRepoMock.Object,
            _mediatorMock.Object,
            _layananRepoMock.Object,
            _brgRepoMock.Object,
            _satuanRepoMock.Object,
            _bffDalMock.Object,
            _orderMutasiRepoMock.Object,
            refreshNotifier: notifierMock.Object);

        var cmd = new LogistikMedisMutasiKeluarDispatchBatchCommand(
            "GD01", "LY01", "USER01", "Kirim langsung", orderMutasi.OrderMutasiId,
            [new LogistikMedisMutasiKeluarDispatchItemRequest("BRG01", "B1", "2026-12-31", 5m, "TAB")]);

        var response = await sut.Handle(cmd, CancellationToken.None);

        response.MutasiBrgId.Should().NotBeNullOrWhiteSpace();
        notifierMock.Verify(
            x => x.NotifyRefreshAsync("LY01", "MutasiBrgDispatch", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    #endregion
}
