using Bilreg.Application.AdmisiContext.BookingFeature;
using Bilreg.Application.AdmisiContext.EmrAntrianOutboundFeature;
using Bilreg.Application.AdmisiContext.JadwalPraktekFeature;
using Bilreg.Domain.AdmisiContext.JadwalPraktekFeature;
using Bilreg.Application.AdmisiContext.AntrianFeature;
using Bilreg.Application.PasienContext.PasienFeature;
using Bilreg.Domain.AdmisiContext.AntrianFeature;
using Bilreg.Domain.AdmisiContext.BookingFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.Shared.Helpers;
using MediatR;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;
using System.Globalization;

namespace Bilreg.Application.AdmisiContext.BookingFeature.UseCases;

public record BookingCreateCmd(string PasienId, string PasienName, string TglLahir,
    string Gender, string Alamat, string NoTelp,
    string DokterId, string TglBerobat, string JamMulai, string UserId,
    bool IsForceDuplicatedTracker,
    string SelectedTrackerId = "") : IRequest<BookingCreateResponse>;

public record BookingCreateResponse(
    string BookingId,
    int NoAntrian,
    bool IsDuplicated,
    bool IsCreated,
    string PasienTrackerId,
    IEnumerable<TrkJourneyCandidateDto> Candidates,
    string QueueLabel = "",
    string PrefixAntrian = "");

public class BookingCreateHandler : IRequestHandler<BookingCreateCmd, BookingCreateResponse>
{
    private readonly IJadwalPraktekRepo _jadwalPraktekRepo;
    private readonly IAntrianRepo _antrianRepo;
    private readonly IAntrianFactory _antrianFactory;
    private readonly IBookingRepo _bookingRepo;
    private readonly IPasienTrackerRepo _trackerRepo;
    private readonly IPasienRepo _pasienRepo;
    private readonly IAntrianMapRepo _antrianMapRepo;
    private readonly EmrAntrianOutboundEnqueueService _emrOutboundEnqueue;
    private readonly IQueueNumberCompatibilityAdapter _queueNumberAdapter;
    private readonly IJadwalPraktekFeatureResolver _featureResolver;
    private readonly IJourneyCandidateFinder _candidateFinder;
    private readonly ITglJamProvider _tglJamProvider;
    private readonly IClinicQueueRefreshPublisher _clinicQueueRefreshPublisher;

    public BookingCreateHandler(IJadwalPraktekRepo jadwalPraktekRepo,
        IAntrianRepo antrianRepo, IAntrianFactory antrianFactory,
        IBookingRepo bookingRepo, IPasienTrackerRepo trackerRepo,
        IPasienRepo pasienRepo, IAntrianMapRepo antrianMapRepo,
        EmrAntrianOutboundEnqueueService emrOutboundEnqueue,
        IQueueNumberCompatibilityAdapter queueNumberAdapter,
        IJadwalPraktekFeatureResolver featureResolver,
        IJourneyCandidateFinder candidateFinder,
        ITglJamProvider tglJamProvider,
        IClinicQueueRefreshPublisher? clinicQueueRefreshPublisher = null)
    {
        _jadwalPraktekRepo = jadwalPraktekRepo;
        _antrianRepo = antrianRepo;
        _antrianFactory = antrianFactory;
        _bookingRepo = bookingRepo;
        _trackerRepo = trackerRepo;
        _pasienRepo = pasienRepo;
        _antrianMapRepo = antrianMapRepo;
        _emrOutboundEnqueue = emrOutboundEnqueue;
        _queueNumberAdapter = queueNumberAdapter;
        _featureResolver = featureResolver;
        _candidateFinder = candidateFinder;
        _tglJamProvider = tglJamProvider;
        _clinicQueueRefreshPublisher = clinicQueueRefreshPublisher ?? new NullClinicQueueRefreshPublisher();
    }

    public async Task<BookingCreateResponse> Handle(BookingCreateCmd request, CancellationToken cancellationToken)
    {
        var occurredAt = _tglJamProvider.Now;
        //  GUARD
        if (request.PasienId.Trim() != string.Empty && request.PasienName.Trim() != string.Empty)
            throw new ArgumentException("Kosongkan PasienName jika booking menggunakan PasienId");

        var tglBerobat = DateOnly.Parse(request.TglBerobat);

        //  create person
        var px = request.PasienId != string.Empty ?
            FindPasien(request) :
            PasienModel.Default;

        var person = request.PasienId == string.Empty ?
            CreatePerson(request) :
            px.Person;

        var selectedTrackerId = request.SelectedTrackerId?.Trim() ?? string.Empty;
        var hasSelectedTracker = !string.IsNullOrEmpty(selectedTrackerId);

        // Soft-duplicate advisory: present all candidates; do not create (BR-TRK-022..025).
        if (!request.IsForceDuplicatedTracker && !hasSelectedTracker)
        {
            var candidates = _candidateFinder.Find(person.PersonName, person.TglLahir, tglBerobat);
            if (candidates.Count > 0)
            {
                return new BookingCreateResponse(
                    "-", 0, true, false, "-", candidates);
            }
        }

        //      cek jadwal
        var dokter = PpaType.Key(request.DokterId);
        var jamMulai = TimeOnly.ParseExact(request.JamMulai, "HH:mm", CultureInfo.InvariantCulture);
        var schedule = BookingScheduleResolver.Resolve(
            _featureResolver, _jadwalPraktekRepo, dokter, tglBerobat, jamMulai);

        //  guard: prevent duplicate booking for same patient in the same doctor session
        var existingDayBookings = _bookingRepo.ListDataTglBerobat(
            new Periode(tglBerobat.ToDateTime(TimeOnly.MinValue))) ?? [];
        var hasSameSessionBooking = existingDayBookings.Any(b =>
            b.Dokter.PpaId == dokter.PpaId &&
            b.JamPraktek == jamMulai &&
            b.Person.IsSimilar(person));
        if (hasSameSessionBooking)
            throw new ArgumentException(
                $"Pasien '{person.PersonName}' sudah memiliki booking aktif pada sesi dokter tersebut ({tglBerobat:yyyy-MM-dd} {jamMulai:HH:mm}).");

        //  create booking
        var booking = _featureResolver.UseResolver
            ? BookingModel.CreateLocalFromEffective(person, schedule.Effective, request.UserId, occurredAt)
            : BookingModel.CreateLocal(person, tglBerobat, schedule.LegacyJadwal, request.UserId, occurredAt);

        //  ambil nomor antrian
        var listAntrian = _antrianRepo.ListData(tglBerobat);
        var sequenceTag = _featureResolver.UseResolver
            ? AntrianModel.GenSequenceTag(tglBerobat, schedule.Effective)
            : AntrianModel.GenSequenceTag(tglBerobat, schedule.LegacyJadwal);
        var antrianView = listAntrian.FirstOrDefault(x => x.SequenceTag == sequenceTag);
        var antrian = antrianView is null
            ? (_featureResolver.UseResolver
                ? _antrianFactory.Create(tglBerobat, schedule.Effective)
                : _antrianFactory.Create(tglBerobat, schedule.LegacyJadwal))
            : _antrianRepo.LoadEntity(antrianView).Value;

        var rawPrefix = schedule.LegacyJadwal.Ruang?.PrefixAntrian ?? schedule.Effective.Ruang?.PrefixAntrian;
        TryUpdateAntrianPrefix(antrian, rawPrefix);

        var tracker = ResolveTracker(booking, selectedTrackerId, hasSelectedTracker, occurredAt);

        var occupiedNumbers = antrian.ListEntry.Select(x => x.NoUrut).ToArray();
        var reserved = _queueNumberAdapter.ReserveForBooking(
            schedule.LegacyJadwal, tglBerobat, booking, px, occupiedNumbers).Value;

        //  persisting
        BookingCreateResponse response;
        using (var trans = TransHelper.NewScope())
        {
            var antEntry = _queueNumberAdapter.ProjectIntoQueueSession(
                antrian, reserved, tracker, booking.BookingId, "BOK", occurredAt);
            booking.AssignNoAntrian(antEntry.NoUrut);

            //      writing database
            _bookingRepo.SaveChanges(booking);
            _antrianRepo.SaveChanges(antrian);
            _trackerRepo.SaveChanges(tracker);
            _antrianMapRepo.SaveChanges(reserved.Map);

            var pasienId = px.PasienId == "-" ? "-" : px.PasienId;
            var emrPayload = new AddAntrianEmrByBookingCmd(
                booking.BookingId, pasienId, booking.Person.PersonName,
                booking.Layanan.LayananId, booking.Dokter.PpaId, booking.TglBerobat.ToString("yyyy-MM-dd"),
                booking.JamPraktek.ToString("HH:mm", CultureInfo.InvariantCulture), booking.NoAntrian);
            _emrOutboundEnqueue.TryEnqueueAddBooking(emrPayload, occurredAt);

            trans.Complete();
            response = new BookingCreateResponse(
                booking.BookingId,
                antEntry.NoUrut,
                false,
                true,
                tracker.PasienTrackerId,
                [],
                antrian.FormatClinicQueueLabel(antEntry.NoUrut),
                antrian.QueuePrefixSnapshot);
        }

        await _clinicQueueRefreshPublisher.PublishRefreshHint(booking.Layanan.LayananId, booking.Dokter.PpaId, cancellationToken);

        return response;
    }

    private PasienTrackerModel ResolveTracker(
        BookingModel booking,
        string selectedTrackerId,
        bool hasSelectedTracker,
        DateTime occurredAt)
    {
        if (!hasSelectedTracker)
            return PasienTrackerModel.Create(booking, occurredAt);

        var tracker = _trackerRepo.LoadEntity(PasienTrackerModel.Key(selectedTrackerId))
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException(
                    $"PasienTracker '{selectedTrackerId}' not found"));
        tracker.AddEvent("BOOKING", booking.BookingId, occurredAt);
        return tracker;
    }

    private static void TryUpdateAntrianPrefix(AntrianModel antrian, string? rawPrefix)
    {
        if (string.IsNullOrWhiteSpace(rawPrefix) || rawPrefix.Trim() == "-")
            return;

        var normalized = rawPrefix.Trim();
        if (normalized.Length > 2)
            normalized = normalized.Substring(0, 2);

        try
        {
            antrian.TryUpdatePrefix(AntrianModel.NormalizeClinicPrefix(normalized));
        }
        catch
        {
        }
    }

    private PasienModel FindPasien(BookingCreateCmd request)
    {
        var pasienKey = PasienModel.Key(request.PasienId);
        var pasien = _pasienRepo.LoadEntity(pasienKey).GetValueOrDefault(PasienModel.Default);
        return pasien;
    }

    private static PersonInfoType CreatePerson(BookingCreateCmd request)
    {
        var tglLahir = DateOnly.ParseExact(request.TglLahir, "yyyy-MM-dd");
        var alamat = new AlamatType([request.Alamat], "-", "-");
        var contact = new ContactType(JenisContactEnum.Phone, request.NoTelp);
        var person = new PersonInfoType(
            request.PasienName, tglLahir, request.Gender,
            alamat, contact, IdentitasType.Default);
        return person;
    }
}
