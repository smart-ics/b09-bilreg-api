using Bilreg.Application.AccountingContext.JurnalFeature;
using Bilreg.Application.AdmisiContext.AntrianFeature;
using Bilreg.Application.AdmisiContext.BookingFeature;
using Bilreg.Application.AdmisiContext.EmrAntrianOutboundFeature;
using Bilreg.Application.AdmisiContext.JaminanFeature;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.AdmisiContext.RegFeature.UseCases;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.IgdContext.IgdVisitFeature;
using Bilreg.Application.PaymentContext.TrsBillingFeature;
using Bilreg.Application.Shared.AuditLogFeature;
using Bilreg.Domain.AdmisiContext.AntrianFeature;
using Bilreg.Domain.AdmisiContext.BookingFeature;
using Bilreg.Domain.AdmisiContext.JadwalPraktekFeature;
using Bilreg.Domain.AdmisiContext.JaminanFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.AdmisiContext.RujukanFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.Shared.AuditLogFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Infrastructure.IgdContext.IgdVisitFeature;
using Bilreg.Test.Shared;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.AdmisiContext.RegFeature;

public class RegJalanBatalHandlerTest
{
    private readonly Mock<IRegRepo> _regRepo = new();
    private readonly Mock<IRegAktifRepo> _regAktifRepo = new();
    private readonly Mock<IAntrianRepo> _antrianRepo = new();
    private readonly Mock<ITindakanRepo> _tdkRepo = new();
    private readonly Mock<ITrsBillingRepo> _billingRepo = new();
    private readonly Mock<IAntrianMapRepo> _antrianMapRepo = new();
    private readonly Mock<IPasienTrackerRepo> _trackerRepo = new();
    private readonly Mock<IJurnalRepo> _jurnalRepo = new();
    private readonly Mock<IDashboardEmrRemoveRegService> _dashboard = new();
    private readonly Mock<IBookingRepo> _bookingRepo = new();
    private readonly Mock<IAuditRepo> _auditRepo = new();
    private readonly Mock<IQueueNumberCompatibilityAdapter> _queueAdapter = new();
    private readonly Mock<IEmrAntrianOutboundQueueRepo> _EmrAntrianOutboundQueueRepo = new();
    private readonly Mock<IIgdVisitRepo> _igdVisitRepo = new();
    private readonly Mock<IClinicQueueRefreshPublisher> _clinicQueueRefreshPublisher = new();
    private readonly RegJalanBatalHandler _sut;

    public RegJalanBatalHandlerTest()
    {
        _sut = new RegJalanBatalHandler(
            _regRepo.Object,
            _regAktifRepo.Object,
            _antrianRepo.Object,
            _tdkRepo.Object,
            _billingRepo.Object,
            _antrianMapRepo.Object,
            _trackerRepo.Object,
            _jurnalRepo.Object,
            _dashboard.Object,
            _bookingRepo.Object,
            _auditRepo.Object,
            _queueAdapter.Object,
            TestTglJamProvider.Instance,
            _EmrAntrianOutboundQueueRepo.Object,
            _igdVisitRepo.Object,
            clinicQueueRefreshPublisher: _clinicQueueRefreshPublisher.Object);
    }

    [Fact]
    public async Task Handle_WhenRegistrationCancelled_ThenRetainsTrackerAndAppendsRegisterCancelled()
    {
        // Arrange
        var regDate = new DateOnly(2025, 11, 1);
        var reg = CreateReg(regDate);
        var booking = CreateBooking(regDate);
        var tracker = PasienTrackerModel.Create(booking, new DateTime(2025, 10, 10, 9, 0, 0));
        var stableId = tracker.PasienTrackerId;

        var entry = AntrianEntryModel.Create(1, tracker.Person, tracker, reg.RegId, "REG",
            new DateTime(2025, 11, 1, 8, 0, 0));
        var antrian = new AntrianModel("AN1", regDate, new TimeOnly(8, 0), new TimeOnly(12, 0),
            "TAG1", "desc", new ServicePointType("TAG1", "desc"), [entry], null!);
        var antrianView = new AntrianView(
            "AN1", (int)AntrianStatusEnum.Waiting, 1, tracker.Person.PersonName,
            reg.RegId, "REG", regDate.ToDateTime(TimeOnly.MinValue), "TAG1",
            reg.Dokter.PpaId, "desc", new TimeOnly(8, 0), new TimeOnly(12, 0));

        _regRepo.Setup(x => x.LoadEntity(It.IsAny<IRegKey>())).Returns(MayBe.From(reg));
        _bookingRepo.Setup(x => x.ListDataTglBerobat(It.IsAny<Periode>()))
            .Returns(Enumerable.Empty<BookingView>());
        _tdkRepo.Setup(x => x.ListData(It.IsAny<IRegKey>()))
            .Returns(Enumerable.Empty<TindakanView>());
        _billingRepo.Setup(x => x.ListData(It.IsAny<IRegKey>()))
            .Returns(Enumerable.Empty<TrsBillView>());
        _antrianRepo.Setup(x => x.ListData(It.IsAny<DateTime>())).Returns([antrianView]);
        _antrianRepo.Setup(x => x.LoadEntity(It.IsAny<IAntrianKey>())).Returns(MayBe.From(antrian));
        _antrianMapRepo.Setup(x => x.ListData(It.IsAny<ILayananKey>(), It.IsAny<IPpaKey>(), regDate))
            .Returns(Enumerable.Empty<AntrianMapHdrView>());
        _trackerRepo.Setup(x => x.LoadEntity(It.IsAny<IPasienTrackerKey>())).Returns(MayBe.From(tracker));

        PasienTrackerModel? saved = null;
        _trackerRepo.Setup(x => x.SaveChanges(It.IsAny<PasienTrackerModel>()))
            .Callback<PasienTrackerModel>(m => saved = m);

        // Act
        await _sut.Handle(new RegJalanBatalCmd(reg.RegId, "U1", "batal", "127.0.0.1", "test"),
            CancellationToken.None);

        // Assert
        _trackerRepo.Verify(x => x.DeleteEntity(It.IsAny<IPasienTrackerKey>()), Times.Never);
        _antrianRepo.Verify(x => x.SaveChanges(It.IsAny<AntrianModel>()), Times.Once);
        _regRepo.Verify(x => x.SaveChanges(It.IsAny<RegModel>()), Times.Once);
        saved.Should().NotBeNull();
        saved!.PasienTrackerId.Should().Be(stableId);
        saved.ListEvent.Should().Contain(x =>
            x.EventName == "REGISTER_CANCELLED" && x.ReffId == reg.RegId);
        _auditRepo.Verify(x => x.SaveChanges(It.IsAny<AuditLog>()), Times.Once);
        _clinicQueueRefreshPublisher.Verify(x => x.PublishRefreshHint("LAY01", "DR01", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenWalkInVoided_PassesDashBookingIdAndResolvesGenerateIdToRegId()
    {
        // Arrange
        var regDate = new DateOnly(2025, 11, 1);
        var reg = CreateReg(regDate);
        SetupBasicVoidMocks(reg, Enumerable.Empty<BookingView>());

        var antrolService = new Mock<IAntrolJetliService>();
        antrolService
            .Setup(x => x.BatalPasienAsync(It.IsAny<AntrolBatalPasienRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var syncService = new RajalAntrolSyncService(
            antrolService.Object,
            Mock.Of<IGetGrupJaminanJetliService>(),
            Mock.Of<ILogger<RajalAntrolSyncService>>());

        var mockSync = new Mock<IRajalAntrolSyncService>();
        RajalAntrolVoidContext? capturedCtx = null;
        mockSync
            .Setup(x => x.SyncRajalVoidedAsync(It.IsAny<RajalAntrolVoidContext>(), It.IsAny<CancellationToken>()))
            .Callback<RajalAntrolVoidContext, CancellationToken>((ctx, _) => capturedCtx = ctx)
            .Returns(Task.CompletedTask);

        var sutWithMockSync = CreateSut(mockSync.Object);
        await sutWithMockSync.Handle(new RegJalanBatalCmd(reg.RegId, "U1", "batal", "127.0.0.1", "test"),
            CancellationToken.None);

        capturedCtx.Should().NotBeNull();
        capturedCtx!.BookingId.Should().Be("-");
        capturedCtx.RegId.Should().Be(reg.RegId);
        capturedCtx.JenisReg.Should().Be(JenisRegEnum.RegJalan);

        var reg2 = CreateReg(regDate);
        SetupBasicVoidMocks(reg2, Enumerable.Empty<BookingView>());
        var sutWithRealSync = CreateSut(syncService);
        await sutWithRealSync.Handle(new RegJalanBatalCmd(reg2.RegId, "U1", "batal", "127.0.0.1", "test"),
            CancellationToken.None);

        antrolService.Verify(x => x.BatalPasienAsync(
            It.Is<AntrolBatalPasienRequest>(r => r.GenerateId == reg2.RegId && r.Keterangan == "batal"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenBookingVoided_ResolvesGenerateIdToBookingId()
    {
        // Arrange
        var regDate = new DateOnly(2025, 11, 1);
        var reg = CreateReg(regDate);
        var booking = CreateBooking(regDate);
        var bookingView = new BookingView(
            booking.BookingId, regDate.ToDateTime(TimeOnly.MinValue), booking.Person,
            reg.ToReff(), regDate, new TimeOnly(8, 0),
            reg.Layanan, reg.Dokter, 1);
        SetupBasicVoidMocks(reg, [bookingView]);
        _bookingRepo.Setup(x => x.LoadEntity(It.Is<IBookingKey>(k => k.BookingId == booking.BookingId)))
            .Returns(MayBe.From(booking));

        var antrolService = new Mock<IAntrolJetliService>();
        antrolService
            .Setup(x => x.BatalPasienAsync(It.IsAny<AntrolBatalPasienRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var syncService = new RajalAntrolSyncService(
            antrolService.Object,
            Mock.Of<IGetGrupJaminanJetliService>(),
            Mock.Of<ILogger<RajalAntrolSyncService>>());

        var sut = CreateSut(syncService);

        // Act
        await sut.Handle(new RegJalanBatalCmd(reg.RegId, "U1", "batal booking", "127.0.0.1", "test"),
            CancellationToken.None);

        // Assert
        antrolService.Verify(x => x.BatalPasienAsync(
            It.Is<AntrolBatalPasienRequest>(r => r.GenerateId == booking.BookingId && r.Keterangan == "batal booking"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenNonRajalVoided_DoesNotCallBatalPasien()
    {
        // Arrange
        var regDate = new DateOnly(2025, 11, 1);
        var reg = CreateReg(regDate, JenisRegEnum.Darurat);
        SetupBasicVoidMocks(reg, Enumerable.Empty<BookingView>());

        var antrolService = new Mock<IAntrolJetliService>();
        var syncService = new RajalAntrolSyncService(
            antrolService.Object,
            Mock.Of<IGetGrupJaminanJetliService>(),
            Mock.Of<ILogger<RajalAntrolSyncService>>());

        var sut = CreateSut(syncService);

        // Act
        await sut.Handle(new RegJalanBatalCmd(reg.RegId, "U1", "batal igd", "127.0.0.1", "test"),
            CancellationToken.None);

        // Assert
        _regRepo.Verify(x => x.SaveChanges(It.IsAny<RegModel>()), Times.Once);
        antrolService.Verify(x => x.BatalPasienAsync(It.IsAny<AntrolBatalPasienRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenAntrolFails_DoesNotFailVoiding()
    {
        // Arrange
        var regDate = new DateOnly(2025, 11, 1);
        var reg = CreateReg(regDate);
        SetupBasicVoidMocks(reg, Enumerable.Empty<BookingView>());

        var antrolService = new Mock<IAntrolJetliService>();
        antrolService
            .Setup(x => x.BatalPasienAsync(It.IsAny<AntrolBatalPasienRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Jetli timeout"));
        var syncService = new RajalAntrolSyncService(
            antrolService.Object,
            Mock.Of<IGetGrupJaminanJetliService>(),
            Mock.Of<ILogger<RajalAntrolSyncService>>());

        var sut = CreateSut(syncService);

        // Act
        var act = async () => await sut.Handle(
            new RegJalanBatalCmd(reg.RegId, "U1", "batal", "127.0.0.1", "test"),
            CancellationToken.None);

        // Assert
        await act.Should().NotThrowAsync();
        _regRepo.Verify(x => x.SaveChanges(It.IsAny<RegModel>()), Times.Once);
        _auditRepo.Verify(x => x.SaveChanges(It.IsAny<AuditLog>()), Times.Once);
        antrolService.Verify(x => x.BatalPasienAsync(It.IsAny<AntrolBatalPasienRequest>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    private RegJalanBatalHandler CreateSut(IRajalAntrolSyncService? rajalAntrolSyncService = null)
    {
        return new RegJalanBatalHandler(
            _regRepo.Object,
            _regAktifRepo.Object,
            _antrianRepo.Object,
            _tdkRepo.Object,
            _billingRepo.Object,
            _antrianMapRepo.Object,
            _trackerRepo.Object,
            _jurnalRepo.Object,
            _dashboard.Object,
            _bookingRepo.Object,
            _auditRepo.Object,
            _queueAdapter.Object,
            TestTglJamProvider.Instance,
            _EmrAntrianOutboundQueueRepo.Object,
            _igdVisitRepo.Object,
            clinicQueueRefreshPublisher: _clinicQueueRefreshPublisher.Object,
            rajalAntrolSyncService: rajalAntrolSyncService);
    }

    private void SetupBasicVoidMocks(RegModel reg, IEnumerable<BookingView> bookings)
    {
        _regRepo.Setup(x => x.LoadEntity(It.IsAny<IRegKey>())).Returns(MayBe.From(reg));
        _bookingRepo.Setup(x => x.ListDataTglBerobat(It.IsAny<Periode>())).Returns(bookings);
        _tdkRepo.Setup(x => x.ListData(It.IsAny<IRegKey>())).Returns(Enumerable.Empty<TindakanView>());
        _billingRepo.Setup(x => x.ListData(It.IsAny<IRegKey>())).Returns(Enumerable.Empty<TrsBillView>());
        _antrianRepo.Setup(x => x.ListData(It.IsAny<DateTime>())).Returns(Enumerable.Empty<AntrianView>());
        _antrianMapRepo.Setup(x => x.ListData(It.IsAny<ILayananKey>(), It.IsAny<IPpaKey>(), reg.RegDate))
            .Returns(Enumerable.Empty<AntrianMapHdrView>());
    }

    private static RegModel CreateReg(DateOnly regDate, JenisRegEnum jenisReg = JenisRegEnum.RegJalan)
    {
        return new RegModel(
            "RG00000001",
            regDate,
            new AuditInfoType("tester", regDate.ToDateTime(TimeOnly.MinValue)),
            AuditInfoType.Default,
            AuditInfoType.Default,
            AuditInfoType.Default,
            jenisReg,
            PasienModel.Default.ToReff(),
            TipeJaminanType.Default.ToReff(),
            PolisModel.Default.ToReff(),
            KelasType.Default.ToReff(),
            CaraMasukDkType.Default,
            RujukanType.Default.ToReff(),
            (PpaType.Default with { PpaId = "DR01", PpaName = "dr. Budi" }).ToReff(),
            (LayananType.Default with { LayananId = "LAY01", LayananName = "Poli Umum" }).ToReff(),
            KarcisType.Default.ToReff(),
            RegEligibilityType.Default,
            []);
    }

    private static BookingModel CreateBooking(DateOnly tglBerobat)
    {
        var person = new PersonInfoType("A", new DateOnly(2000, 1, 2), "P",
            AlamatType.Default, ContactType.Default, IdentitasType.Default);
        var jadwal = JadwalPraktekType.Default with { Hari = tglBerobat.DayOfWeek };
        return BookingModel.CreateLocal(person, tglBerobat, jadwal, "-");
    }
}
