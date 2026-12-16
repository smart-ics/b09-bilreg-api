using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.PasienContext.PasienFeature;
using Bilreg.Domain.AdmisiContext.BookingFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using MediatR;

namespace Bilreg.Application.AdmisiContext.BookingFeature.UseCases;

public record BookingResolvePasienIdCmd(string BookingId, string PasienId, bool IsOverrideMismatch = false) : IRequest;

public class BookingResolvePasienIdHandler : IRequestHandler<BookingResolvePasienIdCmd>
{
    private readonly IBookingRepo _bookingRepo;
    private readonly IPasienRepo _pasienRepo;
    private readonly IRegAktifRepo _regAktifRepo;
    private readonly IRegRepo _regRepo;

    public BookingResolvePasienIdHandler(
        IBookingRepo bookingRepo,
        IPasienRepo pasienRepo,
        IRegAktifRepo regAktifRepo,
        IRegRepo regRepo)
    {
        _bookingRepo = bookingRepo;
        _pasienRepo = pasienRepo;
        _regAktifRepo = regAktifRepo;
        _regRepo = regRepo;
    }

    public Task Handle(BookingResolvePasienIdCmd request, CancellationToken cancellationToken)
    {
        var pasien = _pasienRepo.LoadEntity(PasienModel.Key(request.PasienId))
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"Pasien id {request.PasienId} not found")
            );
        var booking = _bookingRepo.LoadEntity(BookingModel.Key(request.BookingId))
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"Booking id {request.BookingId} not found")
            );

        if (_regAktifRepo.IsPasienAktif(pasien) || _regRepo.IsPasienAktifReg(pasien))
            throw new InvalidOperationException($"Pasien {pasien.PasienId} sudah memiliki registrasi aktif.");

        booking.ResolvePasienId(pasien, request.IsOverrideMismatch);
        _bookingRepo.SaveChanges(booking);
        return Task.CompletedTask;
    }
}