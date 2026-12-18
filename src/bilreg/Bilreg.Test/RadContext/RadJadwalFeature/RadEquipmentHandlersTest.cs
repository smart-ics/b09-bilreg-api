using System.Reflection;
using Bilreg.Api.Controllers.RadContext;
using Bilreg.Application.RadContext.RadJadwalFeature;
using Bilreg.Domain.RadContext.RadOrderFeature;
using Bilreg.Test.Shared;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Nuna.Lib.ActionResultHelper;
using Xunit;

namespace Bilreg.Test.RadContext.RadJadwalFeature;

public class RadEquipmentHandlersTest
{
    private readonly Mock<IRadEquipmentDal> _equipmentDalMock = new();
    private readonly DateTime _now = new(2026, 12, 18, 10, 0, 0);

    [Fact]
    public async Task Create_ValidRequest_InsertsWithOperationalStatusSupportsContrastAndAudit()
    {
        var sut = new RadEquipmentCreateHandler(_equipmentDalMock.Object, new TestTglJamProvider(_now));
        _equipmentDalMock.Setup(d => d.GetData("EQ-CT03")).Returns((RadEquipmentDto?)null);

        var cmd = new RadEquipmentCreateCmd(
            EquipmentId: "EQ-CT03",
            EquipmentName: "CT Scan 256 Slice",
            Modality: "CT",
            RoomId: "RAD-CT03",
            RoomName: "Ruang CT-Scan 3",
            IsActive: true,
            OperationalStatus: "calibration",
            SupportsContrast: true,
            UserId: "RAD_ADMIN");

        var result = await sut.Handle(cmd, CancellationToken.None);

        result.EquipmentId.Should().Be("EQ-CT03");
        result.OperationalStatus.Should().Be("Calibration");
        result.SupportsContrast.Should().BeTrue();
        result.IsActive.Should().BeTrue();
        result.CrtUser.Should().Be("RAD_ADMIN");
        result.CrtDate.Should().Be(_now);
        result.UpdUser.Should().Be("RAD_ADMIN");
        result.UpdDate.Should().Be(_now);
        _equipmentDalMock.Verify(d => d.Insert(It.Is<RadEquipmentDto>(x =>
            x.EquipmentId == "EQ-CT03"
            && x.OperationalStatus == "Calibration"
            && x.SupportsContrast)), Times.Once);
    }

    [Fact]
    public async Task Create_DuplicateEquipmentId_ThrowsInvalidOperationException()
    {
        var sut = new RadEquipmentCreateHandler(_equipmentDalMock.Object, new TestTglJamProvider(_now));
        _equipmentDalMock.Setup(d => d.GetData("EQ-CT01"))
            .Returns(new RadEquipmentDto("EQ-CT01", "CT 1", "CT", "RM01", "Ruang 1", true));

        var act = () => sut.Handle(
            new RadEquipmentCreateCmd("EQ-CT01", "CT Duplicate", "CT", "RM01", "Ruang 1"),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _equipmentDalMock.Verify(d => d.Insert(It.IsAny<RadEquipmentDto>()), Times.Never);
    }

    [Fact]
    public async Task Create_InvalidOperationalStatus_ThrowsArgumentException()
    {
        var sut = new RadEquipmentCreateHandler(_equipmentDalMock.Object, new TestTglJamProvider(_now));
        _equipmentDalMock.Setup(d => d.GetData("EQ-CT04")).Returns((RadEquipmentDto?)null);

        var act = () => sut.Handle(
            new RadEquipmentCreateCmd("EQ-CT04", "CT 4", "CT", "RM04", "Ruang 4", true, "InvalidStatus"),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
        _equipmentDalMock.Verify(d => d.Insert(It.IsAny<RadEquipmentDto>()), Times.Never);
    }

    [Fact]
    public async Task Update_ExistingEquipment_PreservesCreateAuditAndUpdatesFields()
    {
        var crtDate = new DateTime(2026, 12, 1, 8, 0, 0);
        var existing = new RadEquipmentDto(
            "EQ-MRI01", "MRI 1.5T", "MRI", "RAD-MRI01", "Ruang MRI 1", true,
            "Active", false, "SEED_USER", crtDate, "SEED_USER", crtDate);

        _equipmentDalMock.Setup(d => d.GetData("EQ-MRI01")).Returns(existing);
        var sut = new RadEquipmentUpdateHandler(_equipmentDalMock.Object, new TestTglJamProvider(_now));

        var result = await sut.Handle(
            new RadEquipmentUpdateCmd(
                "EQ-MRI01", "MRI 1.5T Upgraded", "MRI", "RAD-MRI02", "Ruang MRI 2",
                true, "Maintenance", true, "RAD_ADMIN"),
            CancellationToken.None);

        result.EquipmentName.Should().Be("MRI 1.5T Upgraded");
        result.RoomId.Should().Be("RAD-MRI02");
        result.OperationalStatus.Should().Be("Maintenance");
        result.SupportsContrast.Should().BeTrue();
        result.CrtUser.Should().Be("SEED_USER");
        result.CrtDate.Should().Be(crtDate);
        result.UpdUser.Should().Be("RAD_ADMIN");
        result.UpdDate.Should().Be(_now);
        _equipmentDalMock.Verify(d => d.Update(It.Is<RadEquipmentDto>(x =>
            x.EquipmentId == "EQ-MRI01"
            && x.OperationalStatus == "Maintenance"
            && x.SupportsContrast)), Times.Once);
    }

    [Fact]
    public async Task Update_NotFound_ThrowsKeyNotFoundException()
    {
        _equipmentDalMock.Setup(d => d.GetData("EQ-404")).Returns((RadEquipmentDto?)null);
        var sut = new RadEquipmentUpdateHandler(_equipmentDalMock.Object, new TestTglJamProvider(_now));

        var act = () => sut.Handle(
            new RadEquipmentUpdateCmd("EQ-404", "Missing", "CT", "RM", "Ruang", true, "Active", false),
            CancellationToken.None);

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task Delete_UnusedEquipment_DeletesSuccessfully()
    {
        _equipmentDalMock.Setup(d => d.GetData("EQ-USG02"))
            .Returns(new RadEquipmentDto("EQ-USG02", "USG 2", "USG", "RAD-USG02", "Ruang USG 2", true));
        _equipmentDalMock.Setup(d => d.IsUsedInJadwal("EQ-USG02")).Returns(false);

        var sut = new RadEquipmentDeleteHandler(_equipmentDalMock.Object);
        await sut.Handle(new RadEquipmentDeleteCmd("EQ-USG02", "RAD_ADMIN"), CancellationToken.None);

        _equipmentDalMock.Verify(d => d.Delete("EQ-USG02"), Times.Once);
    }

    [Fact]
    public async Task Delete_UsedInJadwal_ThrowsRadEquipmentInUseException()
    {
        _equipmentDalMock.Setup(d => d.GetData("EQ-CT01"))
            .Returns(new RadEquipmentDto("EQ-CT01", "CT 1", "CT", "RAD-CT01", "Ruang CT 1", true));
        _equipmentDalMock.Setup(d => d.IsUsedInJadwal("EQ-CT01")).Returns(true);

        var sut = new RadEquipmentDeleteHandler(_equipmentDalMock.Object);
        var act = () => sut.Handle(new RadEquipmentDeleteCmd("EQ-CT01", "RAD_ADMIN"), CancellationToken.None);

        await act.Should().ThrowAsync<RadEquipmentInUseException>();
        _equipmentDalMock.Verify(d => d.Delete(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Get_ReturnsDtoWhenFoundAndNullWhenMissing()
    {
        var dto = new RadEquipmentDto("EQ-CT01", "CT 1", "CT", "RAD-CT01", "Ruang CT 1", true, "Active", true);
        _equipmentDalMock.Setup(d => d.GetData("EQ-CT01")).Returns(dto);
        _equipmentDalMock.Setup(d => d.GetData("EQ-NONE")).Returns((RadEquipmentDto?)null);

        var sut = new RadEquipmentGetHandler(_equipmentDalMock.Object);

        (await sut.Handle(new RadEquipmentGetQuery("EQ-CT01"), CancellationToken.None)).Should().Be(dto);
        (await sut.Handle(new RadEquipmentGetQuery("EQ-NONE"), CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public void ValidateActiveMatchingEquipment_WhenMaintenance_ThrowsInvalidOperationException()
    {
        _equipmentDalMock.Setup(d => d.GetData("EQ-CT01"))
            .Returns(new RadEquipmentDto("EQ-CT01", "CT 1", "CT", "RAD-CT01", "Ruang CT 1", true, "Maintenance"));

        var act = () => RadJadwalCommandSupport.ValidateActiveMatchingEquipment(
            _equipmentDalMock.Object,
            "EQ-CT01",
            RadModalityEnum.CT);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Maintenance*");
    }

    [Fact]
    public void Controller_HasExpectedAttributesAndRoute()
    {
        var type = typeof(RadEquipmentController);
        type.GetCustomAttribute<ApiControllerAttribute>().Should().NotBeNull();
        type.GetCustomAttribute<AuthorizeAttribute>().Should().NotBeNull();
        type.GetCustomAttributes<RouteAttribute>().Select(r => r.Template).Should().Contain("api/rad/equipment");
    }

    [Fact]
    public async Task Controller_Delete_WhenInUse_ReturnsConflictWithErrorCode()
    {
        var mediatorMock = new Mock<IMediator>();
        mediatorMock
            .Setup(m => m.Send(It.IsAny<RadEquipmentDeleteCmd>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RadEquipmentInUseException("Mesin sedang digunakan."));

        var controller = new RadEquipmentController(mediatorMock.Object);
        var result = await controller.Delete("EQ-CT01", "RAD_ADMIN", CancellationToken.None);

        var conflict = result.Should().BeOfType<ConflictObjectResult>().Subject;
        conflict.Value.Should().BeOfType<JSendFail>();
    }

    [Fact]
    public async Task Controller_CreateAndUpdate_ReturnOkWithJSendOk()
    {
        var mediatorMock = new Mock<IMediator>();
        var dto = new RadEquipmentDto("EQ-CT05", "CT 5", "CT", "RM05", "Ruang 5", true, "Active", true);

        mediatorMock
            .Setup(m => m.Send(It.IsAny<RadEquipmentCreateCmd>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(dto);
        mediatorMock
            .Setup(m => m.Send(It.IsAny<RadEquipmentUpdateCmd>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(dto);

        var controller = new RadEquipmentController(mediatorMock.Object);

        var createResult = await controller.Create(
            new CreateRadEquipmentRequest("EQ-CT05", "CT 5", "CT", "RM05", "Ruang 5", true, "Active", true, "USER1"),
            CancellationToken.None);
        var updateResult = await controller.Update(
            "EQ-CT05",
            new UpdateRadEquipmentRequest("CT 5", "CT", "RM05", "Ruang 5", true, "Active", true, "USER1"),
            CancellationToken.None);

        createResult.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeOfType<JSendOk>();
        updateResult.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeOfType<JSendOk>();
    }
}
