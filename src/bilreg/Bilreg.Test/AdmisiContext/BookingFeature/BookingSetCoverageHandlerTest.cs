using Bilreg.Application.AdmisiContext.BookingFeature;
using Bilreg.Application.AdmisiContext.BookingFeature.UseCases;
using Bilreg.Domain.AdmisiContext.BookingFeature;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.AdmisiContext.BookingFeature;

public class BookingSetCoverageHandlerTest
{
    private readonly Mock<IBookingRepo> _bookingRepo = new();
    private readonly BookingSetCoverageHandler _sut;

    public BookingSetCoverageHandlerTest()
    {
        _sut = new BookingSetCoverageHandler(_bookingRepo.Object);
    }

    [Fact]
    public async Task Handle_WhenBookingExists_AttachesCoverageAndSavesChanges()
    {
        // Arrange
        var booking = (BookingModel)BookingModel.Key("BK-001");
        _bookingRepo
            .Setup(x => x.LoadEntity(It.Is<IBookingKey>(k => k.BookingId == "BK-001")))
            .Returns(MayBe.From(booking));

        var cmd = new BookingSetCoverageCmd("BK-001", "BPJS", "0001234567890", "0123R0010526K000001");

        // Act
        await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        booking.CoverageInfo.Should().Be(new CoverageInfoType("BPJS", "0001234567890", "0123R0010526K000001"));
        _bookingRepo.Verify(x => x.SaveChanges(booking), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenBookingNotFound_ThrowsKeyNotFoundException()
    {
        // Arrange
        _bookingRepo
            .Setup(x => x.LoadEntity(It.IsAny<IBookingKey>()))
            .Returns(MayBe<BookingModel>.None);

        var cmd = new BookingSetCoverageCmd("BK-MISSING", "BPJS", "0001234567890", "0123R0010526K000001");

        // Act
        var act = async () => await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("*BK-MISSING*");
        _bookingRepo.Verify(x => x.SaveChanges(It.IsAny<BookingModel>()), Times.Never);
    }
}
