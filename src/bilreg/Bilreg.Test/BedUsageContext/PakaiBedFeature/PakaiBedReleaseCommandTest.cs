using Bilreg.Application.BedUsageContext.BedOperationalFeature;
using Bilreg.Application.BedUsageContext.Integration;
using Bilreg.Application.BedUsageContext.PakaiBedFeature;
using Bilreg.Application.BedUsageContext.WaitingListFeature;
using Bilreg.Application.BedUsageContext.WardFeature;
using Bilreg.Application.ChargeContext.RoomChargeFeature.UseCases;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BedUsageContext.BedOperationalFeature;
using Bilreg.Domain.BedUsageContext.PakaiBedFeature;
using Bilreg.Domain.BedUsageContext.RoomRateFeature;
using Bilreg.Domain.BedUsageContext.WaitingListFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using MediatR;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.BedUsageContext.PakaiBedFeature;

public class PakaiBedReleaseCommandTest
{
    private readonly Mock<IPakaiBedRepo> _pakaiBedRepoMock = new();
    private readonly Mock<IMediator> _mediatorMock = new();
    private readonly Mock<ITglJamProvider> _tglJamProviderMock = new();
    private readonly Mock<IEmr20AntrianRanapGateway> _emr20GatewayMock = new();
    private readonly PakaiBedReleaseCommandHandler _sut;

    public PakaiBedReleaseCommandTest()
    {
        _sut = new PakaiBedReleaseCommandHandler(
            _pakaiBedRepoMock.Object,
            _mediatorMock.Object,
            _tglJamProviderMock.Object,
            emr20Gateway: _emr20GatewayMock.Object);
    }

    private static PakaiBedModel CreateTestBed(string pakaiBedId = "PKB001", decimal tarif = 300000m, string regId = "REG001")
    {
        var masuk = new AuditInfoType("usr_in", new DateTime(2026, 10, 15, 10, 0, 0));
        var periode = new PeriodePakaiBedType(masuk, AuditInfoType.Default);
        var reg = new RegReff(regId, "PAS001", "Pasien A");
        var layanan = new LayananReff("LAY01", "Ranap Mawar");
        var bed = new BedReff("BED01", "Bed 01", true);
        var tipeKamar = new TipeKamarReff("TK01", "Standar", true);
        var kelas = new KelasReff("KL01", "Kelas 1");
        var auditTrail = new AuditTrailType(masuk, AuditInfoType.Default, AuditInfoType.Default);

        return new PakaiBedModel(
            pakaiBedId,
            periode,
            reg,
            layanan,
            bed,
            tipeKamar,
            kelas,
            tarif,
            auditTrail);
    }

    [Fact]
    public async Task Handle_WhenBedFound_ReleasesBedAndDispatchesReconcileCheckoutCmd()
    {
        // Arrange
        var bed = CreateTestBed("PKB001");
        _pakaiBedRepoMock
            .Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB001")))
            .Returns(MayBe.From(bed));

        var checkoutTime = new DateTime(2026, 10, 19, 14, 0, 0);
        var cmd = new PakaiBedReleaseCommand("PKB001", checkoutTime, "nurse_user", "Discharged");

        var reconcileResponse = new RoomChargeReconcileResponse("RC001", 1.0m, 300000m);
        RoomChargeReconcileCheckoutCmd? capturedReconcileCmd = null;

        _mediatorMock
            .Setup(x => x.Send(It.IsAny<RoomChargeReconcileCheckoutCmd>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<RoomChargeReconcileResponse>, CancellationToken>((req, _) => capturedReconcileCmd = (RoomChargeReconcileCheckoutCmd)req)
            .ReturnsAsync(reconcileResponse);

        // Act
        var result = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result.PakaiBedId.Should().Be("PKB001");
        result.TglJamOut.Should().Be(checkoutTime);
        result.ReconcileResult.Should().Be(reconcileResponse);

        // Verify PakaiBed was released and saved
        bed.Periode.Keluar.UserId.Should().Be("nurse_user");
        bed.Periode.Keluar.Timestamp.Should().Be(checkoutTime);
        _pakaiBedRepoMock.Verify(x => x.SaveChanges(bed), Times.Once);

        // Verify RoomChargeReconcileCheckoutCmd was dispatched via mediator
        capturedReconcileCmd.Should().NotBeNull();
        capturedReconcileCmd!.PakaiBedId.Should().Be("PKB001");
        capturedReconcileCmd.CheckOutTime.Should().Be(checkoutTime);
        capturedReconcileCmd.UserId.Should().Be("nurse_user");

        // Verify Emr20AntrianRanapGateway was notified with isGabung=false
        _emr20GatewayMock.Verify(x => x.DischargeRegRanapAsync("REG001", false, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenTglJamOutDefault_UsesTglJamProviderNow()
    {
        // Arrange
        var bed = CreateTestBed("PKB001");
        _pakaiBedRepoMock
            .Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB001")))
            .Returns(MayBe.From(bed));

        var now = new DateTime(2026, 10, 19, 15, 30, 0);
        _tglJamProviderMock.Setup(x => x.Now).Returns(now);

        var cmd = new PakaiBedReleaseCommand("PKB001", default, "nurse_user");

        var reconcileResponse = new RoomChargeReconcileResponse("RC002", 0.5m, 150000m);
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<RoomChargeReconcileCheckoutCmd>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(reconcileResponse);

        // Act
        var result = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.TglJamOut.Should().Be(now);
        bed.Periode.Keluar.Timestamp.Should().Be(now);
        _mediatorMock.Verify(x => x.Send(
            It.Is<RoomChargeReconcileCheckoutCmd>(c => c.CheckOutTime == now),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenBedNotFound_ThrowsKeyNotFoundException()
    {
        // Arrange
        _pakaiBedRepoMock
            .Setup(x => x.LoadEntity(It.IsAny<IPakaiBed>()))
            .Returns(MayBe<PakaiBedModel>.None);

        var cmd = new PakaiBedReleaseCommand("NONEXISTENT", DateTime.UtcNow, "nurse1");

        // Act & Assert
        var act = () => _sut.Handle(cmd, CancellationToken.None);
        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("*NONEXISTENT*");

        _mediatorMock.Verify(x => x.Send(It.IsAny<RoomChargeReconcileCheckoutCmd>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenPakaiBedIdEmpty_ThrowsArgumentException()
    {
        // Arrange
        var cmd = new PakaiBedReleaseCommand("", DateTime.UtcNow, "nurse1");

        // Act & Assert
        var act = () => _sut.Handle(cmd, CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Handle_WhenBatalCheckIn_RevertsWaitingListToWaitingAndVoidsPakaiBed()
    {
        // Arrange
        var bed = CreateTestBed("PKB001");
        _pakaiBedRepoMock
            .Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB001")))
            .Returns(MayBe.From(bed));

        var waitingListRepoMock = new Mock<IWaitingListRepo>();
        var wl = WaitingListModel.Create(
            "REG001",
            new PasienReff("PAS001", "Pasien A", new DateOnly(1990, 1, 1), "L"),
            new KelasReff("KL01", "Kelas 1"),
            new BangsalReff("B01", "Bangsal Mawar"),
            1,
            "usr_in"
        ).Place("BED01", "PKB001", "usr_in");

        waitingListRepoMock.Setup(x => x.ListByRegId("REG001")).Returns(new[] { wl });

        var sut = new PakaiBedReleaseCommandHandler(
            _pakaiBedRepoMock.Object,
            _mediatorMock.Object,
            _tglJamProviderMock.Object,
            waitingListRepoMock.Object);

        var checkoutTime = new DateTime(2026, 10, 19, 14, 0, 0);
        var cmd = new PakaiBedReleaseCommand("PKB001", checkoutTime, "nurse_user", "Batal Check-in: Salah pilih nomor bed");

        _mediatorMock
            .Setup(x => x.Send(It.IsAny<RoomChargeReconcileCheckoutCmd>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RoomChargeReconcileResponse("RC001", 0m, 0m));

        // Act
        var result = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.IsBatalCheckIn.Should().BeTrue();
        result.RevertedWaitingListBangsalId.Should().Be("B01");
        bed.AuditTrail.Voided.UserId.Should().Be("nurse_user");
        waitingListRepoMock.Verify(x => x.SaveChanges(It.Is<WaitingListModel>(m =>
            m.WaitingListStatus == WaitingListStatusEnum.Waiting &&
            m.ArrivalSourceType == ArrivalSourceTypeEnum.Adm &&
            m.PlacedBedId == string.Empty &&
            m.PlacedPakaiBedId == string.Empty
        )), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenBatalCheckIn_AndHasActiveTindakan_ThrowsInvalidOperationException()
    {
        // Arrange
        var bed = CreateTestBed("PKB001");
        _pakaiBedRepoMock
            .Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB001")))
            .Returns(MayBe.From(bed));

        var tindakanRepoMock = new Mock<ITindakanRepo>();
        var activeTindakan = new TindakanJualView(
            "TDK001",
            new DateTime(2026, 10, 16, 10, 0, 0),
            "ORD001",
            new RegReff("REG001", "PAS001", "Pasien A"),
            new LayananReff("LAY01", "Ranap Mawar"),
            "TRF01",
            "Injeksi Ceftriaxone",
            1,
            50000m,
            "TINDAKAN",
            "PKB001");

        tindakanRepoMock
            .Setup(x => x.ListDataTdkJual(It.Is<IRegKey>(r => r.RegId == "REG001")))
            .Returns(new[] { activeTindakan });

        var sut = new PakaiBedReleaseCommandHandler(
            _pakaiBedRepoMock.Object,
            _mediatorMock.Object,
            _tglJamProviderMock.Object,
            tindakanRepo: tindakanRepoMock.Object);

        var checkoutTime = new DateTime(2026, 10, 19, 14, 0, 0);
        var cmd = new PakaiBedReleaseCommand("PKB001", checkoutTime, "nurse_user", "Batal Check-in: Pasien salah bed");

        // Act & Assert
        var act = () => sut.Handle(cmd, CancellationToken.None);
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Batal pemakaian bed tidak diizinkan karena pasien masih memiliki tindakan aktif*");

        _pakaiBedRepoMock.Verify(x => x.SaveChanges(It.IsAny<PakaiBedModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenCheckoutTimeEarlierThanCheckInOnSameDate_NormalizesToCheckInTime()
    {
        // Arrange
        var bed = CreateTestBed("PKB001"); // Check-in: 2026-10-15 10:00:00
        _pakaiBedRepoMock
            .Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB001")))
            .Returns(MayBe.From(bed));

        _mediatorMock
            .Setup(x => x.Send(It.IsAny<RoomChargeReconcileCheckoutCmd>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RoomChargeReconcileResponse(null, 1.0m, 300000m));

        // Checkout time earlier on the same date (e.g. 09:30 vs checkin 10:00)
        var checkoutTime = new DateTime(2026, 10, 15, 9, 30, 0);
        var cmd = new PakaiBedReleaseCommand("PKB001", checkoutTime, "nurse_user", "Izin Dokter");

        // Act
        var result = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        bed.Periode.Keluar.Timestamp.Should().Be(bed.Periode.Masuk.Timestamp);
        _mediatorMock.Verify(x => x.Send(It.Is<RoomChargeReconcileCheckoutCmd>(c =>
            c.CheckOutTime == bed.Periode.Masuk.Timestamp), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenCheckoutDatePriorToCheckInDate_ThrowsInvalidOperationException()
    {
        // Arrange
        var bed = CreateTestBed("PKB001"); // Check-in: 2026-10-15 10:00:00
        _pakaiBedRepoMock
            .Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB001")))
            .Returns(MayBe.From(bed));

        var checkoutTime = new DateTime(2026, 10, 14, 10, 0, 0); // Prior calendar date
        var cmd = new PakaiBedReleaseCommand("PKB001", checkoutTime, "nurse_user", "Izin Dokter");

        // Act & Assert
        var act = () => _sut.Handle(cmd, CancellationToken.None);
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Waktu keluar tidak boleh lebih awal dari waktu masuk*");
    }

    [Fact]
    public async Task Handle_WhenDischarged_SetsBedOperationalToCleaningRequired()
    {
        // Arrange
        var bed = CreateTestBed("PKB001");
        _pakaiBedRepoMock
            .Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB001")))
            .Returns(MayBe.From(bed));

        var bedRepoMock = new Mock<IBedRepo>();
        var bedType = new BedType("BED01", "Bed 01", new KamarReff("KMR01", "Kamar 01"), new BangsalReff("BGS01", "Bangsal 01"), true);
        bedRepoMock.Setup(x => x.LoadEntity(It.Is<IBedKey>(k => k.BedId == "BED01"))).Returns(MayBe.From(bedType));

        var bedOpRepoMock = new Mock<IBedOperationalRepo>();
        bedOpRepoMock.Setup(x => x.LoadEntity(It.IsAny<IBedOperationalKey>())).Returns(MayBe<BedOperationalModel>.None);

        var sut = new PakaiBedReleaseCommandHandler(
            _pakaiBedRepoMock.Object,
            _mediatorMock.Object,
            _tglJamProviderMock.Object,
            bedOperationalRepo: bedOpRepoMock.Object,
            bedRepo: bedRepoMock.Object);

        var checkoutTime = new DateTime(2026, 10, 19, 14, 0, 0);
        var cmd = new PakaiBedReleaseCommand("PKB001", checkoutTime, "nurse_user", "Pasien sembuh");

        // Act
        var result = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.BedId.Should().Be("BED01");
        result.BangsalId.Should().Be("BGS01");
        bedOpRepoMock.Verify(x => x.SaveChanges(It.Is<BedOperationalModel>(m =>
            m.BedId == "BED01" &&
            m.CurrentReadiness == Bilreg.Domain.BedUsageContext.BedOperationalFeature.BedReadinessStatusEnum.CleaningRequired
        )), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenDischarged_SetsBedOperationalWithCheckoutReasonAndDirtySince()
    {
        // Arrange
        var bed = CreateTestBed("PKB002");
        _pakaiBedRepoMock
            .Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB002")))
            .Returns(MayBe.From(bed));

        var bedRepoMock = new Mock<IBedRepo>();
        var bedType = new BedType("BED01", "Bed 01", new KamarReff("KMR01", "Kamar 01"), new BangsalReff("BGS01", "Bangsal 01"), true);
        bedRepoMock.Setup(x => x.LoadEntity(It.Is<IBedKey>(k => k.BedId == "BED01"))).Returns(MayBe.From(bedType));

        var bedOpRepoMock = new Mock<IBedOperationalRepo>();
        bedOpRepoMock.Setup(x => x.LoadEntity(It.IsAny<IBedOperationalKey>())).Returns(MayBe<BedOperationalModel>.None);

        var sut = new PakaiBedReleaseCommandHandler(
            _pakaiBedRepoMock.Object,
            _mediatorMock.Object,
            _tglJamProviderMock.Object,
            bedOperationalRepo: bedOpRepoMock.Object,
            bedRepo: bedRepoMock.Object);

        var checkoutTime = new DateTime(2026, 10, 20, 15, 30, 0, DateTimeKind.Utc);
        var cmd = new PakaiBedReleaseCommand("PKB002", checkoutTime, "nurse_john", "Rujuk ke RS Luar");

        // Act
        var result = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        bedOpRepoMock.Verify(x => x.SaveChanges(It.Is<BedOperationalModel>(m =>
            m.BedId == "BED01" &&
            m.CurrentReadiness == Bilreg.Domain.BedUsageContext.BedOperationalFeature.BedReadinessStatusEnum.CleaningRequired &&
            m.ListReadinessTransaction.Any(t =>
                t.Reason == "Rujuk ke RS Luar" &&
                t.ResponsibleActorId == "nurse_john" &&
                t.OccurredAt == checkoutTime)
        )), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenBatalCheckIn_SetsBedOperationalToCleaningRequired_InsteadOfReady()
    {
        // Arrange
        var bed = CreateTestBed("PKB003");
        _pakaiBedRepoMock
            .Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB003")))
            .Returns(MayBe.From(bed));

        var bedRepoMock = new Mock<IBedRepo>();
        var bedType = new BedType("BED01", "Bed 01", new KamarReff("KMR01", "Kamar 01"), new BangsalReff("BGS01", "Bangsal 01"), true);
        bedRepoMock.Setup(x => x.LoadEntity(It.Is<IBedKey>(k => k.BedId == "BED01"))).Returns(MayBe.From(bedType));

        var bedOpRepoMock = new Mock<IBedOperationalRepo>();
        bedOpRepoMock.Setup(x => x.LoadEntity(It.IsAny<IBedOperationalKey>())).Returns(MayBe<BedOperationalModel>.None);

        var sut = new PakaiBedReleaseCommandHandler(
            _pakaiBedRepoMock.Object,
            _mediatorMock.Object,
            _tglJamProviderMock.Object,
            bedOperationalRepo: bedOpRepoMock.Object,
            bedRepo: bedRepoMock.Object);

        var checkoutTime = new DateTime(2026, 10, 20, 16, 0, 0, DateTimeKind.Utc);
        var cmd = new PakaiBedReleaseCommand("PKB003", checkoutTime, "nurse_john", "Pembersihan Pasca Batal Check-In: Pasien salah kamar");

        // Act
        var result = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.IsBatalCheckIn.Should().BeTrue();
        bedOpRepoMock.Verify(x => x.SaveChanges(It.Is<BedOperationalModel>(m =>
            m.BedId == "BED01" &&
            m.CurrentReadiness == Bilreg.Domain.BedUsageContext.BedOperationalFeature.BedReadinessStatusEnum.CleaningRequired &&
            m.ListReadinessTransaction.Any(t =>
                t.Reason == "Pembersihan Pasca Batal Check-In: Pasien salah kamar" &&
                t.ResponsibleActorId == "nurse_john" &&
                t.SourceFactId == "BATAL-PKB003")
        )), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenBatalCheckIn_WithoutStandardPrefix_AutomaticallyPrependsStandardCleaningPrefix()
    {
        // Arrange
        var bed = CreateTestBed("PKB004");
        _pakaiBedRepoMock
            .Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB004")))
            .Returns(MayBe.From(bed));

        var bedRepoMock = new Mock<IBedRepo>();
        var bedType = new BedType("BED01", "Bed 01", new KamarReff("KMR01", "Kamar 01"), new BangsalReff("BGS01", "Bangsal 01"), true);
        bedRepoMock.Setup(x => x.LoadEntity(It.Is<IBedKey>(k => k.BedId == "BED01"))).Returns(MayBe.From(bedType));

        var bedOpRepoMock = new Mock<IBedOperationalRepo>();
        bedOpRepoMock.Setup(x => x.LoadEntity(It.IsAny<IBedOperationalKey>())).Returns(MayBe<BedOperationalModel>.None);

        var sut = new PakaiBedReleaseCommandHandler(
            _pakaiBedRepoMock.Object,
            _mediatorMock.Object,
            _tglJamProviderMock.Object,
            bedOperationalRepo: bedOpRepoMock.Object,
            bedRepo: bedRepoMock.Object);

        var checkoutTime = new DateTime(2026, 10, 20, 16, 0, 0, DateTimeKind.Utc);
        var cmd = new PakaiBedReleaseCommand("PKB004", checkoutTime, "nurse_john", "Batal check-in: Salah ruangan");

        // Act
        var result = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.IsBatalCheckIn.Should().BeTrue();
        bedOpRepoMock.Verify(x => x.SaveChanges(It.Is<BedOperationalModel>(m =>
            m.BedId == "BED01" &&
            m.CurrentReadiness == Bilreg.Domain.BedUsageContext.BedOperationalFeature.BedReadinessStatusEnum.CleaningRequired &&
            m.ListReadinessTransaction.Any(t =>
                t.Reason == "Pembersihan Pasca Batal Check-In: Batal check-in: Salah ruangan" &&
                t.ResponsibleActorId == "nurse_john" &&
                t.SourceFactId == "BATAL-PKB004")
        )), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenBatalCheckIn_WithVariedBatalReason_SetsBedOperationalToCleaningRequired_WithStandardPrefix()
    {
        // Arrange
        var bed = CreateTestBed("PKB005");
        _pakaiBedRepoMock
            .Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB005")))
            .Returns(MayBe.From(bed));

        var bedRepoMock = new Mock<IBedRepo>();
        var bedType = new BedType("BED01", "Bed 01", new KamarReff("KMR01", "Kamar 01"), new BangsalReff("BGS01", "Bangsal 01"), true);
        bedRepoMock.Setup(x => x.LoadEntity(It.Is<IBedKey>(k => k.BedId == "BED01"))).Returns(MayBe.From(bedType));

        var bedOpRepoMock = new Mock<IBedOperationalRepo>();
        bedOpRepoMock.Setup(x => x.LoadEntity(It.IsAny<IBedOperationalKey>())).Returns(MayBe<BedOperationalModel>.None);

        var sut = new PakaiBedReleaseCommandHandler(
            _pakaiBedRepoMock.Object,
            _mediatorMock.Object,
            _tglJamProviderMock.Object,
            bedOperationalRepo: bedOpRepoMock.Object,
            bedRepo: bedRepoMock.Object);

        var checkoutTime = new DateTime(2026, 10, 20, 16, 30, 0, DateTimeKind.Utc);
        var cmd = new PakaiBedReleaseCommand("PKB005", checkoutTime, "nurse_sarah", "Batal check-in perawat: Pasien menolak rawat");

        // Act
        var result = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.IsBatalCheckIn.Should().BeTrue();
        bedOpRepoMock.Verify(x => x.SaveChanges(It.Is<BedOperationalModel>(m =>
            m.BedId == "BED01" &&
            m.CurrentReadiness == Bilreg.Domain.BedUsageContext.BedOperationalFeature.BedReadinessStatusEnum.CleaningRequired &&
            m.ListReadinessTransaction.Any(t =>
                t.Reason == "Pembersihan Pasca Batal Check-In: Batal check-in perawat: Pasien menolak rawat" &&
                t.ResponsibleActorId == "nurse_sarah" &&
                t.SourceFactId == "BATAL-PKB005")
        )), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenBedReleased_CallsEmr20GatewayDischargeRegRanapAsyncWithIsGabungFalse()
    {
        // Arrange
        var bed = CreateTestBed("PKB-DISCHARGE-01");
        _pakaiBedRepoMock
            .Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB-DISCHARGE-01")))
            .Returns(MayBe.From(bed));

        var checkoutTime = new DateTime(2026, 10, 19, 14, 0, 0);
        var cmd = new PakaiBedReleaseCommand("PKB-DISCHARGE-01", checkoutTime, "nurse_user", "Discharged");

        var reconcileResponse = new RoomChargeReconcileResponse("RC001", 1.0m, 300000m);
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<RoomChargeReconcileCheckoutCmd>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(reconcileResponse);

        // Act
        var result = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        _emr20GatewayMock.Verify(x => x.DischargeRegRanapAsync("REG001", false, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenUserIdEmpty_ThrowsArgumentException()
    {
        // Arrange
        var cmd = new PakaiBedReleaseCommand("PKB001", DateTime.UtcNow, "");

        // Act & Assert
        var act = () => _sut.Handle(cmd, CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Handle_WhenScopeIsBayi_OnlyReleasesBabyAndDoesNotSetBedCleaningOrReconcile()
    {
        // Arrange
        var momBed = CreateTestBed("PKB-MOM", tarif: 300000m, regId: "REG-MOM");
        var babyBed = CreateTestBed("PKB-BABY", tarif: 0m, regId: "REG-BABY");

        _pakaiBedRepoMock
            .Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB-MOM")))
            .Returns(MayBe.From(momBed));
        _pakaiBedRepoMock
            .Setup(x => x.ListData(It.Is<IRegKey>(k => k.RegId == "REG-BABY")))
            .Returns(new List<PakaiBedModel> { babyBed });

        var bedOpRepoMock = new Mock<IBedOperationalRepo>();

        var sut = new PakaiBedReleaseCommandHandler(
            _pakaiBedRepoMock.Object,
            _mediatorMock.Object,
            _tglJamProviderMock.Object,
            bedOperationalRepo: bedOpRepoMock.Object,
            emr20Gateway: _emr20GatewayMock.Object);

        var checkoutTime = new DateTime(2026, 10, 20, 11, 0, 0);
        var cmd = new PakaiBedReleaseCommand(
            "PKB-MOM",
            checkoutTime,
            "nurse_user",
            CheckoutReason: "Baby Discharged",
            DischargeScope: "bayi",
            BabyRegId: "REG-BABY");

        // Act
        var result = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result.IsCleaningTriggered.Should().BeFalse();
        result.ReconcileResult.Should().BeNull();

        // Baby pakaiBed must be released and saved
        _pakaiBedRepoMock.Verify(x => x.SaveChanges(It.Is<PakaiBedModel>(m => m.PakaiBedId == "PKB-BABY" && m.Periode.Keluar.Timestamp != default)), Times.Once);

        // Mother pakaiBed must NOT be released/saved
        _pakaiBedRepoMock.Verify(x => x.SaveChanges(It.Is<PakaiBedModel>(m => m.PakaiBedId == "PKB-MOM")), Times.Never);

        // Bed must NOT be transitioned to CleaningRequired
        bedOpRepoMock.Verify(x => x.SaveChanges(It.IsAny<BedOperationalModel>()), Times.Never);

        // Reconcile checkout command must NOT be triggered
        _mediatorMock.Verify(x => x.Send(It.IsAny<RoomChargeReconcileCheckoutCmd>(), It.IsAny<CancellationToken>()), Times.Never);

        // EMR20 gateway called for baby with isGabung = true
        _emr20GatewayMock.Verify(x => x.DischargeRegRanapAsync("REG-BABY", true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenScopeIsIbu_WithRoomingInBaby_CascadesDischargeAndSetsBedCleaningRequired()
    {
        // Arrange
        var momBed = CreateTestBed("PKB-MOM", tarif: 300000m, regId: "REG-MOM");
        var babyBed = CreateTestBed("PKB-BABY", tarif: 0m, regId: "REG-BABY");

        _pakaiBedRepoMock
            .Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB-MOM")))
            .Returns(MayBe.From(momBed));
        _pakaiBedRepoMock
            .Setup(x => x.GetRoomingInBabyRegIdsAsync("PKB-MOM"))
            .ReturnsAsync(new List<string> { "REG-BABY" });
        _pakaiBedRepoMock
            .Setup(x => x.ListData(It.Is<IRegKey>(k => k.RegId == "REG-BABY")))
            .Returns(new List<PakaiBedModel> { babyBed });

        var bedRepoMock = new Mock<IBedRepo>();
        var bedType = new BedType("BED01", "Bed 01", new KamarReff("KMR01", "Kamar 01"), new BangsalReff("BGS01", "Bangsal 01"), true);
        bedRepoMock.Setup(x => x.LoadEntity(It.Is<IBedKey>(k => k.BedId == "BED01"))).Returns(MayBe.From(bedType));

        var bedOpRepoMock = new Mock<IBedOperationalRepo>();
        bedOpRepoMock.Setup(x => x.LoadEntity(It.IsAny<IBedOperationalKey>())).Returns(MayBe<BedOperationalModel>.None);

        var reconcileResponse = new RoomChargeReconcileResponse("RC-MOM", 2.0m, 600000m);
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<RoomChargeReconcileCheckoutCmd>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(reconcileResponse);

        var sut = new PakaiBedReleaseCommandHandler(
            _pakaiBedRepoMock.Object,
            _mediatorMock.Object,
            _tglJamProviderMock.Object,
            bedOperationalRepo: bedOpRepoMock.Object,
            bedRepo: bedRepoMock.Object,
            emr20Gateway: _emr20GatewayMock.Object);

        var checkoutTime = new DateTime(2026, 10, 20, 11, 0, 0);
        var cmd = new PakaiBedReleaseCommand(
            "PKB-MOM",
            checkoutTime,
            "nurse_user",
            CheckoutReason: "Mother and Baby Discharged",
            DischargeScope: "ibu");

        // Act
        var result = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result.IsCleaningTriggered.Should().BeTrue();
        result.ReconcileResult.Should().Be(reconcileResponse);

        // Mother pakaiBed must be released and saved
        _pakaiBedRepoMock.Verify(x => x.SaveChanges(It.Is<PakaiBedModel>(m => m.PakaiBedId == "PKB-MOM" && m.Periode.Keluar.Timestamp != default)), Times.Once);

        // Associated baby pakaiBed must also be released and saved
        _pakaiBedRepoMock.Verify(x => x.SaveChanges(It.Is<PakaiBedModel>(m => m.PakaiBedId == "PKB-BABY" && m.Periode.Keluar.Timestamp != default)), Times.Once);

        // Bed must be transitioned to CleaningRequired
        bedOpRepoMock.Verify(x => x.SaveChanges(It.Is<BedOperationalModel>(m =>
            m.BedId == "BED01" &&
            m.CurrentReadiness == Bilreg.Domain.BedUsageContext.BedOperationalFeature.BedReadinessStatusEnum.CleaningRequired)), Times.Once);

        // EMR20 gateway called for mother (isGabung = false) and baby (isGabung = true)
        _emr20GatewayMock.Verify(x => x.DischargeRegRanapAsync("REG-MOM", false, It.IsAny<CancellationToken>()), Times.Once);
        _emr20GatewayMock.Verify(x => x.DischargeRegRanapAsync("REG-BABY", true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenDirectBabyPakaiBedIdPassed_WithBayiScope_ReleasesOnlyBabyWithoutCleaning()
    {
        // Arrange
        var babyBed = CreateTestBed("PKB-BABY-DIRECT", tarif: 0m, regId: "REG-BABY-DIRECT");

        _pakaiBedRepoMock
            .Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB-BABY-DIRECT")))
            .Returns(MayBe.From(babyBed));

        var bedOpRepoMock = new Mock<IBedOperationalRepo>();

        var sut = new PakaiBedReleaseCommandHandler(
            _pakaiBedRepoMock.Object,
            _mediatorMock.Object,
            _tglJamProviderMock.Object,
            bedOperationalRepo: bedOpRepoMock.Object,
            emr20Gateway: _emr20GatewayMock.Object);

        var checkoutTime = new DateTime(2026, 10, 20, 11, 0, 0);
        var cmd = new PakaiBedReleaseCommand(
            "PKB-BABY-DIRECT",
            checkoutTime,
            "nurse_user",
            CheckoutReason: "Baby Discharged",
            DischargeScope: "bayi");

        // Act
        var result = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result.IsCleaningTriggered.Should().BeFalse();
        result.ReconcileResult.Should().BeNull();

        // Baby must be saved with release timestamp
        _pakaiBedRepoMock.Verify(x => x.SaveChanges(It.Is<PakaiBedModel>(m => m.PakaiBedId == "PKB-BABY-DIRECT" && m.Periode.Keluar.Timestamp != default)), Times.Once);

        // Bed must NOT be transitioned to CleaningRequired
        bedOpRepoMock.Verify(x => x.SaveChanges(It.IsAny<BedOperationalModel>()), Times.Never);

        // Reconcile must NOT be triggered
        _mediatorMock.Verify(x => x.Send(It.IsAny<RoomChargeReconcileCheckoutCmd>(), It.IsAny<CancellationToken>()), Times.Never);

        // EMR20 gateway called for baby
        _emr20GatewayMock.Verify(x => x.DischargeRegRanapAsync("REG-BABY-DIRECT", true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenScopeIsIbu_WithMultipleRoomingInBabies_CascadesAllBabiesDischargeAndEMR20()
    {
        // Arrange
        var momBed = CreateTestBed("PKB-MOM", tarif: 300000m, regId: "REG-MOM");
        var babyBed1 = CreateTestBed("PKB-BABY1", tarif: 0m, regId: "REG-BABY1");
        var babyBed2 = CreateTestBed("PKB-BABY2", tarif: 0m, regId: "REG-BABY2");

        _pakaiBedRepoMock
            .Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB-MOM")))
            .Returns(MayBe.From(momBed));
        _pakaiBedRepoMock
            .Setup(x => x.GetRoomingInBabyRegIdsAsync("PKB-MOM"))
            .ReturnsAsync(new List<string> { "REG-BABY1", "REG-BABY2" });
        _pakaiBedRepoMock
            .Setup(x => x.ListData(It.Is<IRegKey>(k => k.RegId == "REG-BABY1")))
            .Returns(new List<PakaiBedModel> { babyBed1 });
        _pakaiBedRepoMock
            .Setup(x => x.ListData(It.Is<IRegKey>(k => k.RegId == "REG-BABY2")))
            .Returns(new List<PakaiBedModel> { babyBed2 });

        var bedRepoMock = new Mock<IBedRepo>();
        var bedType = new BedType("BED01", "Bed 01", new KamarReff("KMR01", "Kamar 01"), new BangsalReff("BGS01", "Bangsal 01"), true);
        bedRepoMock.Setup(x => x.LoadEntity(It.Is<IBedKey>(k => k.BedId == "BED01"))).Returns(MayBe.From(bedType));

        var bedOpRepoMock = new Mock<IBedOperationalRepo>();
        bedOpRepoMock.Setup(x => x.LoadEntity(It.IsAny<IBedOperationalKey>())).Returns(MayBe<BedOperationalModel>.None);

        var reconcileResponse = new RoomChargeReconcileResponse("RC-MOM", 2.0m, 600000m);
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<RoomChargeReconcileCheckoutCmd>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(reconcileResponse);

        var sut = new PakaiBedReleaseCommandHandler(
            _pakaiBedRepoMock.Object,
            _mediatorMock.Object,
            _tglJamProviderMock.Object,
            bedOperationalRepo: bedOpRepoMock.Object,
            bedRepo: bedRepoMock.Object,
            emr20Gateway: _emr20GatewayMock.Object);

        var checkoutTime = new DateTime(2026, 10, 20, 11, 0, 0);
        var cmd = new PakaiBedReleaseCommand(
            "PKB-MOM",
            checkoutTime,
            "nurse_user",
            CheckoutReason: "Mother and Twins Discharged",
            DischargeScope: "ibu");

        // Act
        var result = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result.IsCleaningTriggered.Should().BeTrue();
        result.ReconcileResult.Should().Be(reconcileResponse);

        // Mother released
        _pakaiBedRepoMock.Verify(x => x.SaveChanges(It.Is<PakaiBedModel>(m => m.PakaiBedId == "PKB-MOM" && m.Periode.Keluar.Timestamp != default)), Times.Once);

        // Both babies released
        _pakaiBedRepoMock.Verify(x => x.SaveChanges(It.Is<PakaiBedModel>(m => m.PakaiBedId == "PKB-BABY1" && m.Periode.Keluar.Timestamp != default)), Times.Once);
        _pakaiBedRepoMock.Verify(x => x.SaveChanges(It.Is<PakaiBedModel>(m => m.PakaiBedId == "PKB-BABY2" && m.Periode.Keluar.Timestamp != default)), Times.Once);

        // Bed marked CleaningRequired
        bedOpRepoMock.Verify(x => x.SaveChanges(It.Is<BedOperationalModel>(m =>
            m.BedId == "BED01" &&
            m.CurrentReadiness == Bilreg.Domain.BedUsageContext.BedOperationalFeature.BedReadinessStatusEnum.CleaningRequired)), Times.Once);

        // EMR20 gateway called for mother and both babies
        _emr20GatewayMock.Verify(x => x.DischargeRegRanapAsync("REG-MOM", false, It.IsAny<CancellationToken>()), Times.Once);
        _emr20GatewayMock.Verify(x => x.DischargeRegRanapAsync("REG-BABY1", true, It.IsAny<CancellationToken>()), Times.Once);
        _emr20GatewayMock.Verify(x => x.DischargeRegRanapAsync("REG-BABY2", true, It.IsAny<CancellationToken>()), Times.Once);
    }

    private static PakaiBedModel CreateTestBedWithLayanan(
        string pakaiBedId,
        string regId,
        string layananId,
        string bedId,
        DateTime checkInTime,
        decimal tarif = 300000m)
    {
        var masuk = new AuditInfoType("usr_in", checkInTime);
        var periode = new PeriodePakaiBedType(masuk, AuditInfoType.Default);
        var reg = new RegReff(regId, "PAS001", "Pasien Transfer");
        var layanan = new LayananReff(layananId, $"Layanan {layananId}");
        var bed = new BedReff(bedId, $"Bed {bedId}", true);
        var tipeKamar = new TipeKamarReff("TK01", "Standar", true);
        var kelas = new KelasReff("KL01", "Kelas 1");
        var auditTrail = new AuditTrailType(masuk, AuditInfoType.Default, AuditInfoType.Default);

        return new PakaiBedModel(
            pakaiBedId,
            periode,
            reg,
            layanan,
            bed,
            tipeKamar,
            kelas,
            tarif,
            auditTrail);
    }

    [Fact]
    public async Task Handle_WhenBatalCheckIn_CrossWardTransfer_WhenOnlyBangsal1HasActiveTindakan_SucceedsAndVoidsOnlyBangsal2()
    {
        // Arrange: Pasien punya tindakan aktif di Bangsal I (PKB-BGS1 / LAY-BGS1), pindah ke Bangsal II (PKB-BGS2 / LAY-BGS2)
        var bedBangsal2 = CreateTestBedWithLayanan("PKB-BGS2", "REG-TRF-REL", "LAY-BGS2", "BED-B2-01", new DateTime(2026, 11, 2, 10, 0, 0));
        _pakaiBedRepoMock
            .Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB-BGS2")))
            .Returns(MayBe.From(bedBangsal2));

        var tindakanRepoMock = new Mock<ITindakanRepo>();
        tindakanRepoMock
            .Setup(x => x.ListDataTdkJual(It.Is<IRegKey>(r => r.RegId == "REG-TRF-REL")))
            .Returns(new[]
            {
                new TindakanJualView(
                    "TDK-B1-01",
                    new DateTime(2026, 11, 1, 14, 0, 0),
                    "ORD-1",
                    new RegReff("REG-TRF-REL", "PAS001", "Pasien Transfer"),
                    new LayananReff("LAY-BGS1", "Bangsal I"),
                    "TRF01",
                    "Tindakan Bangsal I",
                    1,
                    100000m,
                    "TINDAKAN",
                    "PKB-BGS1"),
                new TindakanJualView(
                    "TDK-B1-LEGACY",
                    new DateTime(2026, 11, 2, 10, 5, 0),
                    "ORD-2",
                    new RegReff("REG-TRF-REL", "PAS001", "Pasien Transfer"),
                    new LayananReff("LAY-BGS1", "Bangsal I"),
                    "TRF02",
                    "Tindakan Legacy Bangsal I",
                    1,
                    50000m,
                    "TINDAKAN",
                    "")
            });

        var sut = new PakaiBedReleaseCommandHandler(
            _pakaiBedRepoMock.Object,
            _mediatorMock.Object,
            _tglJamProviderMock.Object,
            tindakanRepo: tindakanRepoMock.Object);

        var cmd = new PakaiBedReleaseCommand("PKB-BGS2", new DateTime(2026, 11, 2, 10, 30, 0), "nurse_b2", "Batal Check-in");

        // Act
        var result = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.IsBatalCheckIn.Should().BeTrue();
        result.PakaiBedId.Should().Be("PKB-BGS2");
        bedBangsal2.AuditTrail.IsVoided.Should().BeTrue();
        _pakaiBedRepoMock.Verify(x => x.SaveChanges(bedBangsal2), Times.Once);
        _pakaiBedRepoMock.Verify(x => x.SaveChanges(It.Is<PakaiBedModel>(m => m.PakaiBedId == "PKB-BGS1")), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenBatalCheckIn_CrossWardTransfer_WhenBangsal2HasActiveTindakan_ThrowsInvalidOperationException()
    {
        // Arrange: Pasien punya tindakan aktif di Bangsal I dan di Bangsal II
        var bedBangsal2 = CreateTestBedWithLayanan("PKB-BGS2", "REG-TRF-REL", "LAY-BGS2", "BED-B2-01", new DateTime(2026, 11, 2, 10, 0, 0));
        _pakaiBedRepoMock
            .Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB-BGS2")))
            .Returns(MayBe.From(bedBangsal2));

        var tindakanRepoMock = new Mock<ITindakanRepo>();
        tindakanRepoMock
            .Setup(x => x.ListDataTdkJual(It.Is<IRegKey>(r => r.RegId == "REG-TRF-REL")))
            .Returns(new[]
            {
                new TindakanJualView(
                    "TDK-B1-01",
                    new DateTime(2026, 11, 1, 14, 0, 0),
                    "ORD-1",
                    new RegReff("REG-TRF-REL", "PAS001", "Pasien Transfer"),
                    new LayananReff("LAY-BGS1", "Bangsal I"),
                    "TRF01",
                    "Tindakan Bangsal I",
                    1,
                    100000m,
                    "TINDAKAN",
                    "PKB-BGS1"),
                new TindakanJualView(
                    "TDK-B2-01",
                    new DateTime(2026, 11, 2, 10, 15, 0),
                    "ORD-2",
                    new RegReff("REG-TRF-REL", "PAS001", "Pasien Transfer"),
                    new LayananReff("LAY-BGS2", "Bangsal II"),
                    "TRF02",
                    "Tindakan Bangsal II",
                    1,
                    120000m,
                    "TINDAKAN",
                    "PKB-BGS2")
            });

        var sut = new PakaiBedReleaseCommandHandler(
            _pakaiBedRepoMock.Object,
            _mediatorMock.Object,
            _tglJamProviderMock.Object,
            tindakanRepo: tindakanRepoMock.Object);

        var cmd = new PakaiBedReleaseCommand("PKB-BGS2", new DateTime(2026, 11, 2, 10, 30, 0), "nurse_b2", "Batal Check-in");

        // Act & Assert
        var act = () => sut.Handle(cmd, CancellationToken.None);
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*tindakan aktif*");
        _pakaiBedRepoMock.Verify(x => x.SaveChanges(It.IsAny<PakaiBedModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenBatalCheckIn_SameWardBedTransfer_IsolatesByPakaiBedId()
    {
        // Arrange: Pindah antar-bed dalam bangsal yang sama (LAY-MAWAR sama, pakaiBedId berbeda)
        var bed2 = CreateTestBedWithLayanan("PKB-SW-BED2", "REG-SW-REL", "LAY-MAWAR", "BED-02", new DateTime(2026, 11, 2, 14, 0, 0));
        _pakaiBedRepoMock
            .Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB-SW-BED2")))
            .Returns(MayBe.From(bed2));

        var tindakanRepoMock = new Mock<ITindakanRepo>();
        tindakanRepoMock
            .Setup(x => x.ListDataTdkJual(It.Is<IRegKey>(r => r.RegId == "REG-SW-REL")))
            .Returns(new[]
            {
                new TindakanJualView(
                    "TDK-BED1",
                    new DateTime(2026, 11, 2, 11, 0, 0),
                    "ORD-SW-1",
                    new RegReff("REG-SW-REL", "PAS001", "Pasien SameWard"),
                    new LayananReff("LAY-MAWAR", "Bangsal Mawar"),
                    "TRF01",
                    "Tindakan Bed 1",
                    1,
                    80000m,
                    "TINDAKAN",
                    "PKB-SW-BED1"),
                new TindakanJualView(
                    "TDK-BED1-LEGACY",
                    new DateTime(2026, 11, 2, 12, 0, 0),
                    "ORD-SW-2",
                    new RegReff("REG-SW-REL", "PAS001", "Pasien SameWard"),
                    new LayananReff("LAY-MAWAR", "Bangsal Mawar"),
                    "TRF02",
                    "Tindakan Legacy Sebelum Pindah Bed 2",
                    1,
                    40000m,
                    "TINDAKAN",
                    "")
            });

        var sut = new PakaiBedReleaseCommandHandler(
            _pakaiBedRepoMock.Object,
            _mediatorMock.Object,
            _tglJamProviderMock.Object,
            tindakanRepo: tindakanRepoMock.Object);

        var cmd = new PakaiBedReleaseCommand("PKB-SW-BED2", new DateTime(2026, 11, 2, 14, 30, 0), "nurse_sw", "Batal Check-in");

        // Act: Batal Bed 2 sukses karena tindakan hanya milik Bed 1 (dan legacy sebelum jam masuk Bed 2)
        var result = await sut.Handle(cmd, CancellationToken.None);
        result.IsBatalCheckIn.Should().BeTrue();
        _pakaiBedRepoMock.Verify(x => x.SaveChanges(bed2), Times.Once);

        // Arrange Kasus 2: Jika ada tindakan aktif pada PKB-SW-BED2 -> ditolak
        tindakanRepoMock
            .Setup(x => x.ListDataTdkJual(It.Is<IRegKey>(r => r.RegId == "REG-SW-REL")))
            .Returns(new[]
            {
                new TindakanJualView(
                    "TDK-BED2",
                    new DateTime(2026, 11, 2, 14, 15, 0),
                    "ORD-SW-3",
                    new RegReff("REG-SW-REL", "PAS001", "Pasien SameWard"),
                    new LayananReff("LAY-MAWAR", "Bangsal Mawar"),
                    "TRF03",
                    "Tindakan Bed 2",
                    1,
                    90000m,
                    "TINDAKAN",
                    "PKB-SW-BED2")
            });

        var actBlocked = () => sut.Handle(cmd, CancellationToken.None);
        await actBlocked.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*tindakan aktif*");
    }

    [Fact]
    public async Task Handle_WhenBatalCheckIn_AndHasHistoricalTindakanWithoutPakaiBedIdWithinBedPeriod_ThrowsInvalidOperationException()
    {
        // Arrange: Pasien check-in 15 Okt, tindakan historis tanpa pakaiBedId pada 16 Okt (>= tglJamIn), batal check-in 19 Okt
        var bed = CreateTestBed("PKB001");
        _pakaiBedRepoMock
            .Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB001")))
            .Returns(MayBe.From(bed));

        var tindakanRepoMock = new Mock<ITindakanRepo>();
        var historicalTindakan = new TindakanJualView(
            "TDK-HIST-REL-01",
            new DateTime(2026, 10, 16, 10, 0, 0),
            "ORD-HIST-01",
            new RegReff("REG001", "PAS001", "Pasien A"),
            new LayananReff("LAY01", "Ranap Mawar"),
            "TRF01",
            "Tindakan Historis Tanpa PakaiBedId",
            1,
            50000m,
            "TINDAKAN",
            "");

        tindakanRepoMock
            .Setup(x => x.ListDataTdkJual(It.Is<IRegKey>(r => r.RegId == "REG001")))
            .Returns(new[] { historicalTindakan });

        var sut = new PakaiBedReleaseCommandHandler(
            _pakaiBedRepoMock.Object,
            _mediatorMock.Object,
            _tglJamProviderMock.Object,
            tindakanRepo: tindakanRepoMock.Object);

        var checkoutTime = new DateTime(2026, 10, 19, 14, 0, 0);
        var cmd = new PakaiBedReleaseCommand("PKB001", checkoutTime, "nurse_user", "Batal Check-in: Pasien salah bed");

        // Act & Assert
        var act = () => sut.Handle(cmd, CancellationToken.None);
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Batal pemakaian bed tidak diizinkan karena pasien masih memiliki tindakan aktif*");

        _pakaiBedRepoMock.Verify(x => x.SaveChanges(It.IsAny<PakaiBedModel>()), Times.Never);
    }
}
