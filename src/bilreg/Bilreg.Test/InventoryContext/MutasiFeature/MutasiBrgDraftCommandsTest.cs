using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.InventoryContext.MutasiFeature;
using Bilreg.Application.InventoryContext.MutasiFeature.UseCases;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Test.InventoryContext.MutasiFeature;

public class MutasiBrgDraftCommandsTest
{
    private readonly Mock<ILayananRepo> _layananRepoMock = new();
    private readonly Mock<IOrderMutasiRepo> _orderMutasiRepoMock = new();
    private readonly Mock<IMutasiBrgRepo> _mutasiBrgRepoMock = new();
    private readonly Mock<IBrgRepo> _brgRepoMock = new();
    private readonly Mock<ISatuanRepo> _satuanRepoMock = new();
    private readonly Mock<ITglJamProvider> _tglJamProviderMock = new();
    private readonly Mock<ISqlDatabase> _sqlDatabaseMock = new();
    private readonly Mock<ILegacyStockReadPort> _legacyStockReadPortMock = new();

    public MutasiBrgDraftCommandsTest()
    {
        _tglJamProviderMock.Setup(x => x.Now).Returns(new DateTime(2026, 11, 26, 9, 30, 0));
        _sqlDatabaseMock
            .Setup(x => x.ExecuteTransaction(It.IsAny<Action<SqlConnection, SqlTransaction>>()))
            .Callback<Action<SqlConnection, SqlTransaction>>(action => action(null!, null!));
    }

    private MutasiBrgCreateDraftHandler CreateCreateDraftHandler() =>
        new(_layananRepoMock.Object, _orderMutasiRepoMock.Object, _mutasiBrgRepoMock.Object, _tglJamProviderMock.Object);

    private MutasiBrgCreateDraftHandler CreateCreateDraftAtomicHandler() =>
        new(_layananRepoMock.Object, _orderMutasiRepoMock.Object, _mutasiBrgRepoMock.Object,
            _tglJamProviderMock.Object, _brgRepoMock.Object, _satuanRepoMock.Object, _sqlDatabaseMock.Object);

    private MutasiBrgCreateDraftHandler CreateCreateDraftWithStockHandler() =>
        new(_layananRepoMock.Object, _orderMutasiRepoMock.Object, _mutasiBrgRepoMock.Object,
            _tglJamProviderMock.Object, _brgRepoMock.Object, _satuanRepoMock.Object, _sqlDatabaseMock.Object,
            _legacyStockReadPortMock.Object);

    private MutasiBrgAddItemHandler CreateAddItemHandler() =>
        new(_mutasiBrgRepoMock.Object, _brgRepoMock.Object, _satuanRepoMock.Object, _sqlDatabaseMock.Object);

    private MutasiBrgAddItemHandler CreateAddItemWithStockHandler() =>
        new(_mutasiBrgRepoMock.Object, _brgRepoMock.Object, _satuanRepoMock.Object, _sqlDatabaseMock.Object,
            _legacyStockReadPortMock.Object);

    private static LegacyStockBalanceReadModel Balance(
        string brgId,
        string layananId,
        string noBatch,
        DateTime tglEd,
        decimal qty) =>
        new("STK01", brgId, "DO01", layananId, tglEd, noBatch, qty, 1000m, new DateTime(2026, 1, 1));

    private MutasiBrgRemoveItemHandler CreateRemoveItemHandler() =>
        new(_mutasiBrgRepoMock.Object, _sqlDatabaseMock.Object);

    private static IBrg CreateMockBrg(string id, string name, bool isAktif, string groupRekDkId)
    {
        var mock = new Mock<IBrg>();
        mock.Setup(x => x.BrgId).Returns(id);
        mock.Setup(x => x.BrgName).Returns(name);
        mock.Setup(x => x.IsAktif).Returns(isAktif);
        mock.Setup(x => x.GroupRekDk).Returns(new GroupRekDkType(groupRekDkId, groupRekDkId));
        mock.Setup(x => x.ToReff()).Returns(new BrgReff(id, name));
        return mock.Object;
    }

    private static MutasiBrgModel CreateSampleDraft(string id = "MT1234567A", string asalId = "L01", string tujuanId = "L02")
    {
        var asal = new LayananReff(asalId, "Gudang Farmasi");
        var tujuan = new LayananReff(tujuanId, "Rawat Inap");
        return MutasiBrgModel.Create(id, DateTime.Now, asal, tujuan, "", "Catatan", "USER01");
    }

    #region CREATE DRAFT COMMAND TESTS

    [Fact]
    public async Task CreateDraft_DirectMutation_CreatesDraftSuccessfully_With10CharLegacyId()
    {
        // Arrange
        var asal = LayananType.Default with { LayananId = "L01", LayananName = "Gudang Farmasi" };
        var tujuan = LayananType.Default with { LayananId = "L02", LayananName = "Rawat Inap" };

        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L02")))
            .Returns(MayBe.From(tujuan));

        var handler = CreateCreateDraftHandler();
        var command = new MutasiBrgCreateDraftCommand("L01", "L02", DispatchNote: "Kiriman rutin", UserId: "USER01");

        // Act
        var response = await handler.Handle(command, CancellationToken.None);

        // Assert
        response.Should().NotBeNull();
        response.MutasiBrgId.Should().NotBeNullOrWhiteSpace();
        response.MutasiBrgId.Length.Should().Be(10);
        response.MutasiBrgId.Should().StartWith("MT");
        response.MutasiBrgId.Should().EndWith("A");

        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.Is<MutasiBrgModel>(m =>
            m.MutasiBrgId == response.MutasiBrgId &&
            m.State == MutasiBrgStateEnum.Draft &&
            m.LayananAsal.LayananId == "L01" &&
            m.LayananTujuan.LayananId == "L02" &&
            m.OrderMutasiId == string.Empty &&
            m.DispatchNote == "Kiriman rutin"
        )), Times.Once);
    }

    [Fact]
    public async Task CreateDraft_UsesTglJamProvider_ForMutasiBrgDate()
    {
        // Arrange
        var expectedDate = new DateTime(2026, 11, 26, 9, 30, 0);
        var asal = LayananType.Default with { LayananId = "L01", LayananName = "Gudang Farmasi" };
        var tujuan = LayananType.Default with { LayananId = "L02", LayananName = "Rawat Inap" };

        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L02")))
            .Returns(MayBe.From(tujuan));

        var handler = CreateCreateDraftHandler();
        var command = new MutasiBrgCreateDraftCommand("L01", "L02", DispatchNote: "Kiriman rutin", UserId: "USER01");

        // Act
        var response = await handler.Handle(command, CancellationToken.None);

        // Assert
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.Is<MutasiBrgModel>(m =>
            m.MutasiBrgId == response.MutasiBrgId &&
            m.MutasiBrgDate == expectedDate
        )), Times.Once);
    }

    [Fact]
    public async Task CreateDraft_WithApprovedOrderMutasi_CreatesDraftSuccessfully()
    {
        // Arrange
        var asal = LayananType.Default with { LayananId = "GUD01", LayananName = "Gudang Sentral" };
        var tujuan = LayananType.Default with { LayananId = "POLI01", LayananName = "Poli Gigi" };

        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "GUD01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "POLI01")))
            .Returns(MayBe.From(tujuan));

        // Create an approved OrderMutasi where destination is GUD01 (warehouse fulfilling the order)
        var orderMutasi = new OrderMutasiModel(
            orderMutasiId: "ORD01",
            orderMutasiDate: DateTime.Now.AddDays(-1),
            state: OrderMutasiStateEnum.Approved,
            layananOrder: tujuan.ToReff(),
            layananTujuan: asal.ToReff(),
            approval: new ApprovalType("APPROVER", DateTime.Now),
            rejection: ApprovalType.Default,
            orderNote: "Permintaan",
            auditTrail: AuditTrailType.Default,
            listItem: []);

        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "ORD01")))
            .Returns(MayBe.From(orderMutasi));

        var handler = CreateCreateDraftHandler();
        var command = new MutasiBrgCreateDraftCommand("GUD01", "POLI01", OrderMutasiId: "ORD01", UserId: "USER01");

        // Act
        var response = await handler.Handle(command, CancellationToken.None);

        // Assert
        response.MutasiBrgId.Should().NotBeNullOrWhiteSpace();
        response.MutasiBrgId.Length.Should().Be(10);
        response.MutasiBrgId.Should().StartWith("MT");
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.Is<MutasiBrgModel>(m =>
            m.OrderMutasiId == "ORD01" &&
            m.State == MutasiBrgStateEnum.Draft
        )), Times.Once);
    }

    [Fact]
    public async Task CreateDraft_WhenAsalEqualsTujuan_ThrowsArgumentException()
    {
        // Arrange
        var handler = CreateCreateDraftHandler();
        var command = new MutasiBrgCreateDraftCommand("L01", "L01", UserId: "USER01");

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        var ex = await act.Should().ThrowAsync<ArgumentException>();
        ex.WithMessage("*Unit asal dan tujuan tidak boleh sama*");
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>()), Times.Never);
    }

    [Fact]
    public async Task CreateDraft_WhenLayananAsalNotFound_ThrowsKeyNotFoundException()
    {
        // Arrange
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L_NONE")))
            .Returns(MayBe<LayananType>.None);

        var handler = CreateCreateDraftHandler();
        var command = new MutasiBrgCreateDraftCommand("L_NONE", "L02", UserId: "USER01");

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("*LayananAsalId 'L_NONE' not found*");
    }

    [Fact]
    public async Task CreateDraft_WhenLayananTujuanNotFound_ThrowsKeyNotFoundException()
    {
        // Arrange
        var asal = LayananType.Default with { LayananId = "L01", LayananName = "Gudang Farmasi" };
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L_NONE")))
            .Returns(MayBe<LayananType>.None);

        var handler = CreateCreateDraftHandler();
        var command = new MutasiBrgCreateDraftCommand("L01", "L_NONE", UserId: "USER01");

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("*LayananTujuanId 'L_NONE' not found*");
    }

    [Fact]
    public async Task CreateDraft_WhenOrderMutasiNotFound_ThrowsKeyNotFoundException()
    {
        // Arrange
        var asal = LayananType.Default with { LayananId = "L01", LayananName = "Gudang Farmasi" };
        var tujuan = LayananType.Default with { LayananId = "L02", LayananName = "Rawat Inap" };
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L02")))
            .Returns(MayBe.From(tujuan));

        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "ORD_NONE")))
            .Returns(MayBe<OrderMutasiModel>.None);

        var handler = CreateCreateDraftHandler();
        var command = new MutasiBrgCreateDraftCommand("L01", "L02", OrderMutasiId: "ORD_NONE", UserId: "USER01");

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("*OrderMutasi 'ORD_NONE' not found*");
    }

    [Fact]
    public async Task CreateDraft_WhenOrderMutasiNotApproved_ThrowsInvalidOperationException()
    {
        // Arrange
        var asal = LayananType.Default with { LayananId = "L01", LayananName = "Gudang Farmasi" };
        var tujuan = LayananType.Default with { LayananId = "L02", LayananName = "Rawat Inap" };
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L02")))
            .Returns(MayBe.From(tujuan));

        var unapprovedOrder = new OrderMutasiModel(
            orderMutasiId: "ORD02",
            orderMutasiDate: DateTime.Now,
            state: OrderMutasiStateEnum.Submitted,
            layananOrder: tujuan.ToReff(),
            layananTujuan: asal.ToReff(),
            approval: ApprovalType.Default,
            rejection: ApprovalType.Default,
            orderNote: "Permintaan",
            auditTrail: AuditTrailType.Default,
            listItem: []);

        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "ORD02")))
            .Returns(MayBe.From(unapprovedOrder));

        var handler = CreateCreateDraftHandler();
        var command = new MutasiBrgCreateDraftCommand("L01", "L02", OrderMutasiId: "ORD02", UserId: "USER01");

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*is not in Approved or PartiallyFulfilled state*");
    }

    [Fact]
    public async Task CreateDraft_WhenOrderMutasiDestinationMismatch_ThrowsInvalidOperationException()
    {
        // Arrange
        var asal = LayananType.Default with { LayananId = "L01", LayananName = "Gudang Farmasi" };
        var tujuan = LayananType.Default with { LayananId = "L02", LayananName = "Rawat Inap" };
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L02")))
            .Returns(MayBe.From(tujuan));

        var wrongDestinationOrder = new OrderMutasiModel(
            orderMutasiId: "ORD03",
            orderMutasiDate: DateTime.Now,
            state: OrderMutasiStateEnum.Approved,
            layananOrder: tujuan.ToReff(),
            layananTujuan: new LayananReff("OTHER_LOC", "Other Location"),
            approval: new ApprovalType("APP", DateTime.Now),
            rejection: ApprovalType.Default,
            orderNote: "Permintaan",
            auditTrail: AuditTrailType.Default,
            listItem: []);

        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "ORD03")))
            .Returns(MayBe.From(wrongDestinationOrder));

        var handler = CreateCreateDraftHandler();
        var command = new MutasiBrgCreateDraftCommand("L01", "L02", OrderMutasiId: "ORD03", UserId: "USER01");

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*does not match OrderMutasi destination*");
    }

    [Fact]
    public async Task CreateDraft_WithPartiallyFulfilledOrderMutasi_CreatesDraftSuccessfully()
    {
        var asal = LayananType.Default with { LayananId = "GUD01", LayananName = "Gudang Sentral" };
        var tujuan = LayananType.Default with { LayananId = "POLI01", LayananName = "Poli Gigi" };

        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "GUD01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "POLI01")))
            .Returns(MayBe.From(tujuan));

        var orderMutasi = new OrderMutasiModel(
            orderMutasiId: "ORD04",
            orderMutasiDate: DateTime.Now.AddDays(-1),
            state: OrderMutasiStateEnum.PartiallyFulfilled,
            layananOrder: tujuan.ToReff(),
            layananTujuan: asal.ToReff(),
            approval: new ApprovalType("APPROVER", DateTime.Now),
            rejection: ApprovalType.Default,
            orderNote: "Permintaan parsial",
            auditTrail: AuditTrailType.Default,
            listItem: []);

        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "ORD04")))
            .Returns(MayBe.From(orderMutasi));

        var handler = CreateCreateDraftHandler();
        var command = new MutasiBrgCreateDraftCommand("GUD01", "POLI01", OrderMutasiId: "ORD04", UserId: "USER01");

        var response = await handler.Handle(command, CancellationToken.None);

        response.MutasiBrgId.Should().NotBeNullOrWhiteSpace();
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.Is<MutasiBrgModel>(m =>
            m.OrderMutasiId == "ORD04" &&
            m.State == MutasiBrgStateEnum.Draft)), Times.Once);
    }

    [Fact]
    public async Task CreateDraft_WhenOrderMutasiRequesterMismatch_ThrowsInvalidOperationException()
    {
        var asal = LayananType.Default with { LayananId = "L01", LayananName = "Gudang" };
        var tujuan = LayananType.Default with { LayananId = "L02", LayananName = "Poli A" };

        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L02")))
            .Returns(MayBe.From(tujuan));

        var wrongRequesterOrder = new OrderMutasiModel(
            orderMutasiId: "ORD05",
            orderMutasiDate: DateTime.Now,
            state: OrderMutasiStateEnum.Approved,
            layananOrder: new LayananReff("OTHER_POLI", "Poli Lain"),
            layananTujuan: asal.ToReff(),
            approval: new ApprovalType("APP", DateTime.Now),
            rejection: ApprovalType.Default,
            orderNote: "Permintaan",
            auditTrail: AuditTrailType.Default,
            listItem: []);

        _orderMutasiRepoMock.Setup(x => x.LoadEntity(It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "ORD05")))
            .Returns(MayBe.From(wrongRequesterOrder));

        var handler = CreateCreateDraftHandler();
        var command = new MutasiBrgCreateDraftCommand("L01", "L02", OrderMutasiId: "ORD05", UserId: "USER01");

        var act = () => handler.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*does not match OrderMutasi requester*");
    }

    [Fact]
    public async Task CreateDraft_WithMultipleItems_SavesHeaderAndAllItemsAtomicallyInTransaction()
    {
        // Arrange
        var asal = LayananType.Default with { LayananId = "L01", LayananName = "Gudang Farmasi" };
        var tujuan = LayananType.Default with { LayananId = "L02", LayananName = "Rawat Inap" };
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L02")))
            .Returns(MayBe.From(tujuan));

        var obatBrg = CreateMockBrg("MED01", "Paracetamol 500mg", isAktif: true, groupRekDkId: "OBT");
        var atkBrg = CreateMockBrg("ATK01", "Kertas HVS", isAktif: true, groupRekDkId: "ATK");
        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "MED01")))
            .Returns(MayBe.From(obatBrg));
        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "ATK01")))
            .Returns(MayBe.From(atkBrg));

        _satuanRepoMock.Setup(x => x.LoadEntity(It.Is<ISatuanKey>(k => k.SatuanId == "TAB")))
            .Returns(MayBe.From(new SatuanType("TAB", "Tablet")));
        _satuanRepoMock.Setup(x => x.LoadEntity(It.Is<ISatuanKey>(k => k.SatuanId == "RIM")))
            .Returns(MayBe.From(new SatuanType("RIM", "Rim")));

        var handler = CreateCreateDraftAtomicHandler();
        var command = new MutasiBrgCreateDraftCommand(
            "L01",
            "L02",
            DispatchNote: "Multi item draft",
            UserId: "USER01",
            Items:
            [
                new MutasiBrgCreateDraftItem("MED01", "BATCH-1", "2027-12-31", 10m, "TAB"),
                new MutasiBrgCreateDraftItem("ATK01", "", "", 3m, "RIM")
            ]);

        // Act
        var response = await handler.Handle(command, CancellationToken.None);

        // Assert
        response.MutasiBrgId.Should().NotBeNullOrWhiteSpace();
        _sqlDatabaseMock.Verify(x => x.ExecuteTransaction(It.IsAny<Action<SqlConnection, SqlTransaction>>()), Times.Once);
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(
            It.Is<MutasiBrgModel>(m =>
                m.MutasiBrgId == response.MutasiBrgId &&
                m.State == MutasiBrgStateEnum.Draft &&
                m.ListItem.Count == 2 &&
                m.ListItem[0].NoUrut == 1 &&
                m.ListItem[0].Brg.BrgId == "MED01" &&
                m.ListItem[1].NoUrut == 2 &&
                m.ListItem[1].Brg.BrgId == "ATK01"),
            It.IsAny<IDbConnection>(),
            It.IsAny<IDbTransaction>()), Times.Once);
    }

    [Fact]
    public async Task CreateDraft_WithInvalidItem_ThrowsAndDoesNotPersistPartialDraft()
    {
        // Arrange
        var asal = LayananType.Default with { LayananId = "L01", LayananName = "Gudang Farmasi" };
        var tujuan = LayananType.Default with { LayananId = "L02", LayananName = "Rawat Inap" };
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L02")))
            .Returns(MayBe.From(tujuan));

        var validBrg = CreateMockBrg("MED01", "Paracetamol", isAktif: true, groupRekDkId: "OBT");
        var inactiveBrg = CreateMockBrg("MED_OFF", "Obat Nonaktif", isAktif: false, groupRekDkId: "OBT");
        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "MED01")))
            .Returns(MayBe.From(validBrg));
        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "MED_OFF")))
            .Returns(MayBe.From(inactiveBrg));
        _satuanRepoMock.Setup(x => x.LoadEntity(It.Is<ISatuanKey>(k => k.SatuanId == "TAB")))
            .Returns(MayBe.From(new SatuanType("TAB", "Tablet")));

        var handler = CreateCreateDraftAtomicHandler();
        var command = new MutasiBrgCreateDraftCommand(
            "L01",
            "L02",
            UserId: "USER01",
            Items:
            [
                new MutasiBrgCreateDraftItem("MED01", "B1", "2027-06-30", 5m, "TAB"),
                new MutasiBrgCreateDraftItem("MED_OFF", "B2", "2027-06-30", 2m, "TAB")
            ]);

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Non-Aktif*");
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>()), Times.Never);
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(
            It.IsAny<MutasiBrgModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Never);
    }

    [Fact]
    public async Task CreateDraft_WithPharmacyItemInvalidExpiredDate_ThrowsAndDoesNotPersist()
    {
        // Arrange
        var asal = LayananType.Default with { LayananId = "L01", LayananName = "Gudang Farmasi" };
        var tujuan = LayananType.Default with { LayananId = "L02", LayananName = "Rawat Inap" };
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L02")))
            .Returns(MayBe.From(tujuan));

        var bhpBrg = CreateMockBrg("BHP01", "Spuit 3cc", isAktif: true, groupRekDkId: "BHP");
        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "BHP01")))
            .Returns(MayBe.From(bhpBrg));
        _satuanRepoMock.Setup(x => x.LoadEntity(It.Is<ISatuanKey>(k => k.SatuanId == "PCS")))
            .Returns(MayBe.From(new SatuanType("PCS", "Pcs")));

        var handler = CreateCreateDraftAtomicHandler();
        var command = new MutasiBrgCreateDraftCommand(
            "L01",
            "L02",
            UserId: "USER01",
            Items: [new MutasiBrgCreateDraftItem("BHP01", "B1", "invalid-date", 5m, "PCS")]);

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*ExpiredDate wajib diisi dengan format tanggal yang valid untuk barang farmasi*");
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(
            It.IsAny<MutasiBrgModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Never);
    }

    [Fact]
    public async Task CreateDraft_WithExistingMutasiBrgId_LoadsForUpdateAndReplacesItemsAtomically()
    {
        // Arrange
        var asal = LayananType.Default with { LayananId = "L01", LayananName = "Gudang Farmasi" };
        var tujuan = LayananType.Default with { LayananId = "L02", LayananName = "Rawat Inap" };
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L02")))
            .Returns(MayBe.From(tujuan));

        var existingDraft = CreateSampleDraft("MT2600099A", "L01", "L02");
        existingDraft.AddItem(MutasiBrgItemModel.Create(
            new BrgReff("OLD01", "Old Item"), "B-OLD", "2027-01-01", 1m, new SatuanType("PCS", "Pcs")));

        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600099A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(existingDraft));

        var obatBrg = CreateMockBrg("MED02", "Amoxicillin", isAktif: true, groupRekDkId: "OBT");
        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "MED02")))
            .Returns(MayBe.From(obatBrg));
        _satuanRepoMock.Setup(x => x.LoadEntity(It.Is<ISatuanKey>(k => k.SatuanId == "BOX")))
            .Returns(MayBe.From(new SatuanType("BOX", "Box")));

        var handler = CreateCreateDraftAtomicHandler();
        var command = new MutasiBrgCreateDraftCommand(
            "L01",
            "L02",
            OrderMutasiId: "",
            DispatchNote: "Updated note on retry",
            UserId: "USER01",
            MutasiBrgId: "MT2600099A",
            Items: [new MutasiBrgCreateDraftItem("MED02", "BATCH-NEW", "2028-03-15", 12m, "BOX")]);

        // Act
        var response = await handler.Handle(command, CancellationToken.None);

        // Assert
        response.MutasiBrgId.Should().Be("MT2600099A");
        _sqlDatabaseMock.Verify(x => x.ExecuteTransaction(It.IsAny<Action<SqlConnection, SqlTransaction>>()), Times.Once);
        _mutasiBrgRepoMock.Verify(x => x.LoadEntityForUpdate(
            It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600099A"),
            It.IsAny<IDbConnection>(),
            It.IsAny<IDbTransaction>()), Times.Once);
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(
            It.Is<MutasiBrgModel>(m =>
                m.MutasiBrgId == "MT2600099A" &&
                m.DispatchNote == "Updated note on retry" &&
                m.ListItem.Count == 1 &&
                m.ListItem[0].NoUrut == 1 &&
                m.ListItem[0].Brg.BrgId == "MED02" &&
                m.ListItem[0].QtyKirim == 12m),
            It.IsAny<IDbConnection>(),
            It.IsAny<IDbTransaction>()), Times.Once);
    }

    [Fact]
    public async Task CreateDraft_WithExistingMutasiBrgId_WhenNotFound_ThrowsKeyNotFoundException()
    {
        // Arrange
        var asal = LayananType.Default with { LayananId = "L01", LayananName = "Gudang Farmasi" };
        var tujuan = LayananType.Default with { LayananId = "L02", LayananName = "Rawat Inap" };
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L02")))
            .Returns(MayBe.From(tujuan));
        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.IsAny<IMutasiBrgKey>(),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe<MutasiBrgModel>.None);

        var handler = CreateCreateDraftAtomicHandler();
        var command = new MutasiBrgCreateDraftCommand("L01", "L02", MutasiBrgId: "MT_MISSING");

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("*MutasiBrg with Id 'MT_MISSING' not found*");
    }

    [Fact]
    public async Task CreateDraft_WithExistingMutasiBrgId_WhenNotDraft_ThrowsInvalidOperationException()
    {
        // Arrange
        var asal = LayananType.Default with { LayananId = "L01", LayananName = "Gudang Farmasi" };
        var tujuan = LayananType.Default with { LayananId = "L02", LayananName = "Rawat Inap" };
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L02")))
            .Returns(MayBe.From(tujuan));

        var dispatched = CreateSampleDraft("MT2600088A", "L01", "L02");
        dispatched.AddItem(MutasiBrgItemModel.Create(new BrgReff("B01", "Item"), "B1", "2027-01-01", 1m, new SatuanType("PCS", "Pcs")));
        dispatched.Dispatch("USER01");

        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600088A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(dispatched));

        var handler = CreateCreateDraftAtomicHandler();
        var command = new MutasiBrgCreateDraftCommand("L01", "L02", MutasiBrgId: "MT2600088A");

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*is not in Draft state*");
    }

    [Fact]
    public async Task CreateDraft_WithExistingMutasiBrgId_AndEmptyItemsList_ClearsExistingItems()
    {
        // Arrange
        var asal = LayananType.Default with { LayananId = "L01", LayananName = "Gudang Farmasi" };
        var tujuan = LayananType.Default with { LayananId = "L02", LayananName = "Rawat Inap" };
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L02")))
            .Returns(MayBe.From(tujuan));

        var existingDraft = CreateSampleDraft("MT2600077A", "L01", "L02");
        existingDraft.AddItem(MutasiBrgItemModel.Create(
            new BrgReff("OLD01", "Old Item"), "B-OLD", "2027-01-01", 1m, new SatuanType("PCS", "Pcs")));

        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600077A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(existingDraft));

        var handler = CreateCreateDraftAtomicHandler();
        var command = new MutasiBrgCreateDraftCommand(
            "L01",
            "L02",
            MutasiBrgId: "MT2600077A",
            Items: []);

        // Act
        var response = await handler.Handle(command, CancellationToken.None);

        // Assert
        response.MutasiBrgId.Should().Be("MT2600077A");
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(
            It.Is<MutasiBrgModel>(m =>
                m.MutasiBrgId == "MT2600077A" &&
                m.ListItem.Count == 0),
            It.IsAny<IDbConnection>(),
            It.IsAny<IDbTransaction>()), Times.Once);
    }

    [Fact]
    public async Task CreateDraft_AtomicWithSqlDatabase_LocksOrderMutasiViaLoadEntityForUpdate()
    {
        // Arrange
        var asal = LayananType.Default with { LayananId = "GUD01", LayananName = "Gudang Sentral" };
        var tujuan = LayananType.Default with { LayananId = "POLI01", LayananName = "Poli Gigi" };

        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "GUD01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "POLI01")))
            .Returns(MayBe.From(tujuan));

        var orderMutasi = new OrderMutasiModel(
            orderMutasiId: "ORD_LOCK_01",
            orderMutasiDate: DateTime.Now.AddDays(-1),
            state: OrderMutasiStateEnum.Approved,
            layananOrder: tujuan.ToReff(),
            layananTujuan: asal.ToReff(),
            approval: new ApprovalType("APPROVER", DateTime.Now),
            rejection: ApprovalType.Default,
            orderNote: "Permintaan",
            auditTrail: AuditTrailType.Default,
            listItem: []);

        _orderMutasiRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "ORD_LOCK_01"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(orderMutasi));
        _mutasiBrgRepoMock.Setup(x => x.FindActiveDraftIdByOrderMutasi(
                "ORD_LOCK_01",
                It.IsAny<IDbConnection?>(),
                It.IsAny<IDbTransaction?>()))
            .Returns((string?)null);

        var handler = CreateCreateDraftAtomicHandler();
        var command = new MutasiBrgCreateDraftCommand("GUD01", "POLI01", OrderMutasiId: "ORD_LOCK_01", UserId: "USER01");

        // Act
        var response = await handler.Handle(command, CancellationToken.None);

        // Assert
        response.MutasiBrgId.Should().NotBeNullOrWhiteSpace();
        _orderMutasiRepoMock.Verify(x => x.LoadEntityForUpdate(
            It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "ORD_LOCK_01"),
            It.IsAny<IDbConnection>(),
            It.IsAny<IDbTransaction>()), Times.Once);
        _orderMutasiRepoMock.Verify(x => x.LoadEntity(It.IsAny<IOrderMutasiKey>()), Times.Never);
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(
            It.Is<MutasiBrgModel>(m => m.OrderMutasiId == "ORD_LOCK_01"),
            It.IsAny<IDbConnection>(),
            It.IsAny<IDbTransaction>()), Times.Once);
    }

    [Fact]
    public async Task CreateDraft_WhenActiveDraftAlreadyExistsForOrderMutasi_ThrowsInvalidOperationException_AndDoesNotSave()
    {
        // Arrange
        var asal = LayananType.Default with { LayananId = "GUD01", LayananName = "Gudang Sentral" };
        var tujuan = LayananType.Default with { LayananId = "POLI01", LayananName = "Poli Gigi" };

        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "GUD01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "POLI01")))
            .Returns(MayBe.From(tujuan));

        var orderMutasi = new OrderMutasiModel(
            orderMutasiId: "ORD_DUP_01",
            orderMutasiDate: DateTime.Now.AddDays(-1),
            state: OrderMutasiStateEnum.Approved,
            layananOrder: tujuan.ToReff(),
            layananTujuan: asal.ToReff(),
            approval: new ApprovalType("APPROVER", DateTime.Now),
            rejection: ApprovalType.Default,
            orderNote: "Permintaan",
            auditTrail: AuditTrailType.Default,
            listItem: []);

        _orderMutasiRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "ORD_DUP_01"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(orderMutasi));
        _mutasiBrgRepoMock.Setup(x => x.FindActiveDraftIdByOrderMutasi(
                "ORD_DUP_01",
                It.IsAny<IDbConnection?>(),
                It.IsAny<IDbTransaction?>()))
            .Returns("MT_ACTIVE_01");

        var handler = CreateCreateDraftAtomicHandler();
        var command = new MutasiBrgCreateDraftCommand("GUD01", "POLI01", OrderMutasiId: "ORD_DUP_01", UserId: "USER01");

        // Act
        Func<Task> act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*ORD_DUP_01*MT_ACTIVE_01*");
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>()), Times.Never);
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Never);
    }

    [Fact]
    public async Task CreateDraft_WhenUpdatingExistingDraft_OnApprovedOrderMutasi_SucceedsEvenIfActiveDraftExists()
    {
        // Arrange
        var asal = LayananType.Default with { LayananId = "GUD01", LayananName = "Gudang Sentral" };
        var tujuan = LayananType.Default with { LayananId = "POLI01", LayananName = "Poli Gigi" };

        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "GUD01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "POLI01")))
            .Returns(MayBe.From(tujuan));

        var orderMutasi = new OrderMutasiModel(
            orderMutasiId: "ORD_UPD_01",
            orderMutasiDate: DateTime.Now.AddDays(-1),
            state: OrderMutasiStateEnum.Approved,
            layananOrder: tujuan.ToReff(),
            layananTujuan: asal.ToReff(),
            approval: new ApprovalType("APPROVER", DateTime.Now),
            rejection: ApprovalType.Default,
            orderNote: "Permintaan",
            auditTrail: AuditTrailType.Default,
            listItem: []);

        var existingDraft = MutasiBrgModel.Create(
            "MT2600088A", DateTime.Now, asal.ToReff(), tujuan.ToReff(), "ORD_UPD_01", "Old Note", "USER01");

        _orderMutasiRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "ORD_UPD_01"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(orderMutasi));
        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2600088A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(existingDraft));

        var handler = CreateCreateDraftAtomicHandler();
        var command = new MutasiBrgCreateDraftCommand(
            "GUD01", "POLI01", OrderMutasiId: "ORD_UPD_01", DispatchNote: "Updated Note", MutasiBrgId: "MT2600088A");

        // Act
        var response = await handler.Handle(command, CancellationToken.None);

        // Assert
        response.MutasiBrgId.Should().Be("MT2600088A");
        _mutasiBrgRepoMock.Verify(x => x.FindActiveDraftIdByOrderMutasi(
            It.IsAny<string>(), It.IsAny<IDbConnection?>(), It.IsAny<IDbTransaction?>()), Times.Never);
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(
            It.Is<MutasiBrgModel>(m => m.MutasiBrgId == "MT2600088A" && m.DispatchNote == "Updated Note"),
            It.IsAny<IDbConnection>(),
            It.IsAny<IDbTransaction>()), Times.Once);
    }

    [Theory]
    [InlineData(OrderMutasiStateEnum.Completed, "")]
    [InlineData(OrderMutasiStateEnum.ForceClosed, "")]
    [InlineData(OrderMutasiStateEnum.Cancelled, "")]
    [InlineData(OrderMutasiStateEnum.Completed, "MT_ORPHAN_01")]
    [InlineData(OrderMutasiStateEnum.ForceClosed, "MT_ORPHAN_02")]
    [InlineData(OrderMutasiStateEnum.Cancelled, "MT_ORPHAN_03")]
    public async Task CreateDraft_WhenOrderMutasiIsTerminal_ThrowsInvalidOperationException(
        OrderMutasiStateEnum terminalState,
        string mutasiBrgId)
    {
        // Arrange
        var asal = LayananType.Default with { LayananId = "GUD01", LayananName = "Gudang Sentral" };
        var tujuan = LayananType.Default with { LayananId = "POLI01", LayananName = "Poli Gigi" };

        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "GUD01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "POLI01")))
            .Returns(MayBe.From(tujuan));

        var terminalOrder = new OrderMutasiModel(
            orderMutasiId: "ORD_TERM_01",
            orderMutasiDate: DateTime.Now.AddDays(-1),
            state: terminalState,
            layananOrder: tujuan.ToReff(),
            layananTujuan: asal.ToReff(),
            approval: new ApprovalType("APPROVER", DateTime.Now),
            rejection: ApprovalType.Default,
            orderNote: "Permintaan",
            auditTrail: AuditTrailType.Default,
            listItem: []);

        _orderMutasiRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "ORD_TERM_01"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(terminalOrder));

        var handler = CreateCreateDraftAtomicHandler();
        var command = new MutasiBrgCreateDraftCommand(
            "GUD01", "POLI01", OrderMutasiId: "ORD_TERM_01", MutasiBrgId: mutasiBrgId, UserId: "USER01");

        // Act
        Func<Task> act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage($"*{terminalState}*");
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(
            It.IsAny<MutasiBrgModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Never);
    }

    [Fact]
    public async Task CreateDraft_WhenOrderMutasiIsPartiallyFulfilled_AndNoActiveDraftExists_CreatesNewDraftSuccessfully()
    {
        // Arrange
        var asal = LayananType.Default with { LayananId = "GUD01", LayananName = "Gudang Sentral" };
        var tujuan = LayananType.Default with { LayananId = "POLI01", LayananName = "Poli Gigi" };

        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "GUD01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "POLI01")))
            .Returns(MayBe.From(tujuan));

        var partialOrder = new OrderMutasiModel(
            orderMutasiId: "ORD_PART_01",
            orderMutasiDate: DateTime.Now.AddDays(-1),
            state: OrderMutasiStateEnum.PartiallyFulfilled,
            layananOrder: tujuan.ToReff(),
            layananTujuan: asal.ToReff(),
            approval: new ApprovalType("APPROVER", DateTime.Now),
            rejection: ApprovalType.Default,
            orderNote: "Permintaan bertahap",
            auditTrail: AuditTrailType.Default,
            listItem: []);

        _orderMutasiRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IOrderMutasiKey>(k => k.OrderMutasiId == "ORD_PART_01"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(partialOrder));
        _mutasiBrgRepoMock.Setup(x => x.FindActiveDraftIdByOrderMutasi(
                "ORD_PART_01",
                It.IsAny<IDbConnection?>(),
                It.IsAny<IDbTransaction?>()))
            .Returns((string?)null);

        var handler = CreateCreateDraftAtomicHandler();
        var command = new MutasiBrgCreateDraftCommand("GUD01", "POLI01", OrderMutasiId: "ORD_PART_01", UserId: "USER01");

        // Act
        var response = await handler.Handle(command, CancellationToken.None);

        // Assert
        response.MutasiBrgId.Should().NotBeNullOrWhiteSpace();
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(
            It.Is<MutasiBrgModel>(m => m.OrderMutasiId == "ORD_PART_01" && m.State == MutasiBrgStateEnum.Draft),
            It.IsAny<IDbConnection>(),
            It.IsAny<IDbTransaction>()), Times.Once);
    }

    #endregion

    #region ADD ITEM COMMAND TESTS

    [Fact]
    public async Task AddItem_NonPharmacyItem_AddsItemSuccessfully()
    {
        // Arrange
        var draft = CreateSampleDraft("MT1000001A");
        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT1000001A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(draft));

        var atkBrg = CreateMockBrg("ATK01", "Kertas HVS A4", isAktif: true, groupRekDkId: "ATK");
        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "ATK01")))
            .Returns(MayBe.From(atkBrg));

        var satuan = new SatuanType("RIM", "Rim");
        _satuanRepoMock.Setup(x => x.LoadEntity(It.Is<ISatuanKey>(k => k.SatuanId == "RIM")))
            .Returns(MayBe.From(satuan));

        var handler = CreateAddItemHandler();
        var command = new MutasiBrgAddItemCommand("MT1000001A", "ATK01", BatchNo: "", ExpiredDate: "", QtyKirim: 5m, SatuanId: "RIM");

        // Act
        await handler.Handle(command, CancellationToken.None);

        // Assert
        _sqlDatabaseMock.Verify(x => x.ExecuteTransaction(It.IsAny<Action<SqlConnection, SqlTransaction>>()), Times.Once);
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(
            It.Is<MutasiBrgModel>(m =>
                m.ListItem.Count == 1 &&
                m.ListItem[0].Brg.BrgId == "ATK01" &&
                m.ListItem[0].QtyKirim == 5m &&
                m.ListItem[0].Satuan.SatuanId == "RIM" &&
                m.ListItem[0].NoUrut == 1),
            It.IsAny<IDbConnection>(),
            It.IsAny<IDbTransaction>()), Times.Once);
    }

    [Fact]
    public async Task AddItem_PharmacyItem_WithBatchAndExpiredDate_AddsItemSuccessfully()
    {
        // Arrange
        var draft = CreateSampleDraft("MT1000002A");
        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT1000002A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(draft));

        var obatBrg = CreateMockBrg("MED01", "Paracetamol 500mg", isAktif: true, groupRekDkId: "OBT");
        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "MED01")))
            .Returns(MayBe.From(obatBrg));

        var satuan = new SatuanType("STRIP", "Strip");
        _satuanRepoMock.Setup(x => x.LoadEntity(It.Is<ISatuanKey>(k => k.SatuanId == "STRIP")))
            .Returns(MayBe.From(satuan));

        var handler = CreateAddItemHandler();
        var command = new MutasiBrgAddItemCommand("MT1000002A", "MED01", BatchNo: "BATCH-999", ExpiredDate: "2027-06-30", QtyKirim: 20m, SatuanId: "STRIP");

        // Act
        await handler.Handle(command, CancellationToken.None);

        // Assert
        _sqlDatabaseMock.Verify(x => x.ExecuteTransaction(It.IsAny<Action<SqlConnection, SqlTransaction>>()), Times.Once);
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(
            It.Is<MutasiBrgModel>(m =>
                m.ListItem.Count == 1 &&
                m.ListItem[0].Brg.BrgId == "MED01" &&
                m.ListItem[0].BatchNo == "BATCH-999" &&
                m.ListItem[0].ExpiredDate == "2027-06-30" &&
                m.ListItem[0].QtyKirim == 20m),
            It.IsAny<IDbConnection>(),
            It.IsAny<IDbTransaction>()), Times.Once);
    }

    [Fact]
    public async Task AddItem_WhenMutasiNotFound_ThrowsKeyNotFoundException()
    {
        // Arrange
        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.IsAny<IMutasiBrgKey>(),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe<MutasiBrgModel>.None);

        var handler = CreateAddItemHandler();
        var command = new MutasiBrgAddItemCommand("MT_NONE123", "B01", "B01", "2027-01-01", 1m, "PCS");

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("*MutasiBrg with Id 'MT_NONE123' not found*");
    }

    [Fact]
    public async Task AddItem_WhenMutasiNotDraft_ThrowsInvalidOperationException()
    {
        // Arrange
        var draft = CreateSampleDraft("MT1000003A");
        draft.AddItem(MutasiBrgItemModel.Create(new BrgReff("B01", "Item"), "B01", "2027-01-01", 1m, new SatuanType("PCS", "Pcs")));
        draft.Dispatch("USER01"); // State -> Dispatched

        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT1000003A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(draft));

        var handler = CreateAddItemHandler();
        var command = new MutasiBrgAddItemCommand("MT1000003A", "B01", "B01", "2027-01-01", 1m, "PCS");

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*is not in Draft state*");
    }

    [Fact]
    public async Task AddItem_WhenBarangNotFound_ThrowsKeyNotFoundException()
    {
        // Arrange
        var draft = CreateSampleDraft("MT1000004A");
        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT1000004A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(draft));

        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "B_NONE")))
            .Returns(MayBe<IBrg>.None);

        var handler = CreateAddItemHandler();
        var command = new MutasiBrgAddItemCommand("MT1000004A", "B_NONE", "", "", 1m, "PCS");

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("*BrgId 'B_NONE' not found*");
    }

    [Fact]
    public async Task AddItem_WhenBarangInactive_ThrowsInvalidOperationException()
    {
        // Arrange
        var draft = CreateSampleDraft("MT1000005A");
        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT1000005A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(draft));

        var inactiveBrg = CreateMockBrg("B_INACT", "Obat Nonaktif", isAktif: false, groupRekDkId: "OBT");
        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "B_INACT")))
            .Returns(MayBe.From(inactiveBrg));

        var handler = CreateAddItemHandler();
        var command = new MutasiBrgAddItemCommand("MT1000005A", "B_INACT", "B01", "2027-01-01", 1m, "PCS");

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.WithMessage("Barang 'Obat Nonaktif' (B_INACT) berstatus Non-Aktif.");
    }

    [Fact]
    public async Task AddItem_WhenSatuanNotFound_ThrowsKeyNotFoundException()
    {
        // Arrange
        var draft = CreateSampleDraft("MT1000006A");
        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT1000006A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(draft));

        var activeBrg = CreateMockBrg("B01", "Barang Aktif", isAktif: true, groupRekDkId: "ATK");
        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "B01")))
            .Returns(MayBe.From(activeBrg));

        _satuanRepoMock.Setup(x => x.LoadEntity(It.Is<ISatuanKey>(k => k.SatuanId == "S_NONE")))
            .Returns(MayBe<SatuanType>.None);

        var handler = CreateAddItemHandler();
        var command = new MutasiBrgAddItemCommand("MT1000006A", "B01", "", "", 1m, "S_NONE");

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("*SatuanId 'S_NONE' not found*");
    }

    [Fact]
    public async Task AddItem_PharmacyItem_WithEmptyBatchNo_AndValidExpiredDate_AddsItemSuccessfully()
    {
        // Arrange
        var draft = CreateSampleDraft("MT1000007A");
        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT1000007A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(draft));

        var obatBrg = CreateMockBrg("MED02", "Amoxicillin", isAktif: true, groupRekDkId: "OBT");
        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "MED02")))
            .Returns(MayBe.From(obatBrg));

        var satuan = new SatuanType("BOX", "Box");
        _satuanRepoMock.Setup(x => x.LoadEntity(It.Is<ISatuanKey>(k => k.SatuanId == "BOX")))
            .Returns(MayBe.From(satuan));

        var handler = CreateAddItemHandler();
        var command = new MutasiBrgAddItemCommand("MT1000007A", "MED02", BatchNo: "", ExpiredDate: "2027-01-01", QtyKirim: 10m, SatuanId: "BOX");

        // Act
        await handler.Handle(command, CancellationToken.None);

        // Assert
        _sqlDatabaseMock.Verify(x => x.ExecuteTransaction(It.IsAny<Action<SqlConnection, SqlTransaction>>()), Times.Once);
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(
            It.Is<MutasiBrgModel>(m =>
                m.ListItem.Count == 1 &&
                m.ListItem[0].Brg.BrgId == "MED02" &&
                m.ListItem[0].BatchNo == "" &&
                m.ListItem[0].ExpiredDate == "2027-01-01" &&
                m.ListItem[0].QtyKirim == 10m),
            It.IsAny<IDbConnection>(),
            It.IsAny<IDbTransaction>()), Times.Once);
    }

    [Fact]
    public async Task AddItem_PharmacyItem_MissingOrInvalidExpiredDate_ThrowsArgumentException()
    {
        // Arrange
        var draft = CreateSampleDraft("MT1000008A");
        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT1000008A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(draft));

        var bhpBrg = CreateMockBrg("BHP01", "Spuit 3cc", isAktif: true, groupRekDkId: "BHP");
        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "BHP01")))
            .Returns(MayBe.From(bhpBrg));

        var satuan = new SatuanType("PCS", "Pcs");
        _satuanRepoMock.Setup(x => x.LoadEntity(It.Is<ISatuanKey>(k => k.SatuanId == "PCS")))
            .Returns(MayBe.From(satuan));

        var handler = CreateAddItemHandler();
        var command = new MutasiBrgAddItemCommand("MT1000008A", "BHP01", BatchNo: "BATCH-1", ExpiredDate: "not-a-date", QtyKirim: 10m, SatuanId: "PCS");

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        var ex = await act.Should().ThrowAsync<ArgumentException>();
        ex.WithMessage("*ExpiredDate wajib diisi dengan format tanggal yang valid untuk barang farmasi*");
    }

    [Fact]
    public async Task AddItem_WhenQtyKirimZeroOrNegative_ThrowsArgumentException()
    {
        // Arrange
        var handler = CreateAddItemHandler();
        var command = new MutasiBrgAddItemCommand("MT1000001A", "B01", "", "", 0m, "PCS");

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        var ex = await act.Should().ThrowAsync<ArgumentException>();
        ex.WithMessage("*QtyKirim harus lebih dari 0*");
    }

    #endregion

    #region REMOVE ITEM COMMAND TESTS

    [Fact]
    public async Task RemoveItem_ValidDraftItem_RemovesItemSuccessfully()
    {
        // Arrange
        var draft = CreateSampleDraft("MT1000010A");
        var item1 = MutasiBrgItemModel.Create(1, new BrgReff("B01", "Barang 1"), "", "", 5m, new SatuanType("PCS", "Pcs"));
        var item2 = MutasiBrgItemModel.Create(2, new BrgReff("B02", "Barang 2"), "", "", 10m, new SatuanType("PCS", "Pcs"));
        draft.AddItem(item1);
        draft.AddItem(item2);

        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT1000010A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(draft));

        var handler = CreateRemoveItemHandler();
        var command = new MutasiBrgRemoveItemCommand("MT1000010A", NoUrut: 1, UserId: "USER01");

        // Act
        await handler.Handle(command, CancellationToken.None);

        // Assert
        _sqlDatabaseMock.Verify(x => x.ExecuteTransaction(It.IsAny<Action<SqlConnection, SqlTransaction>>()), Times.Once);
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(
            It.Is<MutasiBrgModel>(m =>
                m.ListItem.Count == 1 &&
                m.ListItem[0].Brg.BrgId == "B02" &&
                m.ListItem[0].NoUrut == 1), // Reordered to 1
            It.IsAny<IDbConnection>(),
            It.IsAny<IDbTransaction>()), Times.Once);
    }

    [Fact]
    public async Task RemoveItem_WhenMutasiNotFound_ThrowsKeyNotFoundException()
    {
        // Arrange
        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.IsAny<IMutasiBrgKey>(),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe<MutasiBrgModel>.None);

        var handler = CreateRemoveItemHandler();
        var command = new MutasiBrgRemoveItemCommand("MT_NONE123", NoUrut: 1);

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("*MutasiBrg with Id 'MT_NONE123' not found*");
    }

    [Fact]
    public async Task RemoveItem_WhenMutasiNotDraft_ThrowsInvalidOperationException()
    {
        // Arrange
        var draft = CreateSampleDraft("MT1000011A");
        draft.AddItem(MutasiBrgItemModel.Create(new BrgReff("B01", "Barang"), "", "", 1m, new SatuanType("PCS", "Pcs")));
        draft.Dispatch("USER01"); // State -> Dispatched

        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT1000011A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(draft));

        var handler = CreateRemoveItemHandler();
        var command = new MutasiBrgRemoveItemCommand("MT1000011A", NoUrut: 1);

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*is not in Draft state*");
    }

    [Fact]
    public async Task RemoveItem_WhenItemNotFound_ThrowsArgumentException()
    {
        // Arrange
        var draft = CreateSampleDraft("MT1000012A");
        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT1000012A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(draft));

        var handler = CreateRemoveItemHandler();
        var command = new MutasiBrgRemoveItemCommand("MT1000012A", NoUrut: 99);

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        var ex = await act.Should().ThrowAsync<ArgumentException>();
        ex.WithMessage("*Item dengan NoUrut 99 tidak ditemukan*");
    }

    [Fact]
    public async Task RemoveItem_WhenNoUrutInvalid_ThrowsArgumentException()
    {
        // Arrange
        var handler = CreateRemoveItemHandler();
        var command = new MutasiBrgRemoveItemCommand("MT1000012A", NoUrut: 0);

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task CreateDraft_WithCustomBusinessDate_UsesTglJamProviderNow()
    {
        // Arrange
        var businessNow = new DateTime(2024, 6, 6, 9, 0, 0);
        var tglJamMock = new Mock<ITglJamProvider>();
        tglJamMock.Setup(x => x.Now).Returns(businessNow);

        var asal = LayananType.Default with { LayananId = "L01", LayananName = "Gudang Farmasi" };
        var tujuan = LayananType.Default with { LayananId = "L02", LayananName = "Rawat Inap" };
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L01")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "L02")))
            .Returns(MayBe.From(tujuan));

        MutasiBrgModel? savedMutasi = null;
        _mutasiBrgRepoMock
            .Setup(x => x.SaveChanges(It.IsAny<MutasiBrgModel>()))
            .Callback<MutasiBrgModel>(m => savedMutasi = m);

        var handler = new MutasiBrgCreateDraftHandler(
            _layananRepoMock.Object,
            _orderMutasiRepoMock.Object,
            _mutasiBrgRepoMock.Object,
            tglJamMock.Object);

        // Act
        await handler.Handle(new MutasiBrgCreateDraftCommand("L01", "L02", UserId: "USER01"), CancellationToken.None);

        // Assert
        savedMutasi.Should().NotBeNull();
        savedMutasi!.MutasiBrgDate.Should().Be(businessNow);
        savedMutasi.AuditTrail.Created.Timestamp.Should().Be(businessNow);
    }

    #endregion

    #region BATCH AVAILABILITY VALIDATION TESTS (OC-INV-MUTASI-BUG-002)

    private void SetupCreateDraftMasterData(string brgId, string groupRekDkId = "OBT")
    {
        var asal = LayananType.Default with { LayananId = "4FM02", LayananName = "Depo Farmasi" };
        var tujuan = LayananType.Default with { LayananId = "4FM01", LayananName = "Gudang Farmasi" };
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "4FM02")))
            .Returns(MayBe.From(asal));
        _layananRepoMock.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "4FM01")))
            .Returns(MayBe.From(tujuan));

        var brg = CreateMockBrg(brgId, $"Barang {brgId}", isAktif: true, groupRekDkId: groupRekDkId);
        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == brgId)))
            .Returns(MayBe.From(brg));

        var satuan = new SatuanType("PCS", "Pcs");
        _satuanRepoMock.Setup(x => x.LoadEntity(It.Is<ISatuanKey>(k => k.SatuanId == "PCS")))
            .Returns(MayBe.From(satuan));
    }

    [Fact]
    public async Task CreateDraft_WithValidBatchStock_SavesSuccessfully()
    {
        // Arrange
        SetupCreateDraftMasterData("MED01");
        _legacyStockReadPortMock.Setup(x => x.ListBalancesAtLocation("MED01", "4FM02"))
            .Returns([Balance("MED01", "4FM02", "BATCH-A", new DateTime(2027, 1, 1), 10m)]);

        var handler = CreateCreateDraftWithStockHandler();
        var command = new MutasiBrgCreateDraftCommand(
            "4FM02", "4FM01",
            Items: [new MutasiBrgCreateDraftItem("MED01", "BATCH-A", "2027-01-01", 5m, "PCS")]);

        // Act
        var response = await handler.Handle(command, CancellationToken.None);

        // Assert
        response.MutasiBrgId.Should().NotBeNullOrWhiteSpace();
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Once);
    }

    [Fact]
    public async Task CreateDraft_WithValidNonBatchStock_SavesSuccessfully()
    {
        // Arrange
        SetupCreateDraftMasterData("6.GELA.H", groupRekDkId: "BHP");
        _legacyStockReadPortMock.Setup(x => x.ListBalancesAtLocation("6.GELA.H", "4FM02"))
            .Returns([Balance("6.GELA.H", "4FM02", "", new DateTime(3000, 1, 1), 12m)]);

        var handler = CreateCreateDraftWithStockHandler();
        var command = new MutasiBrgCreateDraftCommand(
            "4FM02", "4FM01",
            Items: [new MutasiBrgCreateDraftItem("6.GELA.H", "", "3000-01-01", 4m, "PCS")]);

        // Act
        var response = await handler.Handle(command, CancellationToken.None);

        // Assert
        response.MutasiBrgId.Should().NotBeNullOrWhiteSpace();
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Once);
    }

    [Fact]
    public async Task CreateDraft_WhenBatchNotAvailable_ThrowsInvalidOperationException()
    {
        // Arrange
        SetupCreateDraftMasterData("6.GELA.H", groupRekDkId: "BHP");
        _legacyStockReadPortMock.Setup(x => x.ListBalancesAtLocation("6.GELA.H", "4FM02"))
            .Returns([]);

        var handler = CreateCreateDraftWithStockHandler();
        var command = new MutasiBrgCreateDraftCommand(
            "4FM02", "4FM01",
            Items: [new MutasiBrgCreateDraftItem("6.GELA.H", "e", "3000-01-01", 2m, "PCS")]);

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.WithMessage("*Batch: 'e'*6.GELA.H*4FM02*");
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Never);
    }

    [Fact]
    public async Task CreateDraft_WhenTotalQtyExceedsBatchStock_ThrowsInvalidOperationException()
    {
        // Arrange
        SetupCreateDraftMasterData("MED01");
        _legacyStockReadPortMock.Setup(x => x.ListBalancesAtLocation("MED01", "4FM02"))
            .Returns([Balance("MED01", "4FM02", "BATCH-A", new DateTime(2027, 1, 1), 10m)]);

        var handler = CreateCreateDraftWithStockHandler();
        var command = new MutasiBrgCreateDraftCommand(
            "4FM02", "4FM01",
            Items:
            [
                new MutasiBrgCreateDraftItem("MED01", "BATCH-A", "2027-01-01", 6m, "PCS"),
                new MutasiBrgCreateDraftItem("MED01", "BATCH-A", "2027-01-01", 6m, "PCS")
            ]);

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.WithMessage("*MED01*Batch: 'BATCH-A'*4FM02*Tersedia: 10*Dibutuhkan: 12*");
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Never);
    }

    [Fact]
    public async Task AddItem_WithValidBatchStock_AddsItemSuccessfully()
    {
        // Arrange
        var draft = CreateSampleDraft("MT2000001A", asalId: "4FM02", tujuanId: "4FM01");
        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2000001A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(draft));

        var brg = CreateMockBrg("MED01", "Paracetamol", isAktif: true, groupRekDkId: "OBT");
        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "MED01")))
            .Returns(MayBe.From(brg));
        _satuanRepoMock.Setup(x => x.LoadEntity(It.Is<ISatuanKey>(k => k.SatuanId == "PCS")))
            .Returns(MayBe.From(new SatuanType("PCS", "Pcs")));
        _legacyStockReadPortMock.Setup(x => x.ListBalancesAtLocation("MED01", "4FM02"))
            .Returns([Balance("MED01", "4FM02", "BATCH-A", new DateTime(2027, 1, 1), 10m)]);

        var handler = CreateAddItemWithStockHandler();
        var command = new MutasiBrgAddItemCommand("MT2000001A", "MED01", "BATCH-A", "2027-01-01", 4m, "PCS");

        // Act
        await handler.Handle(command, CancellationToken.None);

        // Assert
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(
            It.Is<MutasiBrgModel>(m => m.ListItem.Count == 1 && m.ListItem[0].BatchNo == "BATCH-A"),
            It.IsAny<IDbConnection>(),
            It.IsAny<IDbTransaction>()), Times.Once);
    }

    [Fact]
    public async Task AddItem_WithValidNonBatchStock_AddsItemSuccessfully()
    {
        // Arrange
        var draft = CreateSampleDraft("MT2000002A", asalId: "4FM02", tujuanId: "4FM01");
        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2000002A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(draft));

        var brg = CreateMockBrg("6.GELA.H", "Gelang Pasien", isAktif: true, groupRekDkId: "BHP");
        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "6.GELA.H")))
            .Returns(MayBe.From(brg));
        _satuanRepoMock.Setup(x => x.LoadEntity(It.Is<ISatuanKey>(k => k.SatuanId == "PCS")))
            .Returns(MayBe.From(new SatuanType("PCS", "Pcs")));
        _legacyStockReadPortMock.Setup(x => x.ListBalancesAtLocation("6.GELA.H", "4FM02"))
            .Returns([Balance("6.GELA.H", "4FM02", "", new DateTime(3000, 1, 1), 8m)]);

        var handler = CreateAddItemWithStockHandler();
        var command = new MutasiBrgAddItemCommand("MT2000002A", "6.GELA.H", "", "3000-01-01", 3m, "PCS");

        // Act
        await handler.Handle(command, CancellationToken.None);

        // Assert
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(
            It.Is<MutasiBrgModel>(m => m.ListItem.Count == 1 && m.ListItem[0].BatchNo == ""),
            It.IsAny<IDbConnection>(),
            It.IsAny<IDbTransaction>()), Times.Once);
    }

    [Fact]
    public async Task AddItem_WhenBatchNotAvailable_ThrowsInvalidOperationException()
    {
        // Arrange
        var draft = CreateSampleDraft("MT2000003A", asalId: "4FM02", tujuanId: "4FM01");
        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2000003A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(draft));

        var brg = CreateMockBrg("6.GELA.H", "Gelang Pasien", isAktif: true, groupRekDkId: "BHP");
        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "6.GELA.H")))
            .Returns(MayBe.From(brg));
        _satuanRepoMock.Setup(x => x.LoadEntity(It.Is<ISatuanKey>(k => k.SatuanId == "PCS")))
            .Returns(MayBe.From(new SatuanType("PCS", "Pcs")));
        _legacyStockReadPortMock.Setup(x => x.ListBalancesAtLocation("6.GELA.H", "4FM02"))
            .Returns([]);

        var handler = CreateAddItemWithStockHandler();
        var command = new MutasiBrgAddItemCommand("MT2000003A", "6.GELA.H", "e", "3000-01-01", 1m, "PCS");

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.WithMessage("*Batch: 'e'*6.GELA.H*4FM02*");
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Never);
    }

    [Fact]
    public async Task AddItem_WhenNonBatchStockEmpty_ThrowsInvalidOperationExceptionWithNonBatchContext()
    {
        // Arrange
        var draft = CreateSampleDraft("MT2000004A", asalId: "4FM02", tujuanId: "4FM01");
        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2000004A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(draft));

        var brg = CreateMockBrg("6.GELA.H", "Gelang Pasien", isAktif: true, groupRekDkId: "BHP");
        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "6.GELA.H")))
            .Returns(MayBe.From(brg));
        _satuanRepoMock.Setup(x => x.LoadEntity(It.Is<ISatuanKey>(k => k.SatuanId == "PCS")))
            .Returns(MayBe.From(new SatuanType("PCS", "Pcs")));
        _legacyStockReadPortMock.Setup(x => x.ListBalancesAtLocation("6.GELA.H", "4FM02"))
            .Returns([]);

        var handler = CreateAddItemWithStockHandler();
        var command = new MutasiBrgAddItemCommand("MT2000004A", "6.GELA.H", "", "3000-01-01", 1m, "PCS");

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.WithMessage("*Non-Batch*6.GELA.H*4FM02*");
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Never);
    }

    [Fact]
    public async Task AddItem_WhenAccumulatedDraftQtyExceedsBatchStock_ThrowsInvalidOperationException()
    {
        // Arrange
        var draft = CreateSampleDraft("MT2000005A", asalId: "4FM02", tujuanId: "4FM01");
        var satuan = new SatuanType("PCS", "Pcs");
        draft.AddItem(MutasiBrgItemModel.Create(new BrgReff("MED01", "Paracetamol"), "BATCH-A", "2027-01-01", 7m, satuan));

        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2000005A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(draft));

        var brg = CreateMockBrg("MED01", "Paracetamol", isAktif: true, groupRekDkId: "OBT");
        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "MED01")))
            .Returns(MayBe.From(brg));
        _satuanRepoMock.Setup(x => x.LoadEntity(It.Is<ISatuanKey>(k => k.SatuanId == "PCS")))
            .Returns(MayBe.From(satuan));
        _legacyStockReadPortMock.Setup(x => x.ListBalancesAtLocation("MED01", "4FM02"))
            .Returns([Balance("MED01", "4FM02", "BATCH-A", new DateTime(2027, 1, 1), 10m)]);

        var handler = CreateAddItemWithStockHandler();
        var command = new MutasiBrgAddItemCommand("MT2000005A", "MED01", "BATCH-A", "2027-01-01", 4m, "PCS");

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.WithMessage("*MED01*Batch: 'BATCH-A'*4FM02*Tersedia: 10*Dibutuhkan: 11*");
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Never);
    }

    [Theory]
    [InlineData("BHP", "")]
    [InlineData("OBT", "3000-01-01")]
    public async Task CreateDraft_PharmacyWithEmptyOrSentinelExpiredDate_WhenNoEdStockExists_SavesWithEmptyExpiredDate(
        string groupRekDkId,
        string inputExpiredDate)
    {
        // Arrange
        SetupCreateDraftMasterData("6.GELA.H", groupRekDkId: groupRekDkId);
        _legacyStockReadPortMock.Setup(x => x.ListBalancesAtLocation("6.GELA.H", "4FM02"))
            .Returns(
            [
                Balance("6.GELA.H", "4FM02", "", new DateTime(3000, 1, 1), 5m),
                Balance("6.GELA.H", "4FM02", "", new DateTime(2028, 1, 1), 7m)
            ]);

        MutasiBrgModel? saved = null;
        _mutasiBrgRepoMock
            .Setup(x => x.SaveChanges(It.IsAny<MutasiBrgModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()))
            .Callback<MutasiBrgModel, IDbConnection, IDbTransaction>((m, _, _) => saved = m);

        var handler = CreateCreateDraftWithStockHandler();
        var command = new MutasiBrgCreateDraftCommand(
            "4FM02", "4FM01",
            Items: [new MutasiBrgCreateDraftItem("6.GELA.H", "", inputExpiredDate, 4m, "PCS")]);

        // Act
        var response = await handler.Handle(command, CancellationToken.None);

        // Assert
        response.MutasiBrgId.Should().NotBeNullOrWhiteSpace();
        saved.Should().NotBeNull();
        saved!.ListItem.Should().ContainSingle();
        saved.ListItem[0].ExpiredDate.Should().Be(string.Empty);
    }

    [Fact]
    public async Task CreateDraft_PharmacyWithEmptyExpiredDate_WhenOnlyDatedStockExists_ThrowsArgumentException()
    {
        // Arrange
        SetupCreateDraftMasterData("1.FURO", groupRekDkId: "OBT");
        _legacyStockReadPortMock.Setup(x => x.ListBalancesAtLocation("1.FURO", "4FM02"))
            .Returns([Balance("1.FURO", "4FM02", "", new DateTime(2029, 4, 1), 50m)]);

        var handler = CreateCreateDraftWithStockHandler();
        var command = new MutasiBrgCreateDraftCommand(
            "4FM02", "4FM01",
            Items: [new MutasiBrgCreateDraftItem("1.FURO", "", "", 5m, "PCS")]);

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        var ex = await act.Should().ThrowAsync<ArgumentException>();
        ex.WithMessage("*ExpiredDate wajib diisi dengan format tanggal yang valid untuk barang farmasi (OBT)*");
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Never);
    }

    [Fact]
    public async Task CreateDraft_PharmacyWithInvalidExpiredDate_EvenWhenNoEdStockExists_ThrowsArgumentException()
    {
        // Arrange
        SetupCreateDraftMasterData("6.GELA.H", groupRekDkId: "BHP");
        _legacyStockReadPortMock.Setup(x => x.ListBalancesAtLocation("6.GELA.H", "4FM02"))
            .Returns([Balance("6.GELA.H", "4FM02", "", new DateTime(3000, 1, 1), 5m)]);

        var handler = CreateCreateDraftWithStockHandler();
        var command = new MutasiBrgCreateDraftCommand(
            "4FM02", "4FM01",
            Items: [new MutasiBrgCreateDraftItem("6.GELA.H", "", "invalid-date", 2m, "PCS")]);

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        var ex = await act.Should().ThrowAsync<ArgumentException>();
        ex.WithMessage("*ExpiredDate wajib diisi dengan format tanggal yang valid untuk barang farmasi (BHP)*");
    }

    [Fact]
    public async Task CreateDraft_MultiLotNonBatchDifferentEd_WhenSelectedLotQtyExceeded_ThrowsInvalidOperationException()
    {
        // Arrange
        SetupCreateDraftMasterData("1.FURO", groupRekDkId: "OBT");
        _legacyStockReadPortMock.Setup(x => x.ListBalancesAtLocation("1.FURO", "4FM02"))
            .Returns(
            [
                Balance("1.FURO", "4FM02", "", new DateTime(2029, 4, 1), 50m),
                Balance("1.FURO", "4FM02", "", new DateTime(2029, 8, 1), 20m)
            ]);

        var handler = CreateCreateDraftWithStockHandler();
        var command = new MutasiBrgCreateDraftCommand(
            "4FM02", "4FM01",
            Items: [new MutasiBrgCreateDraftItem("1.FURO", "", "2029-04-01", 60m, "PCS")]);

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.WithMessage("*1.FURO*Non-Batch*2029-04-01*Tersedia: 50*Dibutuhkan: 60*");
    }

    [Fact]
    public async Task AddItem_PharmacyWithEmptyExpiredDate_WhenNoEdStockExists_SavesWithEmptyExpiredDate()
    {
        // Arrange
        var draft = CreateSampleDraft("MT2000006A", asalId: "4FM02", tujuanId: "4FM01");
        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2000006A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(draft));

        var brg = CreateMockBrg("2 CATS 3", "Catgut", isAktif: true, groupRekDkId: "BHP");
        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "2 CATS 3")))
            .Returns(MayBe.From(brg));
        _satuanRepoMock.Setup(x => x.LoadEntity(It.Is<ISatuanKey>(k => k.SatuanId == "PCS")))
            .Returns(MayBe.From(new SatuanType("PCS", "Pcs")));
        _legacyStockReadPortMock.Setup(x => x.ListBalancesAtLocation("2 CATS 3", "4FM02"))
            .Returns([Balance("2 CATS 3", "4FM02", "", new DateTime(3000, 1, 1), 10m)]);

        var handler = CreateAddItemWithStockHandler();
        var command = new MutasiBrgAddItemCommand("MT2000006A", "2 CATS 3", "", "", 3m, "PCS");

        // Act
        await handler.Handle(command, CancellationToken.None);

        // Assert
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(
            It.Is<MutasiBrgModel>(m => m.ListItem.Count == 1 && m.ListItem[0].ExpiredDate == ""),
            It.IsAny<IDbConnection>(),
            It.IsAny<IDbTransaction>()), Times.Once);
    }

    [Fact]
    public async Task AddItem_PharmacyWithEmptyExpiredDate_WhenOnlyDatedStockExists_ThrowsArgumentException()
    {
        // Arrange
        var draft = CreateSampleDraft("MT2000007A", asalId: "4FM02", tujuanId: "4FM01");
        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2000007A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(draft));

        var brg = CreateMockBrg("1.FURO", "Furosemide", isAktif: true, groupRekDkId: "OBT");
        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "1.FURO")))
            .Returns(MayBe.From(brg));
        _satuanRepoMock.Setup(x => x.LoadEntity(It.Is<ISatuanKey>(k => k.SatuanId == "PCS")))
            .Returns(MayBe.From(new SatuanType("PCS", "Pcs")));
        _legacyStockReadPortMock.Setup(x => x.ListBalancesAtLocation("1.FURO", "4FM02"))
            .Returns([Balance("1.FURO", "4FM02", "", new DateTime(2029, 4, 1), 50m)]);

        var handler = CreateAddItemWithStockHandler();
        var command = new MutasiBrgAddItemCommand("MT2000007A", "1.FURO", "", "", 3m, "PCS");

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        var ex = await act.Should().ThrowAsync<ArgumentException>();
        ex.WithMessage("*ExpiredDate wajib diisi dengan format tanggal yang valid untuk barang farmasi (OBT)*");
    }

    [Fact]
    public async Task CreateDraft_NonPharmacyWithNoEdLotZeroStock_ThrowsInvalidOperationException()
    {
        // Arrange
        SetupCreateDraftMasterData("ATK01", groupRekDkId: "ATK");
        _legacyStockReadPortMock.Setup(x => x.ListBalancesAtLocation("ATK01", "4FM02"))
            .Returns([Balance("ATK01", "4FM02", "", new DateTime(2028, 1, 1), 10m)]);

        var handler = CreateCreateDraftWithStockHandler();
        var command = new MutasiBrgCreateDraftCommand(
            "4FM02", "4FM01",
            Items: [new MutasiBrgCreateDraftItem("ATK01", "", "", 2m, "PCS")]);

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.WithMessage("*Non-Batch*tanpa ED*ATK01*4FM02*");
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Never);
    }

    [Fact]
    public async Task AddItem_NonPharmacyWithNoEdLotZeroStock_ThrowsInvalidOperationException()
    {
        // Arrange
        var draft = CreateSampleDraft("MT2000008A", asalId: "4FM02", tujuanId: "4FM01");
        _mutasiBrgRepoMock.Setup(x => x.LoadEntityForUpdate(
                It.Is<IMutasiBrgKey>(k => k.MutasiBrgId == "MT2000008A"),
                It.IsAny<IDbConnection>(),
                It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(draft));

        var brg = CreateMockBrg("ATK01", "Kertas HVS", isAktif: true, groupRekDkId: "ATK");
        _brgRepoMock.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "ATK01")))
            .Returns(MayBe.From(brg));
        _satuanRepoMock.Setup(x => x.LoadEntity(It.Is<ISatuanKey>(k => k.SatuanId == "PCS")))
            .Returns(MayBe.From(new SatuanType("PCS", "Pcs")));
        _legacyStockReadPortMock.Setup(x => x.ListBalancesAtLocation("ATK01", "4FM02"))
            .Returns([Balance("ATK01", "4FM02", "BATCH-X", new DateTime(2028, 1, 1), 5m)]);

        var handler = CreateAddItemWithStockHandler();
        var command = new MutasiBrgAddItemCommand("MT2000008A", "ATK01", "BATCH-X", "", 1m, "PCS");

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.WithMessage("*Batch: 'BATCH-X'*tanpa ED*ATK01*4FM02*");
        _mutasiBrgRepoMock.Verify(x => x.SaveChanges(It.IsAny<MutasiBrgModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Never);
    }

    #endregion
}
