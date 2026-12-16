using System.Globalization;
using Bilreg.Domain.Shared.Helpers;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.AdmisiContext.BookingFeature.UseCases;

public record BookingPasienUpcomingListQuery(string PasienId, string? FromDate = null)
    : IRequest<IEnumerable<BookingPasienUpcomingDto>>;

public record BookingPasienUpcomingDto(
    string BookingId,
    string TglBerobat,
    string JamPraktek,
    int NoAntrian,
    string LayananId,
    string LayananName,
    string DokterId,
    string DokterName,
    string AsuransiName,
    string NoPeserta,
    string NoRujukan);

public class BookingPasienUpcomingListHandler
    : IRequestHandler<BookingPasienUpcomingListQuery, IEnumerable<BookingPasienUpcomingDto>>
{
    private readonly IBookingRepo _bookingRepo;
    private readonly ITglJamProvider _tglJamProvider;

    public BookingPasienUpcomingListHandler(IBookingRepo bookingRepo, ITglJamProvider tglJamProvider)
    {
        _bookingRepo = bookingRepo;
        _tglJamProvider = tglJamProvider;
    }

    public Task<IEnumerable<BookingPasienUpcomingDto>> Handle(
        BookingPasienUpcomingListQuery request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.PasienId))
            return Task.FromResult(Enumerable.Empty<BookingPasienUpcomingDto>());

        var fromDate = string.IsNullOrWhiteSpace(request.FromDate)
            ? _tglJamProvider.Now.Date
            : DateTime.ParseExact(request.FromDate.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture).Date;

        var list = _bookingRepo.ListUpcomingByPasien(request.PasienId.Trim(), fromDate) ?? [];
        var result = list.Select(x => new BookingPasienUpcomingDto(
            x.BookingId,
            x.TglBerobat.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            x.JamPraktek.ToString("HH:mm", CultureInfo.InvariantCulture),
            x.NoAntrian,
            x.Layanan.LayananId,
            x.Layanan.LayananName,
            x.Dokter.PpaId,
            x.Dokter.PpaName,
            x.CoverageInfo.AsuransiName,
            x.CoverageInfo.NoPeserta,
            x.CoverageInfo.NoRujukan));

        return Task.FromResult(result);
    }
}
