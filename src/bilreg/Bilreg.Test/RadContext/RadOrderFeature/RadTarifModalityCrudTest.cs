using System.Reflection;
using Bilreg.Api.Controllers.RadContext;
using Bilreg.Application.RadContext.RadOrderFeature;
using Bilreg.Application.RadContext.RadOrderFeature.UseCases;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Nuna.Lib.ActionResultHelper;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.RadContext.RadOrderFeature;

public class RadTarifModalityCrudTest
{
    public class CreateHandlerTest
    {
        private readonly Mock<IRadTarifModalityDal> _dalMock = new();
        private readonly Mock<ITglJamProvider> _clockMock = new();
        private readonly RadTarifModalityCreateHandler _sut;

        public CreateHandlerTest()
        {
            _clockMock.Setup(x => x.Now).Returns(new DateTime(2026, 12, 18, 10, 30, 0));
            _sut = new RadTarifModalityCreateHandler(_dalMock.Object, _clockMock.Object);
        }

        [Fact]
        public async Task Handle_ValidCommand_InsertsWithAuditFieldsAndReturnsDto()
        {
            // Arrange
            _dalMock.Setup(x => x.GetData("TRF001")).Returns((RadTarifModalityDto?)null);
            var cmd = new RadTarifModalityCreateCmd("TRF001", "Thorax AP", "cr", "ADM01", true);

            // Act
            var result = await _sut.Handle(cmd, CancellationToken.None);

            // Assert
            result.TarifId.Should().Be("TRF001");
            result.TarifName.Should().Be("Thorax AP");
            result.Modality.Should().Be("CR");
            result.IsActive.Should().BeTrue();
            result.CrtUser.Should().Be("ADM01");
            result.CrtDate.Should().Be(new DateTime(2026, 12, 18, 10, 30, 0));
            result.UpdUser.Should().Be("ADM01");
            result.UpdDate.Should().Be(new DateTime(2026, 12, 18, 10, 30, 0));

            _dalMock.Verify(x => x.Insert(It.Is<RadTarifModalityDto>(d =>
                d.TarifId == "TRF001" &&
                d.Modality == "CR" &&
                d.CrtUser == "ADM01" &&
                d.UpdUser == "ADM01")), Times.Once);
        }

        [Fact]
        public async Task Handle_DuplicateTarifId_ThrowsInvalidOperationException()
        {
            // Arrange
            var existing = new RadTarifModalityDto("TRF001", "Thorax AP", "CR", true, "SYS", DateTime.Now, "SYS", DateTime.Now);
            _dalMock.Setup(x => x.GetData("TRF001")).Returns(existing);

            var cmd = new RadTarifModalityCreateCmd("TRF001", "Thorax AP", "CR", "ADM01");

            // Act
            var act = () => _sut.Handle(cmd, CancellationToken.None);

            // Assert
            await act.Should().ThrowAsync<InvalidOperationException>();
            _dalMock.Verify(x => x.Insert(It.IsAny<RadTarifModalityDto>()), Times.Never);
        }

        [Theory]
        [InlineData("INVALID")]
        [InlineData("99")]
        public async Task Handle_InvalidModality_ThrowsArgumentException(string modality)
        {
            // Arrange
            var cmd = new RadTarifModalityCreateCmd("TRF001", "Thorax AP", modality, "ADM01");

            // Act
            var act = () => _sut.Handle(cmd, CancellationToken.None);

            // Assert
            await act.Should().ThrowAsync<ArgumentException>();
            _dalMock.Verify(x => x.Insert(It.IsAny<RadTarifModalityDto>()), Times.Never);
        }
    }

    public class UpdateHandlerTest
    {
        private readonly Mock<IRadTarifModalityDal> _dalMock = new();
        private readonly Mock<ITglJamProvider> _clockMock = new();
        private readonly RadTarifModalityUpdateHandler _sut;

        public UpdateHandlerTest()
        {
            _clockMock.Setup(x => x.Now).Returns(new DateTime(2026, 12, 18, 11, 0, 0));
            _sut = new RadTarifModalityUpdateHandler(_dalMock.Object, _clockMock.Object);
        }

        [Fact]
        public async Task Handle_ExistingRecord_PreservesCrtAuditAndUpdatesUpdAudit()
        {
            // Arrange
            var crtDate = new DateTime(2026, 12, 1, 8, 0, 0);
            var existing = new RadTarifModalityDto("TRF001", "Thorax AP", "CR", true, "CRT01", crtDate, "CRT01", crtDate);
            _dalMock.Setup(x => x.GetData("TRF001")).Returns(existing);

            var cmd = new RadTarifModalityUpdateCmd("TRF001", "Thorax PA", "DX", false, "UPD02");

            // Act
            var result = await _sut.Handle(cmd, CancellationToken.None);

            // Assert
            result.TarifName.Should().Be("Thorax PA");
            result.Modality.Should().Be("DX");
            result.IsActive.Should().BeFalse();
            result.CrtUser.Should().Be("CRT01");
            result.CrtDate.Should().Be(crtDate);
            result.UpdUser.Should().Be("UPD02");
            result.UpdDate.Should().Be(new DateTime(2026, 12, 18, 11, 0, 0));

            _dalMock.Verify(x => x.Update(It.Is<RadTarifModalityDto>(d =>
                d.TarifId == "TRF001" &&
                d.TarifName == "Thorax PA" &&
                d.Modality == "DX" &&
                !d.IsActive &&
                d.UpdUser == "UPD02")), Times.Once);
        }

        [Fact]
        public async Task Handle_NotFound_ThrowsKeyNotFoundException()
        {
            // Arrange
            _dalMock.Setup(x => x.GetData("TRF999")).Returns((RadTarifModalityDto?)null);
            var cmd = new RadTarifModalityUpdateCmd("TRF999", "Thorax PA", "CR", true, "UPD02");

            // Act
            var act = () => _sut.Handle(cmd, CancellationToken.None);

            // Assert
            await act.Should().ThrowAsync<KeyNotFoundException>();
        }
    }

    public class SetActiveHandlerTest
    {
        private readonly Mock<IRadTarifModalityDal> _dalMock = new();
        private readonly Mock<ITglJamProvider> _clockMock = new();
        private readonly RadTarifModalitySetActiveHandler _sut;

        public SetActiveHandlerTest()
        {
            _clockMock.Setup(x => x.Now).Returns(new DateTime(2026, 12, 18, 12, 0, 0));
            _sut = new RadTarifModalitySetActiveHandler(_dalMock.Object, _clockMock.Object);
        }

        [Fact]
        public async Task Handle_Deactivate_UpdatesIsActiveAndUpdAudit()
        {
            // Arrange
            var crtDate = new DateTime(2026, 12, 1, 8, 0, 0);
            var existing = new RadTarifModalityDto("TRF001", "Thorax AP", "CR", true, "CRT01", crtDate, "CRT01", crtDate);
            _dalMock.Setup(x => x.GetData("TRF001")).Returns(existing);

            var cmd = new RadTarifModalitySetActiveCmd("TRF001", false, "ADM02");

            // Act
            var result = await _sut.Handle(cmd, CancellationToken.None);

            // Assert
            result.IsActive.Should().BeFalse();
            result.CrtUser.Should().Be("CRT01");
            result.CrtDate.Should().Be(crtDate);
            result.UpdUser.Should().Be("ADM02");
            result.UpdDate.Should().Be(new DateTime(2026, 12, 18, 12, 0, 0));
            _dalMock.Verify(x => x.Update(It.Is<RadTarifModalityDto>(d => !d.IsActive && d.UpdUser == "ADM02")), Times.Once);
        }
    }

    public class DeleteHandlerTest
    {
        private readonly Mock<IRadTarifModalityDal> _dalMock = new();
        private readonly RadTarifModalityDeleteHandler _sut;

        public DeleteHandlerTest()
        {
            _sut = new RadTarifModalityDeleteHandler(_dalMock.Object);
        }

        [Fact]
        public async Task Handle_UnusedTarif_DeletesRecord()
        {
            // Arrange
            var existing = new RadTarifModalityDto("TRF001", "Thorax AP", "CR", true, "CRT01", DateTime.Now, "CRT01", DateTime.Now);
            _dalMock.Setup(x => x.GetData("TRF001")).Returns(existing);
            _dalMock.Setup(x => x.IsTarifUsed("TRF001")).Returns(false);

            // Act
            await _sut.Handle(new RadTarifModalityDeleteCmd("TRF001"), CancellationToken.None);

            // Assert
            _dalMock.Verify(x => x.Delete("TRF001"), Times.Once);
        }

        [Fact]
        public async Task Handle_TarifUsedInRadOrderItem_ThrowsInvalidOperationExceptionAndDoesNotDelete()
        {
            // Arrange
            var existing = new RadTarifModalityDto("TRF001", "Thorax AP", "CR", true, "CRT01", DateTime.Now, "CRT01", DateTime.Now);
            _dalMock.Setup(x => x.GetData("TRF001")).Returns(existing);
            _dalMock.Setup(x => x.IsTarifUsed("TRF001")).Returns(true);

            // Act
            var act = () => _sut.Handle(new RadTarifModalityDeleteCmd("TRF001"), CancellationToken.None);

            // Assert
            await act.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*BILRG_RadOrderItem*");
            _dalMock.Verify(x => x.Delete(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task Handle_NotFound_ThrowsKeyNotFoundException()
        {
            // Arrange
            _dalMock.Setup(x => x.GetData("TRF999")).Returns((RadTarifModalityDto?)null);

            // Act
            var act = () => _sut.Handle(new RadTarifModalityDeleteCmd("TRF999"), CancellationToken.None);

            // Assert
            await act.Should().ThrowAsync<KeyNotFoundException>();
        }
    }

    public class QueryHandlerTest
    {
        private readonly Mock<IRadTarifModalityDal> _dalMock = new();

        [Fact]
        public async Task GetHandler_Found_ReturnsDto()
        {
            var expected = new RadTarifModalityDto("TRF001", "Thorax AP", "CR", true, "SYS", DateTime.Now, "SYS", DateTime.Now);
            _dalMock.Setup(x => x.GetData("TRF001")).Returns(expected);
            var sut = new RadTarifModalityGetHandler(_dalMock.Object);

            var result = await sut.Handle(new RadTarifModalityGetQuery("TRF001"), CancellationToken.None);

            result.Should().Be(expected);
        }

        [Fact]
        public async Task LookupHandler_ActiveOnlyFalse_CallsListAll()
        {
            var items = new List<RadTarifModalityDto>
            {
                new("TRF001", "Thorax AP", "CR", true, "SYS", DateTime.Now, "SYS", DateTime.Now),
                new("TRF002", "Thorax Old", "CR", false, "SYS", DateTime.Now, "SYS", DateTime.Now)
            };
            _dalMock.Setup(x => x.ListAll("CR")).Returns(items);
            var sut = new RadTarifModalityLookupHandler(_dalMock.Object);

            var result = await sut.Handle(new RadTarifModalityLookupQuery("CR", ActiveOnly: false), CancellationToken.None);

            result.Should().BeEquivalentTo(items);
            _dalMock.Verify(x => x.ListAll("CR"), Times.Once);
        }
    }

    public class ControllerTest
    {
        private readonly Mock<IMediator> _mediatorMock = new();
        private readonly RadOrderController _sut;

        public ControllerTest()
        {
            _sut = new RadOrderController(_mediatorMock.Object);
        }

        [Fact]
        public void Controller_IsAuthorized()
        {
            typeof(RadOrderController).GetCustomAttribute<AuthorizeAttribute>().Should().NotBeNull();
        }

        [Fact]
        public async Task TarifModalityLookup_ActiveOnlyFalse_SendsQueryWithActiveOnlyFalse()
        {
            var items = new List<RadTarifModalityDto>();
            _mediatorMock
                .Setup(x => x.Send(It.Is<RadTarifModalityLookupQuery>(q => q.Modality == "CT" && !q.ActiveOnly), It.IsAny<CancellationToken>()))
                .ReturnsAsync(items);

            var result = await _sut.TarifModalityLookup("CT", activeOnly: false);

            result.Should().BeOfType<OkObjectResult>();
        }

        [Fact]
        public async Task GetTarifModality_WhenNotFound_Returns404NotFound()
        {
            _mediatorMock
                .Setup(x => x.Send(It.Is<RadTarifModalityGetQuery>(q => q.TarifId == "TRF999"), It.IsAny<CancellationToken>()))
                .ReturnsAsync((RadTarifModalityDto?)null);

            var result = await _sut.GetTarifModality("TRF999");

            result.Should().BeOfType<NotFoundObjectResult>();
        }

        [Fact]
        public async Task CreateTarifModality_Returns200OkWithJSendOk()
        {
            var cmd = new RadTarifModalityCreateCmd("TRF001", "Thorax AP", "CR", "ADM01");
            var dto = new RadTarifModalityDto("TRF001", "Thorax AP", "CR", true, "ADM01", DateTime.Now, "ADM01", DateTime.Now);
            _mediatorMock.Setup(x => x.Send(cmd, It.IsAny<CancellationToken>())).ReturnsAsync(dto);

            var result = await _sut.CreateTarifModality(cmd);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var jsend = ok.Value.Should().BeOfType<JSendOk>().Subject;
            jsend.data.Should().Be(dto);
        }

        [Fact]
        public async Task UpdateTarifModality_Returns200OkWithJSendOk()
        {
            var req = new UpdateRadTarifModalityRequest("Thorax PA", "DX", true, "ADM02");
            var dto = new RadTarifModalityDto("TRF001", "Thorax PA", "DX", true, "ADM01", DateTime.Now, "ADM02", DateTime.Now);
            _mediatorMock
                .Setup(x => x.Send(It.Is<RadTarifModalityUpdateCmd>(c => c.TarifId == "TRF001" && c.TarifName == "Thorax PA"), It.IsAny<CancellationToken>()))
                .ReturnsAsync(dto);

            var result = await _sut.UpdateTarifModality("TRF001", req);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            ok.Value.Should().BeOfType<JSendOk>();
        }

        [Fact]
        public async Task SetTarifModalityActive_Returns200OkWithJSendOk()
        {
            var req = new SetActiveRadTarifModalityRequest(false, "ADM02");
            var dto = new RadTarifModalityDto("TRF001", "Thorax AP", "CR", false, "ADM01", DateTime.Now, "ADM02", DateTime.Now);
            _mediatorMock
                .Setup(x => x.Send(It.Is<RadTarifModalitySetActiveCmd>(c => c.TarifId == "TRF001" && !c.IsActive), It.IsAny<CancellationToken>()))
                .ReturnsAsync(dto);

            var result = await _sut.SetTarifModalityActive("TRF001", req);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            ok.Value.Should().BeOfType<JSendOk>();
        }

        [Fact]
        public async Task DeleteTarifModality_Returns200OkWithJSendOk()
        {
            _mediatorMock
                .Setup(x => x.Send(It.Is<RadTarifModalityDeleteCmd>(c => c.TarifId == "TRF001"), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            var result = await _sut.DeleteTarifModality("TRF001");

            result.Should().BeOfType<OkObjectResult>();
        }
    }
}
