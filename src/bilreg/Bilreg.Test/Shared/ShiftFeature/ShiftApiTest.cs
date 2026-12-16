using Bilreg.Api.Controllers.Shared;
using Bilreg.Application.Shared.ShiftFeature;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Nuna.Lib.ActionResultHelper;
using Xunit;

namespace Bilreg.Test.Shared.ShiftFeature;

public class ShiftApiTest
{
    private readonly Mock<IMediator> _mediatorMock;
    private readonly ShiftController _sut;

    public ShiftApiTest()
    {
        _mediatorMock = new Mock<IMediator>();
        _sut = new ShiftController(_mediatorMock.Object);
    }

    [Fact]
    public async Task GetMasterShift_WhenCalled_SendsGetMasterShiftQueryAndReturnsOk()
    {
        // Arrange
        var expectedShifts = new List<ShiftDto>
        {
            new("1", "Shift 1 - Pagi", "07:00", "14:00", 1, true, "Shift Pagi"),
            new("2", "Shift 2 - Siang", "14:00", "21:00", 2, true, "Shift Siang"),
            new("3", "Shift 3 - Malam", "21:00", "07:00", 3, true, "Shift Malam")
        };
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<GetMasterShiftQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedShifts);

        // Act
        var result = await _sut.GetMasterShift();

        // Assert
        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        var jsend = okResult.Value.Should().BeOfType<JSendOk>().Subject;
        jsend.status.Should().Be("success");
        jsend.data.Should().Be(expectedShifts);
        _mediatorMock.Verify(x => x.Send(It.IsAny<GetMasterShiftQuery>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
