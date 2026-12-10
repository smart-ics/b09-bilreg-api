using Ardalis.GuardClauses;
using Bilreg.Domain.AdmisiContext.BookingFeature;
using MediatR;

namespace Bilreg.Application.AdmisiContext.BookingFeature.UseCases;

public record BookingSetCoverageCmd(
    string BookingId,
    string AsuransiName,
    string NoPeserta,
    string NoRujukan) : IRequest;

public class BookingSetCoverageHandler : IRequestHandler<BookingSetCoverageCmd>
{
    private readonly IBookingRepo _bookingRepo;

    public BookingSetCoverageHandler(IBookingRepo bookingRepo)
    {
        _bookingRepo = bookingRepo;
    }

    public Task Handle(BookingSetCoverageCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.BookingId);
        Guard.Against.NullOrWhiteSpace(request.AsuransiName);
        Guard.Against.Null(request.NoPeserta);
        Guard.Against.Null(request.NoRujukan);

        var booking = _bookingRepo.LoadEntity(BookingModel.Key(request.BookingId))
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"Booking {request.BookingId} not found")
            );

        booking.AttachCoverage(new CoverageInfoType(
            request.AsuransiName,
            request.NoPeserta,
            request.NoRujukan));

        _bookingRepo.SaveChanges(booking);
        return Task.CompletedTask;
    }
}
