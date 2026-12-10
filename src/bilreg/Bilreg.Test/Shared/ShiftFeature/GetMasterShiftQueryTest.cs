using Bilreg.Application.Shared.ShiftFeature;
using FluentAssertions;
using Moq;
using Xunit;

namespace Bilreg.Test.Shared.ShiftFeature;

public class GetMasterShiftQueryTest
{
    private readonly Mock<IShiftDal> _shiftDalMock;
    private readonly GetMasterShiftHandler _sut;

    public GetMasterShiftQueryTest()
    {
        _shiftDalMock = new Mock<IShiftDal>();
        _sut = new GetMasterShiftHandler(_shiftDalMock.Object);
    }

    [Fact]
    public async Task GivenActiveShifts_WhenHandle_ThenReturnsAllActiveShifts()
    {
        // Arrange
        var fakeShifts = new List<ShiftDto>
        {
            new("1", "Shift 1 - Pagi", "07:00", "14:00", 1, true, "Shift Pagi"),
            new("2", "Shift 2 - Siang", "14:00", "21:00", 2, true, "Shift Siang"),
            new("3", "Shift 3 - Malam", "21:00", "07:00", 3, true, "Shift Malam")
        };
        _shiftDalMock.Setup(x => x.ListAktif()).Returns(fakeShifts);

        var query = new GetMasterShiftQuery();

        // Act
        var result = (await _sut.Handle(query, CancellationToken.None)).ToList();

        // Assert
        result.Should().HaveCount(3);
        result[0].KodeShift.Should().Be("1");
        result[0].NamaShift.Should().Be("Shift 1 - Pagi");
        result[0].JamMulai.Should().Be("07:00");
        result[0].JamSelesai.Should().Be("14:00");
        result[1].KodeShift.Should().Be("2");
        result[2].KodeShift.Should().Be("3");
        _shiftDalMock.Verify(x => x.ListAktif(), Times.Once);
    }

    [Fact]
    public async Task GivenNoActiveShifts_WhenHandle_ThenReturnsEmpty()
    {
        // Arrange
        _shiftDalMock.Setup(x => x.ListAktif()).Returns(new List<ShiftDto>());

        var query = new GetMasterShiftQuery();

        // Act
        var result = await _sut.Handle(query, CancellationToken.None);

        // Assert
        result.Should().BeEmpty();
    }
}
