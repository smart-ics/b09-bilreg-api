using System.Globalization;
using Ardalis.GuardClauses;
using Bilreg.Application.AdmisiContext.BookingFeature.UseCases;
using Bilreg.Application.IgdContext.BedIgdFeature;
using Bilreg.Application.IgdContext.RedirectRajalFeature;
using Bilreg.Domain.IgdContext.BedIgdFeature;
using Bilreg.Domain.IgdContext.IgdVisitFeature;
using Bilreg.Domain.IgdContext.RedirectRajalFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using MediatR;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.IgdContext.IgdVisitFeature.UseCases;

public record IgdVisitRedirectRawatJalanCmd(
    string IgdVisitId,
    string TglBerobat,
    string LayananId,
    string DokterId,
    string JamMulai,
    string PasienName,
    string TglLahir,
    string Gender,
    string NoTelp,
    string Alamat,
    string Reason,
    string UserId)
    : IRequest<IgdVisitRedirectRawatJalanResponse>, IIgdVisitKey;

public record IgdVisitRedirectRawatJalanResponse(
    string IgdVisitId,
    string RedirectRajalId,
    string BookingId,
    int NoAntrian,
    string QueueLabel);

public class IgdVisitRedirectRawatJalanHandler : IRequestHandler<IgdVisitRedirectRawatJalanCmd, IgdVisitRedirectRawatJalanResponse>
{
    private static readonly DateOnly SentinelDate = new(3000, 1, 1);

    private readonly IIgdVisitRepo _igdVisitRepo;
    private readonly IRedirectRajalRepo _redirectRepo;
    private readonly IBedIgdRepo _bedIgdRepo;
    private readonly IPakaiBedIgdRepo _pakaiBedIgdRepo;
    private readonly IMediator _mediator;
    private readonly ITglJamProvider _tglJamProvider;

    public IgdVisitRedirectRawatJalanHandler(
        IIgdVisitRepo igdVisitRepo,
        IRedirectRajalRepo redirectRepo,
        IBedIgdRepo bedIgdRepo,
        IPakaiBedIgdRepo pakaiBedIgdRepo,
        IMediator mediator,
        ITglJamProvider tglJamProvider)
    {
        _igdVisitRepo = igdVisitRepo;
        _redirectRepo = redirectRepo;
        _bedIgdRepo = bedIgdRepo;
        _pakaiBedIgdRepo = pakaiBedIgdRepo;
        _mediator = mediator;
        _tglJamProvider = tglJamProvider;
    }

    public async Task<IgdVisitRedirectRawatJalanResponse> Handle(
        IgdVisitRedirectRawatJalanCmd request,
        CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.IgdVisitId, nameof(request.IgdVisitId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        var visit = _igdVisitRepo.LoadEntity(request)
            .GetValueOrThrow($"IgdVisit '{request.IgdVisitId}' not found");

        if (visit.IsTerminal)
            throw new InvalidOperationException(
                $"Visit {visit.IgdVisitId} sudah {visit.AdministrativeState}; tidak dapat redirect.");

        if (visit.HasReg)
            throw new InvalidOperationException(
                $"Visit {visit.IgdVisitId} sudah memiliki registrasi ({visit.Reg.RegId}); tidak dapat redirect ke rawat jalan.");

        var validated = ValidateInputs(request);

        var bookingCmd = new BookingCreateCmd(
            PasienId: string.Empty,
            PasienName: validated.PasienName,
            TglLahir: validated.TglLahirStr,
            Gender: validated.Gender,
            Alamat: validated.Alamat,
            NoTelp: validated.NoTelp,
            DokterId: validated.DokterId,
            TglBerobat: validated.TglBerobatStr,
            JamMulai: validated.JamMulaiStr,
            UserId: request.UserId,
            IsForceDuplicatedTracker: true);

        var bookingResult = await _mediator.Send(bookingCmd, cancellationToken);
        if (!bookingResult.IsCreated || string.IsNullOrWhiteSpace(bookingResult.BookingId) || bookingResult.BookingId == "-")
            throw new InvalidOperationException(
                "Gagal membuat Booking Rawat Jalan untuk pengalihan kunjungan IGD.");

        var audit = new AuditInfoType(request.UserId, _tglJamProvider.Now);

        using var trans = TransHelper.NewScope();
        if (visit.HasObserved)
        {
            var bed = _bedIgdRepo.LoadEntity(BedIgdModel.Key(visit.BedId))
                .GetValueOrThrow($"BedIgd '{visit.BedId}' not found (referenced by visit).");
            if (bed.CurrentIgdVisitId != visit.IgdVisitId)
                throw new InvalidOperationException(
                    $"Bed '{bed.BedIgdId}' tidak ditempati oleh visit '{visit.IgdVisitId}'.");

            var pakaiBedIgd = _pakaiBedIgdRepo.LoadOpenForBed(bed)
                .GetValueOrThrow($"PakaiBedIgd terbuka untuk bed '{bed.BedIgdId}' tidak ditemukan.");

            bed.Release(audit);
            pakaiBedIgd.Close(audit);
            visit.CheckOutBed(audit);

            _bedIgdRepo.SaveChanges(bed);
            _pakaiBedIgdRepo.SaveChanges(pakaiBedIgd);
        }

        visit.UpdateVisitor(
            new VisitorType(validated.PasienName, validated.Gender, validated.TglLahir, validated.NoTelp),
            audit);

        var redirect = RedirectRajalModel.Create(visit, validated.Reason, audit, bookingResult.BookingId);
        visit.RedirectToRawatJalan(
            redirect.RedirectRajalId,
            validated.Reason,
            audit,
            bookingResult.BookingId,
            bookingResult.QueueLabel);

        _redirectRepo.SaveChanges(redirect);
        _igdVisitRepo.SaveChanges(visit);
        trans.Complete();

        return new IgdVisitRedirectRawatJalanResponse(
            visit.IgdVisitId,
            redirect.RedirectRajalId,
            bookingResult.BookingId,
            bookingResult.NoAntrian,
            bookingResult.QueueLabel ?? string.Empty);
    }

    private static ValidatedRedirectInputs ValidateInputs(IgdVisitRedirectRawatJalanCmd request)
    {
        var tglBerobatStr = request.TglBerobat?.Trim() ?? string.Empty;
        if (!DateOnly.TryParseExact(tglBerobatStr, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw new ArgumentException("TglBerobat wajib diisi dengan format yyyy-MM-dd.", nameof(request.TglBerobat));

        var layananId = request.LayananId?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(layananId) || layananId == "-")
            throw new ArgumentException("LayananId wajib diisi.", nameof(request.LayananId));

        var dokterId = request.DokterId?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(dokterId) || dokterId == "-")
            throw new ArgumentException("DokterId wajib diisi.", nameof(request.DokterId));

        var jamMulaiStr = request.JamMulai?.Trim() ?? string.Empty;
        if (!TimeOnly.TryParseExact(jamMulaiStr, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw new ArgumentException("JamMulai wajib diisi dengan format HH:mm.", nameof(request.JamMulai));

        var pasienName = request.PasienName?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(pasienName) || pasienName == "-" || IsAnonymousPlaceholder(pasienName))
            throw new ArgumentException("PasienName asli (non-anonim) wajib diisi.", nameof(request.PasienName));

        var tglLahirStr = request.TglLahir?.Trim() ?? string.Empty;
        if (!DateOnly.TryParseExact(tglLahirStr, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var tglLahir)
            || tglLahir == SentinelDate)
            throw new ArgumentException("TglLahir wajib diisi dengan format yyyy-MM-dd yang valid.", nameof(request.TglLahir));

        var gender = request.Gender?.Trim().ToUpperInvariant() ?? string.Empty;
        if (gender is not ("L" or "P"))
            throw new ArgumentException("Gender wajib diisi dengan 'L' atau 'P'.", nameof(request.Gender));

        var noTelp = string.IsNullOrWhiteSpace(request.NoTelp) ? "-" : request.NoTelp.Trim();
        var alamat = string.IsNullOrWhiteSpace(request.Alamat) ? "-" : request.Alamat.Trim();
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? "-" : request.Reason.Trim();

        return new ValidatedRedirectInputs(
            tglBerobatStr,
            layananId,
            dokterId,
            jamMulaiStr,
            pasienName,
            tglLahir,
            tglLahirStr,
            gender,
            noTelp,
            alamat,
            reason);
    }

    private static bool IsAnonymousPlaceholder(string name)
    {
        var normalized = string.Join(' ', name.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .ToLowerInvariant();
        return normalized is "mr. x" or "mrs. x" or "mr./mrs. x" or "mr x" or "mrs x" or "mr/mrs x" or "mr./mrs x";
    }

    private sealed record ValidatedRedirectInputs(
        string TglBerobatStr,
        string LayananId,
        string DokterId,
        string JamMulaiStr,
        string PasienName,
        DateOnly TglLahir,
        string TglLahirStr,
        string Gender,
        string NoTelp,
        string Alamat,
        string Reason);
}
