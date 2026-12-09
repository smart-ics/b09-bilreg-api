using Bilreg.Application.AccountingContext.JurnalFeature;
using Bilreg.Application.AccountingContext.JurnalFeature.JkAgg;
using Bilreg.Application.AdmisiContext.AntrianFeature;
using Bilreg.Application.AdmisiContext.BookingFeature;
using Bilreg.Application.AdmisiContext.EmrAntrianOutboundFeature;
using Bilreg.Application.AdmisiContext.JadwalPraktekFeature;
using Bilreg.Application.AdmisiContext.JaminanFeature;
using Bilreg.Application.AdmisiContext.JaminanFeature.JaminanAgg;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.AdmisiContext.PpaFeature;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.AdmisiContext.RegFeature.UseCases;
using Bilreg.Application.AdmisiContext.RemoteCetakFeature;
using Bilreg.Application.AdmisiContext.RujukanFeature;
using Bilreg.Application.ChargeContext.TarifFeature;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.PasienContext.PasienFeature;
using Bilreg.Application.PaymentContext.TrsBillingFeature;
using Bilreg.Application.Shared.Helpers;
using Bilreg.Domain.AccountingContext.JurnalFeature;
using Bilreg.Domain.AccountingContext.UnitFeature;
using Bilreg.Domain.AdmisiContext.AntrianFeature;
using Bilreg.Domain.AdmisiContext.BookingFeature;
using Bilreg.Domain.AdmisiContext.EmrAntrianOutboundFeature;
using Bilreg.Domain.AdmisiContext.JadwalPraktekFeature;
using Bilreg.Domain.AdmisiContext.JaminanFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.AdmisiContext.RemotCetakFeature;
using Bilreg.Domain.AdmisiContext.RujukanFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Bilreg.Domain.PasienContext.DemografiFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.PasienContext.StatusSosialFeature;
using Bilreg.Domain.PaymentContext.TrsBillFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Test.Shared;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.AdmisiContext.RegFeature;

public class RegJalanCreateHandlerTest
{
    private readonly Mock<IPasienRepo> _pasienRepo = new();
    private readonly Mock<ITipeJaminanRepo> _tipeJaminanRepo = new();
    private readonly Mock<IPolisRepo> _polisRepo = new();
    private readonly Mock<ICaraMasukDkRepo> _caraMasukDkRepo = new();
    private readonly Mock<IRujukanRepo> _rujukanRepo = new();
    private readonly Mock<ILayananRepo> _layananRepo = new();
    private readonly Mock<IPpaRepo> _ppaRepo = new();
    private readonly Mock<IKarcisRepo> _karcisRepo = new();
    private readonly Mock<IRegFactory> _regFactory = new();
    private readonly Mock<IRegRepo> _regRepo = new();
    private readonly Mock<IRegAktifRepo> _regAktifRepo = new();
    private readonly Mock<IPasienTrackerRepo> _trackerRepo = new();
    private readonly Mock<IAntrianFactory> _antrianFactory = new();
    private readonly Mock<IAntrianRepo> _antrianRepo = new();
    private readonly Mock<IJadwalPraktekRepo> _jadwalPraktekRepo = new();
    private readonly Mock<IAntrianMapRepo> _antrianMapRepo = new();
    private readonly Mock<IJaminanRepo> _jaminanRepo = new();
    private readonly Mock<INilaiTarifRepo> _nilaiTarifRepo = new();
    private readonly Mock<ITindakanRepo> _tindakanRepo = new();
    private readonly Mock<IKomponenRepo> _komponenRepo = new();
    private readonly Mock<ITarifRepo> _tarifRepo = new();
    private readonly Mock<ITrsBillingRepo> _trsBillingRepo = new();
    private readonly Mock<IAddBillAppService> _addBillAppService = new();
    private readonly Mock<IMapJaminanJkRepo> _mapJaminanJkRepo = new();
    private readonly Mock<IJurnalRepo> _jurnalRepo = new();
    private readonly Mock<IRemoteCetakRepo> _remoteCetakRepo = new();
    private readonly Mock<IGetAppSettingService> _getAppSettingSvc = new();
    private readonly Mock<IEmrAntrianOutboundQueueRepo> _emrQueueRepo = new();
    private readonly Mock<IQueueNumberCompatibilityAdapter> _queueNumberAdapter = new();
    private readonly Mock<IJadwalPraktekFeatureResolver> _featureResolver = new();
    private readonly Mock<IAdmissionServicePointResolver> _admissionServicePointResolver = new();
    private readonly Mock<IAdmisiEventPublisher> _publisher = new();
    private readonly Mock<IBookingRepo> _bookingRepo = new();
    private readonly Mock<IClinicQueueRefreshPublisher> _clinicQueueRefreshPublisher = new();

    private readonly RegJalanCreateHandler _sut;

    public RegJalanCreateHandlerTest()
    {
        var emrEnqueue = new EmrAntrianOutboundEnqueueService(_emrQueueRepo.Object);
        _sut = new RegJalanCreateHandler(
            _pasienRepo.Object,
            _tipeJaminanRepo.Object,
            _polisRepo.Object,
            _caraMasukDkRepo.Object,
            _rujukanRepo.Object,
            _layananRepo.Object,
            _ppaRepo.Object,
            _karcisRepo.Object,
            _regFactory.Object,
            _regRepo.Object,
            _regAktifRepo.Object,
            _trackerRepo.Object,
            _antrianFactory.Object,
            _antrianRepo.Object,
            _jadwalPraktekRepo.Object,
            _antrianMapRepo.Object,
            _jaminanRepo.Object,
            _nilaiTarifRepo.Object,
            _tindakanRepo.Object,
            _komponenRepo.Object,
            _tarifRepo.Object,
            _trsBillingRepo.Object,
            _addBillAppService.Object,
            _mapJaminanJkRepo.Object,
            _jurnalRepo.Object,
            _remoteCetakRepo.Object,
            _getAppSettingSvc.Object,
            emrEnqueue,
            _queueNumberAdapter.Object,
            _featureResolver.Object,
            TestTglJamProvider.Instance,
            _admissionServicePointResolver.Object,
            _publisher.Object,
            _bookingRepo.Object,
            clinicQueueRefreshPublisher: _clinicQueueRefreshPublisher.Object);
    }

    [Fact]
    public async Task Handle_WhenWalkInRegistrationSuccess_ThenPublishesRajalCreatedEvent()
    {
        // Arrange
        var cmd = CreateCommand();
        SetupSuccessfulWalkIn(cmd, "RG00000001");

        // Act
        var result = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.RegId.Should().Be("RG00000001");
        result.NoAntrian.Should().Be(1);
        _publisher.Verify(x => x.PublishRajalCreatedAsync("RG00000001", It.IsAny<CancellationToken>()), Times.Once);
        _clinicQueueRefreshPublisher.Verify(x => x.PublishRefreshHint("LAY01", "DR01", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenWalkInRegistrationSuccess_ThenEnqueuesEmrPayloadWithEmptyBookingId()
    {
        // Arrange
        var cmd = CreateCommand();
        SetupSuccessfulWalkIn(cmd, "RG00000001");
        EmrAntrianOutboundQueueModel? capturedQueue = null;
        _emrQueueRepo.Setup(x => x.SaveChanges(It.IsAny<EmrAntrianOutboundQueueModel>()))
            .Callback<EmrAntrianOutboundQueueModel>(q => capturedQueue = q);

        // Act
        await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        _emrQueueRepo.Verify(x => x.SaveChanges(It.IsAny<EmrAntrianOutboundQueueModel>()), Times.Once);
        capturedQueue.Should().NotBeNull();
        var payload = System.Text.Json.JsonSerializer.Deserialize<AddAntrianEmrByRegCommand>(
            capturedQueue!.PayloadJson,
            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        payload.Should().NotBeNull();
        payload!.RegId.Should().Be("RG00000001");
        payload.BookingId.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_WhenExceptionOccursBeforeTransactionCommit_ThenEventIsNotPublished()
    {
        // Arrange: pasien repo throws exception before registration persistence/commit
        var cmd = CreateCommand();
        _pasienRepo.Setup(x => x.LoadEntity(It.IsAny<IPasienKey>()))
            .Throws(new KeyNotFoundException("Pasien not found"));

        // Act
        var act = async () => await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>();
        _publisher.Verify(x => x.PublishRajalCreatedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenRepoThrowsDuringCommit_ThenEventIsNotPublished()
    {
        // Arrange: setup successful walk in but regRepo throws on SaveChanges inside transaction
        var cmd = CreateCommand();
        SetupSuccessfulWalkIn(cmd, "RG00000001");
        _regRepo.Setup(x => x.SaveChanges(It.IsAny<RegModel>()))
            .Throws(new InvalidOperationException("DB error"));

        // Act
        var act = async () => await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
        _publisher.Verify(x => x.PublishRajalCreatedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenRabbitMqBrokerFails_ThenRegistrationStillSucceedsWithoutThrowing()
    {
        // Arrange
        var cmd = CreateCommand();
        SetupSuccessfulWalkIn(cmd, "RG00000001");

        var failingBus = new Mock<MassTransit.IBus>();
        failingBus.Setup(x => x.Publish(It.IsAny<MyHospital.MsgContract.Billing.AdmisiEvents.RegRajalCreatedNotifEvent>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("RabbitMQ broker connection refused"));
        var mockLogger = new Mock<Microsoft.Extensions.Logging.ILogger<Bilreg.Infrastructure.AdmisiContext.RegFeature.AdmisiEventPublisher>>();
        var realPublisher = new Bilreg.Infrastructure.AdmisiContext.RegFeature.AdmisiEventPublisher(failingBus.Object, mockLogger.Object);

        var emrEnqueue = new EmrAntrianOutboundEnqueueService(_emrQueueRepo.Object);
        var sutWithResilientPublisher = new RegJalanCreateHandler(
            _pasienRepo.Object, _tipeJaminanRepo.Object, _polisRepo.Object, _caraMasukDkRepo.Object,
            _rujukanRepo.Object, _layananRepo.Object, _ppaRepo.Object, _karcisRepo.Object,
            _regFactory.Object, _regRepo.Object, _regAktifRepo.Object, _trackerRepo.Object,
            _antrianFactory.Object, _antrianRepo.Object, _jadwalPraktekRepo.Object, _antrianMapRepo.Object,
            _jaminanRepo.Object, _nilaiTarifRepo.Object, _tindakanRepo.Object, _komponenRepo.Object,
            _tarifRepo.Object, _trsBillingRepo.Object, _addBillAppService.Object, _mapJaminanJkRepo.Object,
            _jurnalRepo.Object, _remoteCetakRepo.Object, _getAppSettingSvc.Object, emrEnqueue,
            _queueNumberAdapter.Object, _featureResolver.Object, TestTglJamProvider.Instance,
            _admissionServicePointResolver.Object, realPublisher, _bookingRepo.Object);

        // Act
        var result = await sutWithResilientPublisher.Handle(cmd, CancellationToken.None);

        // Assert: Registration succeeds, RegId returned, broker error isolated and logged
        result.Should().NotBeNull();
        result.RegId.Should().Be("RG00000001");
        failingBus.Verify(x => x.Publish(It.IsAny<MyHospital.MsgContract.Billing.AdmisiEvents.RegRajalCreatedNotifEvent>(), It.IsAny<CancellationToken>()), Times.Once);
        mockLogger.Verify(x => x.Log(
            Microsoft.Extensions.Logging.LogLevel.Error,
            It.IsAny<Microsoft.Extensions.Logging.EventId>(),
            It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenWalkInRegistration_EnqueuesEmrPayloadWithRuangPrefix()
    {
        // Arrange
        var cmd = CreateCommand();
        SetupSuccessfulWalkIn(cmd, "RG00000001");

        var tglBerobat = DateOnly.FromDateTime(TestTglJamProvider.Instance.Now);
        var ruang = new RuangType("R01", "Ruang Kebidanan", "OB");
        var jadwal = JadwalPraktekType.Default with
        {
            JadwalPraktekId = "J01",
            Hari = tglBerobat.DayOfWeek,
            JamMulai = new TimeOnly(8, 0),
            Ruang = ruang
        };
        _jadwalPraktekRepo.Setup(x => x.ListData(It.IsAny<IPpaKey>())).Returns([jadwal]);

        EmrAntrianOutboundQueueModel? savedQueue = null;
        _emrQueueRepo.Setup(x => x.SaveChanges(It.IsAny<EmrAntrianOutboundQueueModel>()))
            .Callback<EmrAntrianOutboundQueueModel>(q => savedQueue = q);

        // Act
        var result = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.RegId.Should().Be("RG00000001");
        savedQueue.Should().NotBeNull();
        savedQueue!.SourceId.Should().Be("RG00000001");
        savedQueue.MessageType.Should().Be(EmrAntrianOutboundQueueModel.MessageTypeAddReg);

        var payload = EmrAntrianOutboundPayloadBuilder.DeserializeReg(savedQueue.PayloadJson);
        payload.PrefixAntrian.Should().Be("OB");
    }

    [Fact]
    public async Task Handle_WhenSessionAlreadyHasEntryNo1_ForwardsOccupiedNumbersToReserveForRegistration()
    {
        // Arrange
        var cmd = CreateCommand();
        SetupSuccessfulWalkIn(cmd, "RG00000001");

        var tglBerobat = DateOnly.FromDateTime(TestTglJamProvider.Instance.Now);
        var jadwal = JadwalPraktekType.Default with
        {
            JadwalPraktekId = "J01",
            Dokter = new PpaReff("D01", "Dr"),
            Layanan = new LayananReff("L01", "Poli"),
            Hari = tglBerobat.DayOfWeek,
            JamMulai = new TimeOnly(8, 0),
            JamSelesai = new TimeOnly(12, 0)
        };
        _jadwalPraktekRepo.Setup(x => x.ListData(It.IsAny<IPpaKey>())).Returns([jadwal]);

        var dokter = PpaType.Default with { PpaId = cmd.DokterId };
        var seqTag = AntrianModel.GenSequenceTag(tglBerobat, jadwal.JamMulai, dokter);
        var existingEntry = AntrianEntryModel.Create(
            1, new PersonType("HiDok Px", new DateOnly(1990, 1, 1)),
            PasienTrackerModel.Default, "BK-HIDOK", "BOK", TestTglJamProvider.Instance.Now);
        var antrianWithSlot1 = new AntrianModel(
            "AN01", tglBerobat, new TimeOnly(8, 0), new TimeOnly(12, 0),
            seqTag, "desc", new ServicePointType("SP1", "desc"), [existingEntry], null!);
        _antrianRepo.Setup(x => x.ListData(tglBerobat)).Returns([
            new AntrianHeaderView("AN01", "desc", tglBerobat, new TimeOnly(8, 0), seqTag)
        ]);
        _antrianRepo.Setup(x => x.LoadEntity(It.IsAny<IAntrianKey>())).Returns(MayBe.From(antrianWithSlot1));

        var mapDetil2 = AntrianMapDetilModel.Default with { NoUrut = 2 };
        var reserved2 = ReservedQueueNumber.FromMap(AntrianMapModel.Default, mapDetil2);
        IReadOnlyCollection<int>? capturedOccupied = null;
        _queueNumberAdapter
            .Setup(x => x.ReserveForRegistration(
                It.IsAny<JadwalPraktekType>(), tglBerobat, It.IsAny<RegModel>(), It.IsAny<IReadOnlyCollection<int>?>()))
            .Callback<JadwalPraktekType, DateOnly, RegModel, IReadOnlyCollection<int>?>((_, _, _, occ) => capturedOccupied = occ)
            .Returns(Result<ReservedQueueNumber>.Success(reserved2));

        // Act
        var result = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        capturedOccupied.Should().NotBeNull();
        capturedOccupied.Should().Contain(1);
    }

    [Theory]
    [InlineData(" A ", "A")]
    [InlineData("POLIKLINIK", "PO")]
    [InlineData("  ", "")]
    [InlineData(null, "")]
    public async Task Handle_WhenWalkInRegistrationWithVariousRuangPrefixes_NormalizesDefensively(string? rawPrefix, string expectedPrefix)
    {
        // Arrange
        var cmd = CreateCommand();
        SetupSuccessfulWalkIn(cmd, "RG00000001");

        var tglBerobat = DateOnly.FromDateTime(TestTglJamProvider.Instance.Now);
        var ruang = new RuangType("R01", "Ruang Test", rawPrefix!);
        var jadwal = JadwalPraktekType.Default with
        {
            JadwalPraktekId = "J01",
            Hari = tglBerobat.DayOfWeek,
            JamMulai = new TimeOnly(8, 0),
            Ruang = ruang
        };
        _jadwalPraktekRepo.Setup(x => x.ListData(It.IsAny<IPpaKey>())).Returns([jadwal]);

        EmrAntrianOutboundQueueModel? savedQueue = null;
        _emrQueueRepo.Setup(x => x.SaveChanges(It.IsAny<EmrAntrianOutboundQueueModel>()))
            .Callback<EmrAntrianOutboundQueueModel>(q => savedQueue = q);

        // Act
        await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        savedQueue.Should().NotBeNull();
        var payload = EmrAntrianOutboundPayloadBuilder.DeserializeReg(savedQueue!.PayloadJson);
        payload.PrefixAntrian.Should().Be(expectedPrefix);
    }

    [Fact]
    public async Task Handle_WhenPatientHasActiveBookingOnSameSession_ThrowsArgumentException()
    {
        // Arrange
        var cmd = CreateCommand();
        SetupSuccessfulWalkIn(cmd, "RG00000001");

        var tglBerobat = DateOnly.FromDateTime(TestTglJamProvider.Instance.Now);
        var jadwal = JadwalPraktekType.Default with
        {
            JadwalPraktekId = "J01",
            Dokter = new PpaReff(cmd.DokterId, "dr. Budi"),
            Layanan = new LayananReff(cmd.LayananId, "Poli Umum"),
            Hari = tglBerobat.DayOfWeek,
            JamMulai = new TimeOnly(8, 0),
            JamSelesai = new TimeOnly(12, 0)
        };
        _jadwalPraktekRepo.Setup(x => x.ListData(It.IsAny<IPpaKey>())).Returns([jadwal]);

        var activeBooking = new BookingView(
            "BK-20261125-001",
            TestTglJamProvider.Instance.Now,
            new PersonInfoType("BUDI", new DateOnly(1990, 1, 1), "L", AlamatType.Default, ContactType.Default, IdentitasType.Default),
            new RegReff("-", cmd.PasienId, "BUDI"),
            tglBerobat,
            new TimeOnly(8, 0),
            new LayananReff(cmd.LayananId, "Poli Umum"),
            new PpaReff(cmd.DokterId, "dr. Budi"),
            3);
        _bookingRepo.Setup(x => x.ListDataTglBerobat(It.IsAny<Periode>())).Returns([activeBooking]);

        // Act
        var act = async () => await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        var ex = await act.Should().ThrowAsync<ArgumentException>();
        ex.Which.Message.Should().Contain("BK-20261125-001");
        ex.Which.Message.Should().Contain("Poli Umum");
        ex.Which.Message.Should().Contain("dr. Budi");
        ex.Which.Message.Should().Contain("08:00");
        _queueNumberAdapter.Verify(
            x => x.ReserveForRegistration(It.IsAny<JadwalPraktekType>(), It.IsAny<DateOnly>(), It.IsAny<RegModel>(), It.IsAny<IReadOnlyCollection<int>?>()),
            Times.Never);
        _regRepo.Verify(x => x.SaveChanges(It.IsAny<RegModel>()), Times.Never);
    }

    [Theory]
    [InlineData("-", "DR01", "LAY01", 10, 0)] // different jam praktek
    [InlineData("-", "DR01", "LAY02", 8, 0)]  // different poli/layanan
    [InlineData("-", "DR02", "LAY01", 8, 0)]  // different dokter
    [InlineData("RG99999999", "DR01", "LAY01", 8, 0)] // already registered booking
    public async Task Handle_WhenExistingBookingDiffersInSessionOrAlreadyRegistered_AllowsWalkIn(
        string bookingRegId,
        string bookingDokterId,
        string bookingLayananId,
        int bookingHour,
        int bookingMinute)
    {
        // Arrange
        var cmd = CreateCommand();
        SetupSuccessfulWalkIn(cmd, "RG00000001");

        var tglBerobat = DateOnly.FromDateTime(TestTglJamProvider.Instance.Now);
        var jadwal = JadwalPraktekType.Default with
        {
            JadwalPraktekId = "J01",
            Dokter = new PpaReff(cmd.DokterId, "dr. Budi"),
            Layanan = new LayananReff(cmd.LayananId, "Poli Umum"),
            Hari = tglBerobat.DayOfWeek,
            JamMulai = new TimeOnly(8, 0),
            JamSelesai = new TimeOnly(12, 0)
        };
        _jadwalPraktekRepo.Setup(x => x.ListData(It.IsAny<IPpaKey>())).Returns([jadwal]);

        var booking = new BookingView(
            "BK-20261125-002",
            TestTglJamProvider.Instance.Now,
            new PersonInfoType("BUDI", new DateOnly(1990, 1, 1), "L", AlamatType.Default, ContactType.Default, IdentitasType.Default),
            new RegReff(bookingRegId, cmd.PasienId, "BUDI"),
            tglBerobat,
            new TimeOnly(bookingHour, bookingMinute),
            new LayananReff(bookingLayananId, "Poli Lain"),
            new PpaReff(bookingDokterId, "dr. Lain"),
            1);
        _bookingRepo.Setup(x => x.ListDataTglBerobat(It.IsAny<Periode>())).Returns([booking]);

        // Act
        var result = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.RegId.Should().Be("RG00000001");
        _regRepo.Verify(x => x.SaveChanges(It.IsAny<RegModel>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenWalkInRegistrationSuccess_ThenSyncsAntrolWithExpectedContext()
    {
        // Arrange
        var antrolSyncMock = new Mock<IRajalAntrolSyncService>();
        RajalAntrolWalkInContext? capturedContext = null;
        antrolSyncMock
            .Setup(x => x.SyncWalkInRegisteredAsync(It.IsAny<RajalAntrolWalkInContext>(), It.IsAny<CancellationToken>()))
            .Callback<RajalAntrolWalkInContext, CancellationToken>((ctx, _) => capturedContext = ctx)
            .Returns(Task.CompletedTask);

        var sut = CreateHandlerWithAntrolSync(antrolSyncMock.Object);
        var cmd = CreateCommand() with
        {
            JenisKunjungan = 3,
            NoRujukanBpjs = "SKDP-001",
            NoKartuBpjs = "0001234567890"
        };
        SetupSuccessfulWalkIn(cmd, "RG00000001");

        var tglBerobat = DateOnly.FromDateTime(TestTglJamProvider.Instance.Now);
        var jadwal = JadwalPraktekType.Default with
        {
            JadwalPraktekId = "J01",
            Hari = tglBerobat.DayOfWeek,
            JamMulai = new TimeOnly(8, 0),
            Ruang = new RuangType("R01", "Ruang Poli", "A")
        };
        _jadwalPraktekRepo.Setup(x => x.ListData(It.IsAny<IPpaKey>())).Returns([jadwal]);

        // Act
        var result = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.RegId.Should().Be("RG00000001");
        antrolSyncMock.Verify(
            x => x.SyncWalkInRegisteredAsync(It.IsAny<RajalAntrolWalkInContext>(), It.IsAny<CancellationToken>()),
            Times.Once);
        capturedContext.Should().NotBeNull();
        capturedContext!.Reg.RegId.Should().Be("RG00000001");
        capturedContext.Pasien.PasienId.Should().Be(cmd.PasienId);
        capturedContext.Dokter.PpaId.Should().Be(cmd.DokterId);
        capturedContext.JamMulai.Should().Be(new TimeOnly(8, 0));
        capturedContext.NoAntrian.Should().Be(result.QueueLabel);
        capturedContext.OccurredAt.Should().Be(TestTglJamProvider.Instance.Now);
        capturedContext.PesertaJaminanId.Should().Be(cmd.PesertaJaminanId);
        capturedContext.JenisKunjungan.Should().Be(3);
        capturedContext.NoRujukanBpjs.Should().Be("SKDP-001");
        capturedContext.NoKartuBpjs.Should().Be("0001234567890");
    }

    [Fact]
    public async Task Handle_WhenRepoThrowsDuringCommit_ThenAntrolSyncIsNotCalled()
    {
        // Arrange
        var antrolSyncMock = new Mock<IRajalAntrolSyncService>();
        var sut = CreateHandlerWithAntrolSync(antrolSyncMock.Object);
        var cmd = CreateCommand();
        SetupSuccessfulWalkIn(cmd, "RG00000001");
        _regRepo.Setup(x => x.SaveChanges(It.IsAny<RegModel>()))
            .Throws(new InvalidOperationException("DB error"));

        // Act
        var act = async () => await sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
        antrolSyncMock.Verify(
            x => x.SyncWalkInRegisteredAsync(It.IsAny<RajalAntrolWalkInContext>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Constructor_WhenRajalAntrolSyncServiceOmitted_UsesFallbackAndSucceeds()
    {
        // Arrange: construct without passing rajalAntrolSyncService
        var emrEnqueue = new EmrAntrianOutboundEnqueueService(_emrQueueRepo.Object);
        var sutOldCtor = new RegJalanCreateHandler(
            _pasienRepo.Object, _tipeJaminanRepo.Object, _polisRepo.Object, _caraMasukDkRepo.Object,
            _rujukanRepo.Object, _layananRepo.Object, _ppaRepo.Object, _karcisRepo.Object,
            _regFactory.Object, _regRepo.Object, _regAktifRepo.Object, _trackerRepo.Object,
            _antrianFactory.Object, _antrianRepo.Object, _jadwalPraktekRepo.Object, _antrianMapRepo.Object,
            _jaminanRepo.Object, _nilaiTarifRepo.Object, _tindakanRepo.Object, _komponenRepo.Object,
            _tarifRepo.Object, _trsBillingRepo.Object, _addBillAppService.Object, _mapJaminanJkRepo.Object,
            _jurnalRepo.Object, _remoteCetakRepo.Object, _getAppSettingSvc.Object, emrEnqueue,
            _queueNumberAdapter.Object, _featureResolver.Object, TestTglJamProvider.Instance,
            _admissionServicePointResolver.Object, _publisher.Object, _bookingRepo.Object);

        var cmd = CreateCommand();
        SetupSuccessfulWalkIn(cmd, "RG00000001");

        // Act
        var result = await sutOldCtor.Handle(cmd, CancellationToken.None);

        // Assert
        result.RegId.Should().Be("RG00000001");
    }

    [Fact]
    public async Task Handle_WhenAntrolServiceThrows_ThenRegistrationStillSucceedsNonBlocking()
    {
        // Arrange
        var antrolJetliMock = new Mock<IAntrolJetliService>();
        antrolJetliMock
            .Setup(x => x.GetStatusAsync("RG00000001", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Jetli connection refused"));

        var grupJaminanMock = new Mock<IGetGrupJaminanJetliService>();
        grupJaminanMock
            .Setup(x => x.Execute(It.IsAny<GetGrupJaminanJetliRequest>()))
            .Returns(new GetGrupJaminanJetliResponse(TipeJaminanType.BayarSendiri, "NONJKN", "Non JKN"));

        var loggerMock = new Mock<Microsoft.Extensions.Logging.ILogger<RajalAntrolSyncService>>();
        var realSyncService = new RajalAntrolSyncService(
            antrolJetliMock.Object,
            grupJaminanMock.Object,
            loggerMock.Object);

        var sut = CreateHandlerWithAntrolSync(realSyncService);
        var cmd = CreateCommand();
        SetupSuccessfulWalkIn(cmd, "RG00000001");

        // Act
        var result = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.RegId.Should().Be("RG00000001");
        antrolJetliMock.Verify(x => x.GetStatusAsync("RG00000001", It.IsAny<CancellationToken>()), Times.Once);
        loggerMock.Verify(x => x.Log(
            Microsoft.Extensions.Logging.LogLevel.Error,
            It.IsAny<Microsoft.Extensions.Logging.EventId>(),
            It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }

    private RegJalanCreateHandler CreateHandlerWithAntrolSync(IRajalAntrolSyncService antrolSyncService)
    {
        var emrEnqueue = new EmrAntrianOutboundEnqueueService(_emrQueueRepo.Object);
        return new RegJalanCreateHandler(
            _pasienRepo.Object, _tipeJaminanRepo.Object, _polisRepo.Object, _caraMasukDkRepo.Object,
            _rujukanRepo.Object, _layananRepo.Object, _ppaRepo.Object, _karcisRepo.Object,
            _regFactory.Object, _regRepo.Object, _regAktifRepo.Object, _trackerRepo.Object,
            _antrianFactory.Object, _antrianRepo.Object, _jadwalPraktekRepo.Object, _antrianMapRepo.Object,
            _jaminanRepo.Object, _nilaiTarifRepo.Object, _tindakanRepo.Object, _komponenRepo.Object,
            _tarifRepo.Object, _trsBillingRepo.Object, _addBillAppService.Object, _mapJaminanJkRepo.Object,
            _jurnalRepo.Object, _remoteCetakRepo.Object, _getAppSettingSvc.Object, emrEnqueue,
            _queueNumberAdapter.Object, _featureResolver.Object, TestTglJamProvider.Instance,
            _admissionServicePointResolver.Object, _publisher.Object, _bookingRepo.Object,
            clinicQueueRefreshPublisher: _clinicQueueRefreshPublisher.Object,
            rajalAntrolSyncService: antrolSyncService);
    }

    private static RegJalanWalkInCommand CreateCommand() =>
        new("P01", "USER1", "TJ01", "CM01", "RUJ01", "DR01", "LAY01", "08:00", "KC01", "PJ01");

    private void SetupSuccessfulWalkIn(RegJalanWalkInCommand cmd, string regId)
    {
        var person = new PersonInfoType("BUDI", new DateOnly(1990, 1, 1), "L",
            AlamatType.Default, ContactType.Default, IdentitasType.Default);
        var ktp = new KtpType("3201010101900001", AlamatType.Default, "01", "01", KelurahanType.Default);
        var pasien = new PasienModel(cmd.PasienId, person, "Budi", "Jakarta", GolDarahType.Default, "-",
            ktp, KelurahanType.Default, IdentitasType.Default, [],
            PasienKeluargaType.Default, AgamaType.Default, SukuType.Default,
            StatusKawinDkType.Default, PendidikanDkType.Default, PekerjaanDkType.Default,
            DateTime.Now, true);
        _pasienRepo.Setup(x => x.LoadEntity(It.IsAny<IPasienKey>())).Returns(MayBe.From(pasien));
        _regAktifRepo.Setup(x => x.IsPasienAktif(It.IsAny<IPasienKey>())).Returns(false);
        _regRepo.Setup(x => x.IsPasienAktifReg(It.IsAny<IPasienKey>())).Returns(false);

        var tipeJaminan = TipeJaminanType.BayarSendiri;
        _tipeJaminanRepo.Setup(x => x.LoadEntity(It.IsAny<ITipeJaminanKey>())).Returns(MayBe.From(tipeJaminan));
        _jaminanRepo.Setup(x => x.LoadEntity(It.IsAny<IJaminanKey>())).Returns(MayBe.From(JaminanType.Default));

        var caraMasuk = CaraMasukDkType.DatangSendiri;
        _caraMasukDkRepo.Setup(x => x.LoadEntity(It.IsAny<ICaraMasukDkKey>())).Returns(MayBe.From(caraMasuk));

        var layanan = LayananType.Default with { LayananId = cmd.LayananId, LayananName = "Poli Umum" };
        _layananRepo.Setup(x => x.LoadEntity(It.IsAny<ILayananKey>())).Returns(MayBe.From(layanan));

        var dokter = new PpaType(cmd.DokterId, "dr. Budi", "Dokter Umum", SmfType.Default, GroupSpesialisType.Default, [], [], []);
        _ppaRepo.Setup(x => x.LoadEntity(It.IsAny<IPpaKey>())).Returns(MayBe.From(dokter));

        var karcis = KarcisType.Default with { KarcisId = cmd.KarcisId, KarcisName = "Karcis Umum" };
        _karcisRepo.Setup(x => x.LoadEntity(It.IsAny<IKarcisKey>())).Returns(MayBe.From(karcis));

        var tglBerobat = DateOnly.FromDateTime(TestTglJamProvider.Instance.Now);
        var reg = new RegModel(
            regId,
            tglBerobat,
            new AuditInfoType(cmd.UserId, TestTglJamProvider.Instance.Now),
            AuditInfoType.Default,
            AuditInfoType.Default,
            AuditInfoType.Default,
            JenisRegEnum.RegJalan,
            pasien.ToReff(),
            tipeJaminan.ToReff(),
            PolisModel.Default.ToReff(),
            KelasType.Default.ToReff(),
            caraMasuk,
            RujukanType.Default.ToReff(),
            dokter.ToReff(),
            layanan.ToReff(),
            karcis.ToReff(),
            RegEligibilityType.Default,
            []);
        _regFactory.Setup(x => x.CreateRegRajal(
            It.IsAny<PasienModel>(), It.IsAny<AuditInfoType>(), It.IsAny<TipeJaminanType>(),
            It.IsAny<PolisModel>(), It.IsAny<CaraMasukDkType>(), It.IsAny<RujukanType>(),
            It.IsAny<PpaType>(), It.IsAny<LayananType>(), It.IsAny<KarcisType>(), It.IsAny<string>()))
            .Returns(reg);

        _featureResolver.Setup(x => x.UseResolver).Returns(false);
        _jadwalPraktekRepo.Setup(x => x.ListData(It.IsAny<IPpaKey>())).Returns([]);
        var antrian = new AntrianModel("AN01", tglBerobat, new TimeOnly(8, 0), new TimeOnly(12, 0),
            "TAG1", "desc", new ServicePointType("TAG1", "desc"), [], null!);
        _antrianRepo.Setup(x => x.ListData(It.IsAny<DateOnly>())).Returns([]);
        _antrianFactory.Setup(x => x.Create(It.IsAny<DateOnly>(), It.IsAny<JadwalPraktekType>())).Returns(antrian);

        var map = AntrianMapModel.Default;
        var mapDetil = AntrianMapDetilModel.Default with { NoUrut = 1 };
        var reserved = ReservedQueueNumber.FromMap(map, mapDetil);
        _queueNumberAdapter.Setup(x => x.ReserveForRegistration(It.IsAny<JadwalPraktekType>(), It.IsAny<DateOnly>(), It.IsAny<RegModel>(), It.IsAny<IReadOnlyCollection<int>?>()))
            .Returns(Result<ReservedQueueNumber>.Success(reserved));

        var tracker = PasienTrackerModel.Create(reg, TestTglJamProvider.Instance.Now);
        var entry = AntrianEntryModel.Create(1, pasien.Person, tracker, reg.RegId, "REG", TestTglJamProvider.Instance.Now);
        _queueNumberAdapter.Setup(x => x.ProjectIntoQueueSession(It.IsAny<AntrianModel>(), It.IsAny<ReservedQueueNumber>(), It.IsAny<PasienTrackerModel>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTime>()))
            .Returns(entry);

        _addBillAppService.Setup(x => x.FromReg(It.IsAny<RegModel>(), It.IsAny<KarcisType>(), It.IsAny<JaminanType>(), It.IsAny<PpaType>(), It.IsAny<IEnumerable<KomponenType>>(), It.IsAny<DateTime>()))
            .Returns(TrsBillType.Default with { Reg = reg.ToReff() });
        _addBillAppService.Setup(x => x.FromTindakan(It.IsAny<TindakanModel>(), It.IsAny<RegModel>(), It.IsAny<TarifType>(), It.IsAny<JaminanType>(), It.IsAny<IEnumerable<KomponenType>>(), It.IsAny<DateTime>()))
            .Returns(TrsBillType.Default with { Reg = reg.ToReff() });

        _getAppSettingSvc.Setup(x => x.Execute())
            .Returns(new AppSetting(new RemoteCetakSetting("OFF")));

        _publisher.Setup(x => x.PublishRajalCreatedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _bookingRepo.Setup(x => x.ListDataTglBerobat(It.IsAny<Periode>())).Returns([]);
    }
}
