using Bilreg.Application.AdmisiContext.BookingFeature;
using Bilreg.Application.AdmisiContext.BookingFeature.UseCases;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.PasienContext.PasienFeature;
using Bilreg.Domain.AdmisiContext.BookingFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.PasienContext.DemografiFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.PasienContext.StatusSosialFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.AdmisiContext.BookingFeature;

public class BookingResolvePasienIdHandlerTest
{
    private readonly Mock<IBookingRepo> _bookingRepo = new();
    private readonly Mock<IPasienRepo> _pasienRepo = new();
    private readonly Mock<IRegAktifRepo> _regAktifRepo = new();
    private readonly Mock<IRegRepo> _regRepo = new();
    private readonly BookingResolvePasienIdHandler _sut;

    private static readonly PersonInfoType BookingPerson = new(
        "Budi Santoso",
        new DateOnly(1990, 1, 1),
        "L",
        AlamatType.Default,
        ContactType.Default,
        IdentitasType.Default);

    public BookingResolvePasienIdHandlerTest()
    {
        _sut = new BookingResolvePasienIdHandler(
            _bookingRepo.Object,
            _pasienRepo.Object,
            _regAktifRepo.Object,
            _regRepo.Object);
    }

    [Fact]
    public async Task Handle_WhenValidAndMatching_ShouldResolveAndSaveBooking()
    {
        var pasien = CreatePasien("PSN001", BookingPerson);
        var booking = CreateBooking("BOK001", BookingPerson);

        _pasienRepo.Setup(x => x.LoadEntity(It.Is<IPasienKey>(k => k.PasienId == "PSN001")))
            .Returns(MayBe.From(pasien));
        _bookingRepo.Setup(x => x.LoadEntity(It.Is<IBookingKey>(k => k.BookingId == "BOK001")))
            .Returns(MayBe.From(booking));
        _regAktifRepo.Setup(x => x.IsPasienAktif(pasien)).Returns(false);
        _regRepo.Setup(x => x.IsPasienAktifReg(pasien)).Returns(false);

        await _sut.Handle(new BookingResolvePasienIdCmd("BOK001", "PSN001"), CancellationToken.None);

        booking.PasienId.Should().Be("PSN001");
        booking.Reg.PasienId.Should().Be("PSN001");
        _bookingRepo.Verify(x => x.SaveChanges(booking), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenPasienHasRegAktif_ShouldThrowInvalidOperationException()
    {
        var pasien = CreatePasien("PSN001", BookingPerson);
        var booking = CreateBooking("BOK001", BookingPerson);

        _pasienRepo.Setup(x => x.LoadEntity(It.IsAny<IPasienKey>())).Returns(MayBe.From(pasien));
        _bookingRepo.Setup(x => x.LoadEntity(It.IsAny<IBookingKey>())).Returns(MayBe.From(booking));
        _regAktifRepo.Setup(x => x.IsPasienAktif(pasien)).Returns(true);

        var act = () => _sut.Handle(new BookingResolvePasienIdCmd("BOK001", "PSN001"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*registrasi aktif*");
        _bookingRepo.Verify(x => x.SaveChanges(It.IsAny<BookingModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenPasienHasAktifRegInRegRepo_ShouldThrowInvalidOperationException()
    {
        var pasien = CreatePasien("PSN001", BookingPerson);
        var booking = CreateBooking("BOK001", BookingPerson);

        _pasienRepo.Setup(x => x.LoadEntity(It.IsAny<IPasienKey>())).Returns(MayBe.From(pasien));
        _bookingRepo.Setup(x => x.LoadEntity(It.IsAny<IBookingKey>())).Returns(MayBe.From(booking));
        _regAktifRepo.Setup(x => x.IsPasienAktif(pasien)).Returns(false);
        _regRepo.Setup(x => x.IsPasienAktifReg(pasien)).Returns(true);

        var act = () => _sut.Handle(new BookingResolvePasienIdCmd("BOK001", "PSN001"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*registrasi aktif*");
        _bookingRepo.Verify(x => x.SaveChanges(It.IsAny<BookingModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenMismatchAndOverrideFalse_ShouldThrowArgumentException()
    {
        var otherPerson = new PersonInfoType(
            "Siti Aminah",
            new DateOnly(1985, 5, 20),
            "P",
            AlamatType.Default,
            ContactType.Default,
            IdentitasType.Default);
        var pasien = CreatePasien("PSN002", otherPerson);
        var booking = CreateBooking("BOK001", BookingPerson);

        _pasienRepo.Setup(x => x.LoadEntity(It.IsAny<IPasienKey>())).Returns(MayBe.From(pasien));
        _bookingRepo.Setup(x => x.LoadEntity(It.IsAny<IBookingKey>())).Returns(MayBe.From(booking));
        _regAktifRepo.Setup(x => x.IsPasienAktif(pasien)).Returns(false);
        _regRepo.Setup(x => x.IsPasienAktifReg(pasien)).Returns(false);

        var act = () => _sut.Handle(new BookingResolvePasienIdCmd("BOK001", "PSN002", IsOverrideMismatch: false), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
        _bookingRepo.Verify(x => x.SaveChanges(It.IsAny<BookingModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenMismatchAndOverrideTrue_ShouldResolveAndSaveBooking()
    {
        var otherPerson = new PersonInfoType(
            "Siti Aminah",
            new DateOnly(1985, 5, 20),
            "P",
            AlamatType.Default,
            ContactType.Default,
            IdentitasType.Default);
        var pasien = CreatePasien("PSN002", otherPerson);
        var booking = CreateBooking("BOK001", BookingPerson);

        _pasienRepo.Setup(x => x.LoadEntity(It.IsAny<IPasienKey>())).Returns(MayBe.From(pasien));
        _bookingRepo.Setup(x => x.LoadEntity(It.IsAny<IBookingKey>())).Returns(MayBe.From(booking));
        _regAktifRepo.Setup(x => x.IsPasienAktif(pasien)).Returns(false);
        _regRepo.Setup(x => x.IsPasienAktifReg(pasien)).Returns(false);

        await _sut.Handle(new BookingResolvePasienIdCmd("BOK001", "PSN002", IsOverrideMismatch: true), CancellationToken.None);

        booking.PasienId.Should().Be("PSN002");
        booking.Reg.PasienId.Should().Be("PSN002");
        _bookingRepo.Verify(x => x.SaveChanges(booking), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenBookingAlreadyRegistered_ShouldThrowInvalidOperationException()
    {
        var pasien = CreatePasien("PSN001", BookingPerson);
        var booking = CreateBooking("BOK001", BookingPerson, reg: new RegReff("REG001", "PSN001", "Budi Santoso"));

        _pasienRepo.Setup(x => x.LoadEntity(It.IsAny<IPasienKey>())).Returns(MayBe.From(pasien));
        _bookingRepo.Setup(x => x.LoadEntity(It.IsAny<IBookingKey>())).Returns(MayBe.From(booking));
        _regAktifRepo.Setup(x => x.IsPasienAktif(pasien)).Returns(false);
        _regRepo.Setup(x => x.IsPasienAktifReg(pasien)).Returns(false);

        var act = () => _sut.Handle(new BookingResolvePasienIdCmd("BOK001", "PSN001"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*sudah diregistrasi*");
        _bookingRepo.Verify(x => x.SaveChanges(It.IsAny<BookingModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenBookingVoided_ShouldThrowInvalidOperationException()
    {
        var pasien = CreatePasien("PSN001", BookingPerson);
        var voidedAudit = AuditTrailType.Create("USR01", new DateTime(2026, 7, 10));
        voidedAudit.Batal("USR02", new DateTime(2026, 7, 11));
        var booking = CreateBooking("BOK001", BookingPerson, auditTrail: voidedAudit);

        _pasienRepo.Setup(x => x.LoadEntity(It.IsAny<IPasienKey>())).Returns(MayBe.From(pasien));
        _bookingRepo.Setup(x => x.LoadEntity(It.IsAny<IBookingKey>())).Returns(MayBe.From(booking));
        _regAktifRepo.Setup(x => x.IsPasienAktif(pasien)).Returns(false);
        _regRepo.Setup(x => x.IsPasienAktifReg(pasien)).Returns(false);

        var act = () => _sut.Handle(new BookingResolvePasienIdCmd("BOK001", "PSN001"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*sudah dibatalkan (void)*");
        _bookingRepo.Verify(x => x.SaveChanges(It.IsAny<BookingModel>()), Times.Never);
    }

    private static BookingModel CreateBooking(
        string bookingId,
        PersonInfoType person,
        RegReff? reg = null,
        AuditTrailType? auditTrail = null)
        => new(
            bookingId,
            new DateTime(2026, 7, 10),
            person,
            "-",
            reg ?? RegModel.Default.ToReff(),
            new DateOnly(2026, 7, 15),
            new TimeOnly(8, 0),
            LayananType.Default.ToReff(),
            PpaType.Default.ToReff(),
            1,
            auditTrail ?? AuditTrailType.Create("USR01", new DateTime(2026, 7, 10)),
            ExtAppReffType.Default,
            CoverageInfoType.Default);

    private static PasienModel CreatePasien(string pasienId, PersonInfoType person)
        => new(
            pasienId,
            person,
            "-",
            "-",
            GolDarahType.Default,
            "-",
            KtpType.Default,
            KelurahanType.Default,
            IdentitasType.Default,
            new List<ContactType>(),
            PasienKeluargaType.Default,
            AgamaType.Default,
            SukuType.Default,
            StatusKawinDkType.Default,
            PendidikanDkType.Default,
            PekerjaanDkType.Default,
            new DateTime(2026, 1, 1),
            true);
}
