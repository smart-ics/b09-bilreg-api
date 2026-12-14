using System.Data;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext.RequestStokFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Infrastructure.InventoryContext.RequestStokFeature;
using FluentAssertions;
using Moq;
using Xunit;

namespace Bilreg.Test.InventoryContext.RequestStokFeature;

public class RequestStokRepoTest
{
    private readonly Mock<IRequestStokDal> _dalMock = new();

    private RequestStokRepo CreateSut() => new(_dalMock.Object);

    private static RequestStokModel CreateSampleModel(
        string id = "RS001",
        bool isClosed = false,
        RequestStokPriorityEnum priority = RequestStokPriorityEnum.Cito)
    {
        var now = new DateTime(2026, 12, 3, 10, 0, 0);
        var audit = new AuditTrailType(
            new AuditInfoType("USR01", now),
            new AuditInfoType("USR01", now),
            AuditInfoType.Default);

        return new RequestStokModel(
            id,
            new BrgReff("BRG001", "Paracetamol"),
            new LayananReff("LYN001", "Poli Umum"),
            10m,
            4m,
            isClosed,
            new SatuanReff("TAB", "Tablet"),
            GroupRekDkType.Obat,
            now,
            audit,
            priority);
    }

    private static RequestStokDto CreateSampleDto(
        string id = "RS001",
        bool isClosed = false,
        int priority = (int)RequestStokPriorityEnum.Cito)
    {
        var now = new DateTime(2026, 12, 3, 10, 0, 0);
        return new RequestStokDto(
            id,
            "BRG001",
            "Paracetamol",
            "LYN001",
            "Poli Umum",
            10m,
            4m,
            isClosed,
            "TAB",
            "Tablet",
            "OBT",
            "Obat",
            now,
            "USR01",
            now,
            "USR01",
            now,
            string.Empty,
            new DateTime(3000, 1, 1),
            priority);
    }

    [Fact]
    public void SaveChanges_WhenNew_ShouldCallInsert()
    {
        var model = CreateSampleModel();
        _dalMock.Setup(x => x.GetData(It.Is<IRequestStokKey>(k => k.RequestStokId == "RS001")))
            .Returns((RequestStokDto?)null!);

        var sut = CreateSut();
        sut.SaveChanges(model);

        _dalMock.Verify(x => x.Insert(It.Is<RequestStokDto>(d =>
            d.RequestStokId == "RS001" &&
            d.BrgId == "BRG001" &&
            d.LayananId == "LYN001" &&
            d.RequestQty == 10m &&
            d.ReceivedQty == 4m &&
            !d.IsClosed)), Times.Once);
        _dalMock.Verify(x => x.Update(It.IsAny<RequestStokDto>()), Times.Never);
    }

    [Fact]
    public void SaveChanges_WhenExisting_ShouldCallUpdate()
    {
        var model = CreateSampleModel(isClosed: true);
        _dalMock.Setup(x => x.GetData(It.Is<IRequestStokKey>(k => k.RequestStokId == "RS001")))
            .Returns(CreateSampleDto());

        var sut = CreateSut();
        sut.SaveChanges(model);

        _dalMock.Verify(x => x.Update(It.Is<RequestStokDto>(d =>
            d.RequestStokId == "RS001" &&
            d.IsClosed)), Times.Once);
        _dalMock.Verify(x => x.Insert(It.IsAny<RequestStokDto>()), Times.Never);
    }

    [Fact]
    public void SaveChanges_WithConnAndTrans_WhenNew_ShouldPassConnAndTransToDal()
    {
        var connMock = new Mock<IDbConnection>();
        var transMock = new Mock<IDbTransaction>();
        var model = CreateSampleModel();
        _dalMock.Setup(x => x.GetData(It.Is<IRequestStokKey>(k => k.RequestStokId == "RS001"), connMock.Object, transMock.Object))
            .Returns((RequestStokDto?)null);

        var sut = CreateSut();
        sut.SaveChanges(model, connMock.Object, transMock.Object);

        _dalMock.Verify(x => x.Insert(
            It.Is<RequestStokDto>(d => d.RequestStokId == "RS001"),
            connMock.Object,
            transMock.Object), Times.Once);
        _dalMock.Verify(x => x.Update(It.IsAny<RequestStokDto>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction?>()), Times.Never);
    }

    [Fact]
    public void SaveChanges_WithConnAndTrans_WhenExisting_ShouldUpdateWithConnAndTrans()
    {
        var connMock = new Mock<IDbConnection>();
        var transMock = new Mock<IDbTransaction>();
        var model = CreateSampleModel(isClosed: true);
        _dalMock.Setup(x => x.GetData(It.Is<IRequestStokKey>(k => k.RequestStokId == "RS001"), connMock.Object, transMock.Object))
            .Returns(CreateSampleDto());

        var sut = CreateSut();
        sut.SaveChanges(model, connMock.Object, transMock.Object);

        _dalMock.Verify(x => x.Update(
            It.Is<RequestStokDto>(d => d.RequestStokId == "RS001" && d.IsClosed),
            connMock.Object,
            transMock.Object), Times.Once);
    }

    [Fact]
    public void LoadByLayananBrgForUpdate_WhenFound_ShouldReturnModel()
    {
        var connMock = new Mock<IDbConnection>();
        var transMock = new Mock<IDbTransaction>();
        _dalMock.Setup(x => x.GetByLayananBrgForUpdate("LYN001", "BRG001", connMock.Object, transMock.Object))
            .Returns(CreateSampleDto());

        var sut = CreateSut();
        var result = sut.LoadByLayananBrgForUpdate("LYN001", "BRG001", connMock.Object, transMock.Object);

        result.HasValue.Should().BeTrue();
        result.Value.RequestStokId.Should().Be("RS001");
        result.Value.RequestQty.Should().Be(10m);
        result.Value.ReceivedQty.Should().Be(4m);
        result.Value.OutstandingQty.Should().Be(6m);
    }

    [Fact]
    public void LoadByLayananBrg_WhenNotFound_ShouldReturnNone()
    {
        _dalMock.Setup(x => x.GetByLayananBrg("LYN001", "BRG_NONE"))
            .Returns((RequestStokDto?)null);

        var sut = CreateSut();
        var result = sut.LoadByLayananBrg("LYN001", "BRG_NONE");

        result.HasValue.Should().BeFalse();
    }

    [Fact]
    public void ListOpen_ShouldMapAllDtosToModels()
    {
        _dalMock.Setup(x => x.ListOpen())
            .Returns([
                CreateSampleDto("RS001", priority: (int)RequestStokPriorityEnum.Cito),
                CreateSampleDto("RS002", priority: (int)RequestStokPriorityEnum.Rutin)
            ]);

        var sut = CreateSut();
        var result = sut.ListOpen().ToList();

        result.Should().HaveCount(2);
        result[0].RequestStokId.Should().Be("RS001");
        result[0].Priority.Should().Be(RequestStokPriorityEnum.Cito);
        result[1].RequestStokId.Should().Be("RS002");
        result[1].Priority.Should().Be(RequestStokPriorityEnum.Rutin);
    }

    [Fact]
    public void SaveChanges_WhenRutin_ShouldPersistPriorityZero()
    {
        var model = CreateSampleModel(priority: RequestStokPriorityEnum.Rutin);
        _dalMock.Setup(x => x.GetData(It.Is<IRequestStokKey>(k => k.RequestStokId == "RS001")))
            .Returns((RequestStokDto?)null!);

        var sut = CreateSut();
        sut.SaveChanges(model);

        _dalMock.Verify(x => x.Insert(It.Is<RequestStokDto>(d =>
            d.RequestStokId == "RS001" &&
            d.Priority == (int)RequestStokPriorityEnum.Rutin)), Times.Once);
    }

    [Fact]
    public void ListInFlightSummary_WhenKeysEmpty_ShouldReturnEmptyWithoutCallingDal()
    {
        var sut = CreateSut();
        var result = sut.ListInFlightSummary([]);

        result.Should().BeEmpty();
        _dalMock.Verify(
            x => x.ListInTransitQty(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<IReadOnlyCollection<string>>()),
            Times.Never);
        _dalMock.Verify(
            x => x.ListActiveOrderQty(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<IReadOnlyCollection<string>>()),
            Times.Never);
    }

    [Fact]
    public void ListInFlightSummary_ShouldMergeInTransitAndActiveOrderQuantities()
    {
        _dalMock
            .Setup(x => x.ListInTransitQty(
                It.Is<IReadOnlyCollection<string>>(l => l.Contains("LYN001")),
                It.Is<IReadOnlyCollection<string>>(b => b.Contains("BRG001") && b.Contains("BRG002"))))
            .Returns([new RequestStokInFlightQtyDto("LYN001", "BRG001", 3m)]);

        _dalMock
            .Setup(x => x.ListActiveOrderQty(
                It.Is<IReadOnlyCollection<string>>(l => l.Contains("LYN001")),
                It.Is<IReadOnlyCollection<string>>(b => b.Contains("BRG001") && b.Contains("BRG002"))))
            .Returns([
                new RequestStokInFlightQtyDto("LYN001", "BRG001", 2m),
                new RequestStokInFlightQtyDto("LYN001", "BRG002", 5m)
            ]);

        var sut = CreateSut();
        var result = sut.ListInFlightSummary([("LYN001", "BRG001"), ("LYN001", "BRG002")]);

        result[("LYN001", "BRG001")].InTransitQty.Should().Be(3m);
        result[("LYN001", "BRG001")].ActiveOrderQty.Should().Be(2m);
        result[("LYN001", "BRG002")].InTransitQty.Should().Be(0m);
        result[("LYN001", "BRG002")].ActiveOrderQty.Should().Be(5m);
    }

    [Fact]
    public void ListInFlightBlockers_ShouldReturnMutasiBrgAndOrderMutasiIds()
    {
        var connMock = new Mock<IDbConnection>();
        var transMock = new Mock<IDbTransaction>();

        _dalMock
            .Setup(x => x.ListInTransitMutasiBrgIds("LYN001", "BRG001", connMock.Object, transMock.Object))
            .Returns(["MB001", "MB001", "MB002"]);
        _dalMock
            .Setup(x => x.ListActiveOrderMutasiIds("LYN001", "BRG001", connMock.Object, transMock.Object))
            .Returns(["OM001"]);

        var sut = CreateSut();
        var blocker = sut.ListInFlightBlockers("LYN001", "BRG001", connMock.Object, transMock.Object);

        blocker.HasAny.Should().BeTrue();
        blocker.InTransitMutasiBrgIds.Should().Equal("MB001", "MB002");
        blocker.ActiveOrderMutasiIds.Should().Equal("OM001");
    }
}
