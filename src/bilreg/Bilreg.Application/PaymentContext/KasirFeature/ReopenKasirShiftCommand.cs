using Ardalis.GuardClauses;
using Bilreg.Application.Shared.User;
using Bilreg.Domain.PaymentContext.KasirFeature;
using Bilreg.Domain.Shared;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.PaymentContext.KasirFeature;

public record ReopenKasirShiftCommand(
    string ShiftId,
    string SupervisorId,
    string SupervisorPassword,
    string AlasanVoid) : IRequest<ReopenKasirShiftResponse>, IKasirShiftKey;

public record ReopenKasirShiftResponse(
    string ShiftId,
    string KasirId,
    string StatusShift,
    string LastVoidedLapKas,
    string TglVoid,
    string JamVoid,
    string PetugasVoid,
    string AlasanVoid);

public class ReopenKasirShiftHandler : IRequestHandler<ReopenKasirShiftCommand, ReopenKasirShiftResponse>
{
    private readonly IKasirShiftRepo _kasirShiftRepo;
    private readonly IUsmanGetUserService _usmanGetUserService;
    private readonly ITglJamProvider _tglJamProvider;

    public ReopenKasirShiftHandler(
        IKasirShiftRepo kasirShiftRepo,
        IUsmanGetUserService usmanGetUserService,
        ITglJamProvider tglJamProvider)
    {
        _kasirShiftRepo = kasirShiftRepo;
        _usmanGetUserService = usmanGetUserService;
        _tglJamProvider = tglJamProvider;
    }

    public Task<ReopenKasirShiftResponse> Handle(ReopenKasirShiftCommand request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.ShiftId, nameof(request.ShiftId));
        Guard.Against.NullOrWhiteSpace(request.SupervisorId, nameof(request.SupervisorId));
        Guard.Against.NullOrWhiteSpace(request.SupervisorPassword, nameof(request.SupervisorPassword));
        Guard.Against.NullOrWhiteSpace(request.AlasanVoid, nameof(request.AlasanVoid));

        var shift = _kasirShiftRepo.GetKey(request.ShiftId)
            ?? throw new KeyNotFoundException($"Shift kasir {request.ShiftId} tidak ditemukan.");

        if (!shift.IsClosed)
        {
            throw new BusinessValidationException($"Shift kasir {request.ShiftId} harus berstatus TUTUP untuk dapat di-reopen.");
        }

        var (isValidSupervisor, resolvedPegId) = KasirSupervisorUsmanAuthHelper.ValidateSupervisor(
            _usmanGetUserService,
            request.SupervisorId,
            request.SupervisorPassword);
        if (!isValidSupervisor)
        {
            throw new BusinessValidationException("Kredensial supervisor tidak valid atau user tidak memiliki hak otorisasi.");
        }

        var activeShift = _kasirShiftRepo.GetActiveShift(shift.KasirId);
        if (activeShift is not null && !string.Equals(activeShift.ShiftId, shift.ShiftId, StringComparison.OrdinalIgnoreCase))
        {
            throw new BusinessValidationException(
                $"Kasir {shift.KasirId} masih memiliki shift aktif {activeShift.ShiftId} berstatus BUKA.");
        }

        var petugasVoid = !string.IsNullOrWhiteSpace(resolvedPegId)
            ? resolvedPegId
            : request.SupervisorId.Trim();

        shift.ReopenShift(
            petugasVoid: petugasVoid,
            alasanVoid: request.AlasanVoid.Trim(),
            voidTime: _tglJamProvider.Now);
        _kasirShiftRepo.Save(shift);

        var response = new ReopenKasirShiftResponse(
            ShiftId: shift.ShiftId,
            KasirId: shift.KasirId,
            StatusShift: shift.StatusShift,
            LastVoidedLapKas: shift.LastVoidedLapKas,
            TglVoid: shift.TglVoid,
            JamVoid: shift.JamVoid,
            PetugasVoid: shift.PetugasVoid,
            AlasanVoid: shift.AlasanVoid);

        return Task.FromResult(response);
    }
}
