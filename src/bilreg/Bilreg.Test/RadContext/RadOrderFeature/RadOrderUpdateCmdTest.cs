using System.ComponentModel.DataAnnotations;
using Bilreg.Application.RadContext.RadOrderFeature;
using Bilreg.Application.RadContext.RadOrderFeature.UseCases;
using Bilreg.Domain.RadContext.RadOrderFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Test.Shared;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.RadContext.RadOrderFeature;

public class RadOrderUpdateCmdTest
{
    private readonly Mock<IRadOrderRepo> _repoMock = new();
    private readonly Mock<IRadItemResolutionService> _resolutionMock = new();
    private readonly DateTime _now = new(2026, 12, 8, 10, 0, 0);
    private readonly RadOrderUpdateHandler _sut;

    public RadOrderUpdateCmdTest()
    {
        _sut = new RadOrderUpdateHandler(
            _repoMock.Object,
            _resolutionMock.Object,
            new TestTglJamProvider(_now));
    }

    private static PatientSnapshotType EmrSnapshot() =>
        new("REG001", "MR0001", "Pasien Uji Coba", new DateTime(1990, 1, 15), "L", 36);

    private static RadOrderModel CreateTestOrder(
        string orderId = "RDO0000000001",
        RadOrderStatusEnum status = RadOrderStatusEnum.Requested)
    {
        var audit = new AuditInfoType("DOCTOR1", new DateTime(2026, 12, 8, 8, 0, 0));
        var order = RadOrderModel.CreateFromEmr(
            emrOrderId: "EMR-RAD-001",
            patient: EmrSnapshot(),
            modality: RadModalityEnum.CR,
            items: [RadOrderItemModel.Create("TRF01", "Thorax AP", RadModalityEnum.CR, RadUrgencyEnum.Rutin)],
            orderNo: "RAD26120001",
            audit: audit,
            clinicalNote: "Batuk kronis",
            orderId: orderId);

        if (status == RadOrderStatusEnum.Scheduled)
            order.Schedule("TECH1", new DateTime(2026, 12, 8, 9, 0, 0));
        else if (status == RadOrderStatusEnum.Charged)
            order.MarkCharged("TND001", "BILL_USER", new DateTime(2026, 12, 8, 9, 15, 0));

        return order;
    }

    [Fact]
    public async Task Handle_RequestedOrder_ResolvesItemsUpdatesAndSavesChanges()
    {
        // Arrange
        var order = CreateTestOrder("RDO0000000001", RadOrderStatusEnum.Requested);
        _repoMock.Setup(r => r.LoadEntity(It.Is<IRadOrderKey>(k => k.OrderId == "RDO0000000001")))
            .Returns(MayBe.From(order));

        var inputItems = new List<RadOrderItemInputDto>
        {
            new("TRF02", 1),
            new("TRF03", 0)
        };
        var resolvedItems = new List<RadOrderItemModel>
        {
            RadOrderItemModel.Create("TRF02", "Thorax Lateral", RadModalityEnum.CR, RadUrgencyEnum.Cito),
            RadOrderItemModel.Create("TRF03", "Abdomen Polos", RadModalityEnum.CR, RadUrgencyEnum.Rutin)
        };
        _resolutionMock
            .Setup(s => s.ResolveItems(inputItems, "CR"))
            .Returns(ResolvedRadItemsResult.Success(resolvedItems, "CR"));

        var cmd = new RadOrderUpdateCmd(
            OrderId: "RDO0000000001",
            UserId: "RAD_OP",
            Items: inputItems,
            Urgency: (int)RadUrgencyEnum.Cito,
            ClinicalNote: "Suspek efusi pleura bilateral");

        // Act
        var result = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.OrderId.Should().Be("RDO0000000001");
        result.OrderNo.Should().Be("RAD26120001");
        result.RadOrderStatus.Should().Be((int)RadOrderStatusEnum.Requested);
        result.Modality.Should().Be("CR");
        result.ItemCount.Should().Be(2);
        result.IsCito.Should().BeTrue();

        order.ClinicalNote.Should().Be("Suspek efusi pleura bilateral");
        order.Urgency.Should().Be(RadUrgencyEnum.Cito);
        order.Items.Should().HaveCount(2);
        order.AuditTrail.Modified.UserId.Should().Be("RAD_OP");
        order.AuditTrail.Modified.Timestamp.Should().Be(_now);

        _resolutionMock.Verify(s => s.ResolveItems(inputItems, "CR"), Times.Once);
        _repoMock.Verify(r => r.SaveChanges(order), Times.Once);
    }

    [Fact]
    public async Task Handle_ScheduledOrder_UpdatesSuccessfullyWithoutChangingStatus()
    {
        // Arrange
        var order = CreateTestOrder("RDO0000000002", RadOrderStatusEnum.Scheduled);
        _repoMock.Setup(r => r.LoadEntity(It.Is<IRadOrderKey>(k => k.OrderId == "RDO0000000002")))
            .Returns(MayBe.From(order));

        var inputItems = new List<RadOrderItemInputDto> { new("TRF02", 0) };
        var resolvedItems = new List<RadOrderItemModel>
        {
            RadOrderItemModel.Create("TRF02", "Thorax Lateral", RadModalityEnum.CR, RadUrgencyEnum.Rutin)
        };
        _resolutionMock
            .Setup(s => s.ResolveItems(inputItems, "CR"))
            .Returns(ResolvedRadItemsResult.Success(resolvedItems, "CR"));

        var cmd = new RadOrderUpdateCmd(
            OrderId: "RDO0000000002",
            UserId: "RAD_OP",
            Items: inputItems,
            Urgency: (int)RadUrgencyEnum.Rutin,
            ClinicalNote: "Evaluasi pasca jadwal");

        // Act
        var result = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.RadOrderStatus.Should().Be((int)RadOrderStatusEnum.Scheduled);
        order.RadOrderStatus.Should().Be(RadOrderStatusEnum.Scheduled);
        order.Items.Should().ContainSingle(x => x.TarifId == "TRF02");
        _repoMock.Verify(r => r.SaveChanges(order), Times.Once);
    }

    [Fact]
    public async Task Handle_OrderNotFound_ThrowsKeyNotFoundException()
    {
        // Arrange
        _repoMock.Setup(r => r.LoadEntity(It.IsAny<IRadOrderKey>()))
            .Returns(MayBe<RadOrderModel>.None);

        var cmd = new RadOrderUpdateCmd(
            OrderId: "RDO_MISSING",
            UserId: "RAD_OP",
            Items: [new RadOrderItemInputDto("TRF01", 0)],
            Urgency: 0,
            ClinicalNote: "Catatan klinis");

        // Act
        var act = async () => await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>();
        _repoMock.Verify(r => r.SaveChanges(It.IsAny<RadOrderModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ResolutionFails_ThrowsValidationExceptionAndDoesNotSave()
    {
        // Arrange
        var order = CreateTestOrder("RDO0000000003", RadOrderStatusEnum.Requested);
        _repoMock.Setup(r => r.LoadEntity(It.Is<IRadOrderKey>(k => k.OrderId == "RDO0000000003")))
            .Returns(MayBe.From(order));

        var inputItems = new List<RadOrderItemInputDto> { new("TRF_CT", 0) };
        _resolutionMock
            .Setup(s => s.ResolveItems(inputItems, "CR"))
            .Returns(ResolvedRadItemsResult.Failure("Modalitas item berbeda dari CR"));

        var cmd = new RadOrderUpdateCmd(
            OrderId: "RDO0000000003",
            UserId: "RAD_OP",
            Items: inputItems,
            Urgency: 0,
            ClinicalNote: "Catatan klinis");

        // Act
        var act = async () => await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ValidationException>()
            .WithMessage("*EX-02*");
        _repoMock.Verify(r => r.SaveChanges(It.IsAny<RadOrderModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ChargedOrder_ThrowsInvalidOperationExceptionAndDoesNotSave()
    {
        // Arrange
        var order = CreateTestOrder("RDO0000000004", RadOrderStatusEnum.Charged);
        _repoMock.Setup(r => r.LoadEntity(It.Is<IRadOrderKey>(k => k.OrderId == "RDO0000000004")))
            .Returns(MayBe.From(order));

        var inputItems = new List<RadOrderItemInputDto> { new("TRF02", 0) };
        var resolvedItems = new List<RadOrderItemModel>
        {
            RadOrderItemModel.Create("TRF02", "Thorax Lateral", RadModalityEnum.CR, RadUrgencyEnum.Rutin)
        };
        _resolutionMock
            .Setup(s => s.ResolveItems(inputItems, "CR"))
            .Returns(ResolvedRadItemsResult.Success(resolvedItems, "CR"));

        var cmd = new RadOrderUpdateCmd(
            OrderId: "RDO0000000004",
            UserId: "RAD_OP",
            Items: inputItems,
            Urgency: 0,
            ClinicalNote: "Catatan klinis");

        // Act
        var act = async () => await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
        _repoMock.Verify(r => r.SaveChanges(It.IsAny<RadOrderModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_EmptyItems_ThrowsArgumentException()
    {
        var cmd = new RadOrderUpdateCmd(
            OrderId: "RDO0000000005",
            UserId: "RAD_OP",
            Items: new List<RadOrderItemInputDto>(),
            Urgency: 0,
            ClinicalNote: "Catatan klinis");

        var act = async () => await _sut.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
        _repoMock.Verify(r => r.SaveChanges(It.IsAny<RadOrderModel>()), Times.Never);
    }
}
