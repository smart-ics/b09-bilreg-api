using Bilreg.Application.AdmisiContext.AntrianFeature;
using Bilreg.Application.AdmisiContext.BookingFeature;
using Bilreg.Application.AdmisiContext.EmrAntrianOutboundFeature;
using Bilreg.Application.AdmisiContext.BookingFeature.UseCases;
using Bilreg.Application.AdmisiContext.JadwalPraktekFeature;
using Bilreg.Application.PasienContext.PasienFeature;
using Bilreg.Domain.AdmisiContext.AntrianFeature;
using Bilreg.Domain.AdmisiContext.BookingFeature;
using Bilreg.Domain.AdmisiContext.EmrAntrianOutboundFeature;
using Bilreg.Domain.AdmisiContext.JadwalPraktekFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Test.Shared;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.AdmisiContext.BookingFeature;

public class BookingCreateSoftDuplicateHandlerTest
{
    private readonly Mock<IJadwalPraktekRepo> _jadwalRepo = new();
    private readonly Mock<IAntrianRepo> _antrianRepo = new();
    private readonly Mock<IAntrianFactory> _antrianFactory = new();
    private readonly Mock<IBookingRepo> _bookingRepo = new();
    private readonly Mock<IPasienTrackerRepo> _trackerRepo = new();
    private readonly Mock<IPasienRepo> _pasienRepo = new();
    private readonly Mock<IAntrianMapRepo> _antrianMapRepo = new();
    private readonly Mock<IEmrAntrianOutboundQueueRepo> _emrQueueRepo = new();
    private readonly EmrAntrianOutboundEnqueueService _emrEnqueue;
    private readonly Mock<IJadwalPraktekFeatureResolver> _featureResolver = new();
    private readonly Mock<IJourneyCandidateFinder> _candidateFinder = new();
    private readonly Mock<IQueueNumberCompatibilityAdapter> _queueAdapter = new();
    private readonly Mock<IClinicQueueRefreshPublisher> _clinicQueueRefreshPublisher = new();
    private readonly BookingCreateHandler _sut;

    public BookingCreateSoftDuplicateHandlerTest()
    {
        _emrEnqueue = new EmrAntrianOutboundEnqueueService(_emrQueueRepo.Object);
        _sut = new BookingCreateHandler(
            _jadwalRepo.Object,
            _antrianRepo.Object,
            _antrianFactory.Object,
            _bookingRepo.Object,
            _trackerRepo.Object,
            _pasienRepo.Object,
            _antrianMapRepo.Object,
            _emrEnqueue,
            _queueAdapter.Object,
            _featureResolver.Object,
            _candidateFinder.Object,
            TestTglJamProvider.Instance,
            _clinicQueueRefreshPublisher.Object);
    }

    [Fact]
    public async Task Handle_WhenCandidatesExistAndNotForced_ThenReturnsSoftDuplicateWithoutCreating()
    {
        var candidates = new List<TrkJourneyCandidateDto>
        {
            new("T1", "ANI", "2000-01-02", "2025-10-24", "2025-10-10", "2025-10-24",
            [
                new TrkJourneyCandidateEventDto(1, "BOOKING", "2025-10-10 09:00:00", "B1")
            ])
        };
        _candidateFinder
            .Setup(x => x.Find("ANI", new DateOnly(2000, 1, 2), new DateOnly(2025, 10, 24)))
            .Returns(candidates);

        var cmd = BaseCmd(isForce: false, selectedTrackerId: "");
        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.IsDuplicated.Should().BeTrue();
        result.IsCreated.Should().BeFalse();
        result.BookingId.Should().Be("-");
        result.NoAntrian.Should().Be(0);
        result.Candidates.Should().HaveCount(1);
        _bookingRepo.Verify(x => x.SaveChanges(It.IsAny<BookingModel>()), Times.Never);
        _emrQueueRepo.Verify(x => x.SaveChanges(It.IsAny<EmrAntrianOutboundQueueModel>()), Times.Never);
        _clinicQueueRefreshPublisher.Verify(
            x => x.PublishRefreshHint(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_WhenForcedDespiteCandidates_ThenCreatesNewTracker()
    {
        SetupCreatePath();
        _candidateFinder
            .Setup(x => x.Find(It.IsAny<string>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>()))
            .Returns([
                new TrkJourneyCandidateDto("T1", "ANI", "2000-01-02", "2025-10-24",
                    "2025-10-10", "2025-10-24", [])
            ]);

        PasienTrackerModel? savedTracker = null;
        _trackerRepo
            .Setup(x => x.SaveChanges(It.IsAny<PasienTrackerModel>()))
            .Callback<PasienTrackerModel>(t => savedTracker = t);

        var result = await _sut.Handle(BaseCmd(isForce: true), CancellationToken.None);

        result.IsCreated.Should().BeTrue();
        result.IsDuplicated.Should().BeFalse();
        result.BookingId.Should().NotBe("-");
        savedTracker.Should().NotBeNull();
        savedTracker!.ListEvent.Should().Contain(e => e.EventName == "BOOKING");
        _candidateFinder.Verify(
            x => x.Find(It.IsAny<string>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>()),
            Times.Never);
        _clinicQueueRefreshPublisher.Verify(
            x => x.PublishRefreshHint("LY1", "DR1", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_WhenSelectedTrackerId_ThenReusesTrackerAndAppendsBooking()
    {
        SetupCreatePath();
        var existing = PasienTrackerModel.Create(
            new PersonType("ANI", new DateOnly(2000, 1, 2)),
            new DateOnly(2025, 10, 24),
            "BOOKING", "B-OLD",
            new DateTime(2025, 10, 10, 9, 0, 0));
        var stableId = existing.PasienTrackerId;

        _trackerRepo
            .Setup(x => x.LoadEntity(It.IsAny<IPasienTrackerKey>()))
            .Returns(MayBe.From(existing));

        PasienTrackerModel? savedTracker = null;
        _trackerRepo
            .Setup(x => x.SaveChanges(It.IsAny<PasienTrackerModel>()))
            .Callback<PasienTrackerModel>(t => savedTracker = t);

        var result = await _sut.Handle(
            BaseCmd(isForce: false, selectedTrackerId: stableId),
            CancellationToken.None);

        result.IsCreated.Should().BeTrue();
        result.PasienTrackerId.Should().Be(stableId);
        savedTracker!.PasienTrackerId.Should().Be(stableId);
        savedTracker.ListEvent.Count(e => e.EventName == "BOOKING").Should().Be(2);
        _candidateFinder.Verify(
            x => x.Find(It.IsAny<string>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>()),
            Times.Never);
        _clinicQueueRefreshPublisher.Verify(
            x => x.PublishRefreshHint("LY1", "DR1", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_WhenSessionAlreadyHasEntryNo1_ForwardsOccupiedNumbersToReserveForBooking()
    {
        SetupCreatePath();
        var tglBerobat = new DateOnly(2025, 10, 24);
        var jadwal = JadwalPraktekType.Default with
        {
            JadwalPraktekId = "JP1",
            Hari = tglBerobat.DayOfWeek,
            JamMulai = new TimeOnly(8, 0),
            JamSelesai = new TimeOnly(12, 0),
            Dokter = new PpaReff("DR1", "Dokter"),
            Layanan = new LayananReff("LY1", "Layanan")
        };
        var seqTag = AntrianModel.GenSequenceTag(tglBerobat, jadwal);
        var entry1 = AntrianEntryModel.Create(
            1, new PersonType("HiDok", new DateOnly(1990, 1, 1)),
            PasienTrackerModel.Default, "BK-HIDOK", "BOK", new DateTime(2025, 10, 24, 8, 0, 0));
        var antrianWithSlot1 = new AntrianModel(
            "AN1", tglBerobat, new TimeOnly(8, 0), new TimeOnly(12, 0),
            seqTag, "desc", new ServicePointType("SP1", "desc"), [entry1], null!);
        _antrianRepo.Setup(x => x.ListData(tglBerobat)).Returns([
            new AntrianHeaderView("AN1", "desc", tglBerobat, new TimeOnly(8, 0), seqTag)
        ]);
        _antrianRepo.Setup(x => x.LoadEntity(It.IsAny<IAntrianKey>())).Returns(MayBe.From(antrianWithSlot1));

        var mapDetil2 = new AntrianMapDetilModel(2, "", "", "", "AUTO", false);
        var reserved2 = ReservedQueueNumber.FromMap(AntrianMapModel.Default, mapDetil2);
        IReadOnlyCollection<int>? capturedOccupied = null;
        _queueAdapter
            .Setup(x => x.ReserveForBooking(
                It.IsAny<JadwalPraktekType>(), tglBerobat, It.IsAny<BookingModel>(), It.IsAny<PasienModel>(), It.IsAny<IReadOnlyCollection<int>?>()))
            .Callback<JadwalPraktekType, DateOnly, BookingModel, PasienModel, IReadOnlyCollection<int>?>((_, _, _, _, occ) => capturedOccupied = occ)
            .Returns(Result<ReservedQueueNumber>.Success(reserved2));
        _queueAdapter
            .Setup(x => x.ProjectIntoQueueSession(
                It.IsAny<AntrianModel>(),
                reserved2,
                It.IsAny<PasienTrackerModel>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<DateTime>()))
            .Returns<AntrianModel, ReservedQueueNumber, PasienTrackerModel, string, string, DateTime>(
                (q, r, t, reffId, reffDesc, at) => q.AddEntry(r.NoUrut, t, reffId, reffDesc, at));

        var result = await _sut.Handle(BaseCmd(isForce: true), CancellationToken.None);

        result.NoAntrian.Should().Be(2);
        capturedOccupied.Should().NotBeNull();
        capturedOccupied.Should().Contain(1);
    }

    private void SetupCreatePath()
    {
        var tglBerobat = new DateOnly(2025, 10, 24);
        var jamMulai = new TimeOnly(8, 0);
        var dokter = new PpaReff("DR1", "Dokter");
        var layanan = new LayananReff("LY1", "Layanan");
        var jadwal = JadwalPraktekType.Default with
        {
            JadwalPraktekId = "JP1",
            Hari = tglBerobat.DayOfWeek,
            JamMulai = jamMulai,
            JamSelesai = new TimeOnly(12, 0),
            Dokter = dokter,
            Layanan = layanan
        };

        _featureResolver.SetupGet(x => x.UseResolver).Returns(false);
        _jadwalRepo.Setup(x => x.ListData(It.IsAny<IPpaKey>())).Returns([jadwal]);

        var antrian = new AntrianModel(
            "AN1", tglBerobat, jamMulai, new TimeOnly(12, 0),
            AntrianModel.GenSequenceTag(tglBerobat, jadwal), "desc",
            new ServicePointType(dokter.PpaId.Replace(' ', '$'), "desc"),
            [], null!);
        _antrianRepo.Setup(x => x.ListData(tglBerobat)).Returns([]);
        _antrianFactory
            .Setup(x => x.Create(tglBerobat, It.IsAny<JadwalPraktekType>()))
            .Returns(antrian);

        var mapHdr = AntrianMapModel.Default;
        var mapDetil = new AntrianMapDetilModel(7, "", "", "", "AUTO", false);
        var reserved = ReservedQueueNumber.FromMap(mapHdr, mapDetil);
        _queueAdapter
            .Setup(x => x.ReserveForBooking(
                It.IsAny<JadwalPraktekType>(),
                tglBerobat,
                It.IsAny<BookingModel>(),
                It.IsAny<PasienModel>(),
                It.IsAny<IReadOnlyCollection<int>?>()))
            .Returns(Result<ReservedQueueNumber>.Success(reserved));
        _queueAdapter
            .Setup(x => x.ProjectIntoQueueSession(
                It.IsAny<AntrianModel>(),
                reserved,
                It.IsAny<PasienTrackerModel>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<DateTime>()))
            .Returns<AntrianModel, ReservedQueueNumber, PasienTrackerModel, string, string, DateTime>(
                (q, r, t, reffId, reffDesc, at) =>
                    q.AddEntry(r.NoUrut, t, reffId, reffDesc, at));
    }

    [Fact]
    public async Task Handle_WhenSamePatientAlreadyBookedInSameSession_ThenThrowsArgumentException()
    {
        var tglBerobat = new DateOnly(2025, 10, 24);
        SetupCreatePath();
        var existingPerson = new PersonInfoType(
            "ANI", new DateOnly(2000, 1, 2), "P",
            AlamatType.Default, ContactType.Default, IdentitasType.Default);
        _bookingRepo
            .Setup(x => x.ListDataTglBerobat(It.IsAny<Nuna.Lib.ValidationHelper.Periode>()))
            .Returns([
                new BookingView(
                    "B-EXISTING", DateTime.Today, existingPerson,
                    Bilreg.Domain.AdmisiContext.RegFeature.RegModel.Default.ToReff(),
                    tglBerobat, new TimeOnly(8, 0),
                    LayananType.Default.ToReff(), new PpaReff("DR1", "Dokter"), 1)
            ]);

        var act = async () => await _sut.Handle(BaseCmd(isForce: true), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*sudah memiliki booking aktif pada sesi dokter tersebut*");
        _bookingRepo.Verify(x => x.SaveChanges(It.IsAny<BookingModel>()), Times.Never);
    }

    private static BookingCreateCmd BaseCmd(bool isForce, string selectedTrackerId = "") =>
        new(
            PasienId: "",
            PasienName: "ANI",
            TglLahir: "2000-01-02",
            Gender: "P",
            Alamat: "Jl A",
            NoTelp: "081",
            DokterId: "DR1",
            TglBerobat: "2025-10-24",
            JamMulai: "08:00",
            UserId: "user1",
            IsForceDuplicatedTracker: isForce,
            SelectedTrackerId: selectedTrackerId);
}
