using Bilreg.Application.AdmisiContext.BookingFeature;
using Bilreg.Application.AdmisiContext.BookingFeature.UseCases;
using Bilreg.Domain.AdmisiContext.BookingFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Test.Shared;
using FluentAssertions;
using Moq;
using Xunit;

namespace Bilreg.Test.AdmisiContext.BookingFeature;

public class BookingPasienUpcomingListHandlerTest
{
    private readonly Mock<IBookingRepo> _bookingRepo = new();
    private readonly BookingPasienUpcomingListHandler _sut;

    public BookingPasienUpcomingListHandlerTest()
    {
        _sut = new BookingPasienUpcomingListHandler(_bookingRepo.Object, TestTglJamProvider.Instance);
    }

    [Fact]
    public async Task Handle_WhenPasienHasUpcomingBookings_ThenReturnsMappedDtos()
    {
        var fromDate = new DateTime(2026, 12, 10);
        _bookingRepo
            .Setup(x => x.ListUpcomingByPasien("MR-001", fromDate))
            .Returns([
                new BookingExtView(
                    "BK-100",
                    fromDate,
                    new DateTime(2026, 12, 15),
                    PersonInfoType.Default,
                    RegModel.Default.ToReff(),
                    new LayananReff("LYN-1", "Poli Penyakit Dalam"),
                    new PpaReff("DOK-1", "dr. Andi"),
                    new TimeOnly(8, 0),
                    4,
                    ExtAppReffType.Default,
                    new CoverageInfoType("BPJS", "000123", "SKDP-001"))
            ]);

        var result = (await _sut.Handle(
            new BookingPasienUpcomingListQuery("MR-001", "2026-12-10"),
            CancellationToken.None)).ToList();

        result.Should().HaveCount(1);
        result[0].BookingId.Should().Be("BK-100");
        result[0].TglBerobat.Should().Be("2026-12-15");
        result[0].JamPraktek.Should().Be("08:00");
        result[0].NoAntrian.Should().Be(4);
        result[0].NoRujukan.Should().Be("SKDP-001");
    }
}
