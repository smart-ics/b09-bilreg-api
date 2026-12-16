using Bilreg.Domain.AdmisiContext.AntrianFeature;
using Bilreg.Domain.AdmisiContext.BookingFeature;
using Bilreg.Domain.AdmisiContext.JadwalPraktekFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.PasienContext.DemografiFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.PasienContext.StatusSosialFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Infrastructure.AdmisiContext.BookingFeature;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.AdmisiContext.BookingFeature;

public class BookingModelTest
{
    private static readonly PersonInfoType TestPerson = new(
        "Test Patient",
        new DateOnly(1990, 1, 1),
        "L",
        AlamatType.Default,
        ContactType.Default,
        IdentitasType.Default);

    [Fact]
    public void CreateLocal_ShouldGenerate12CharBookingIdWithBokPrefix()
    {
        var tgl = new DateOnly(2026, 7, 15); // Wednesday
        var jadwal = new JadwalPraktekType(
            "JDW1",
            PpaType.Default.ToReff(),
            LayananType.Default.ToReff(),
            LayananDkType.Default.ToReff(),
            GroupSpesialisType.Default,
            RuangType.Default,
            DayOfWeek.Wednesday,
            new TimeOnly(8, 0),
            new TimeOnly(12, 0),
            10,
            AntrianPatternType.Default);

        var booking = BookingModel.CreateLocal(TestPerson, tgl, jadwal, "USR01", new DateTime(2026, 7, 10));

        booking.BookingId.Should().StartWith("BOK");
        booking.BookingId.Length.Should().Be(12);
    }

    [Fact]
    public void CreateFromExternal_ShouldGenerate12CharBookingIdWithBokPrefix()
    {
        var tgl = new DateOnly(2026, 7, 15); // Wednesday
        var jadwal = new JadwalPraktekType(
            "JDW1",
            PpaType.Default.ToReff(),
            LayananType.Default.ToReff(),
            LayananDkType.Default.ToReff(),
            GroupSpesialisType.Default,
            RuangType.Default,
            DayOfWeek.Wednesday,
            new TimeOnly(8, 0),
            new TimeOnly(12, 0),
            10,
            AntrianPatternType.Default);

        var booking = BookingModel.CreateFromExternal(
            TestPerson,
            tgl,
            jadwal,
            new ExtAppReffType("HIDOK", "EXT-01", "CHECKIN"),
            CoverageInfoType.Default,
            "USR01",
            new DateTime(2026, 7, 10));

        booking.BookingId.Should().StartWith("BOK");
        booking.BookingId.Length.Should().Be(12);
    }

    [Fact]
    public void ResolvePasienId_WhenMatchingPerson_ShouldUpdatePasienIdAndSyncRegReff()
    {
        var booking = CreateBooking("BOK001", TestPerson);
        var pasien = CreatePasien("PSN001", TestPerson);

        booking.ResolvePasienId(pasien);

        booking.PasienId.Should().Be("PSN001");
        booking.Reg.RegId.Should().Be("-");
        booking.Reg.PasienId.Should().Be("PSN001");
        booking.Reg.PasienName.Should().Be("Test Patient");
    }

    [Fact]
    public void ResolvePasienId_WhenMismatchAndOverrideFalse_ShouldThrowArgumentException()
    {
        var booking = CreateBooking("BOK001", TestPerson);
        var differentPerson = new PersonInfoType(
            "Completely Different Name",
            new DateOnly(1985, 5, 20),
            "P",
            AlamatType.Default,
            ContactType.Default,
            IdentitasType.Default);
        var pasien = CreatePasien("PSN002", differentPerson);

        var act = () => booking.ResolvePasienId(pasien, isOverrideMismatch: false);

        act.Should().Throw<ArgumentException>()
            .WithMessage("*Data RS*Data Booking*");
    }

    [Fact]
    public void ResolvePasienId_WhenMismatchAndOverrideTrue_ShouldUpdatePasienIdAndSyncRegReff()
    {
        var booking = CreateBooking("BOK001", TestPerson);
        var differentPerson = new PersonInfoType(
            "Completely Different Name",
            new DateOnly(1985, 5, 20),
            "P",
            AlamatType.Default,
            ContactType.Default,
            IdentitasType.Default);
        var pasien = CreatePasien("PSN002", differentPerson);

        booking.ResolvePasienId(pasien, isOverrideMismatch: true);

        booking.PasienId.Should().Be("PSN002");
        booking.Reg.PasienId.Should().Be("PSN002");
        booking.Reg.PasienName.Should().Be("Completely Different Name");
    }

    [Fact]
    public void ResolvePasienId_WhenAlreadyRegistered_ShouldThrowInvalidOperationException()
    {
        var booking = CreateBooking("BOK001", TestPerson, reg: new RegReff("REG001", "PSN001", "Test Patient"));
        var pasien = CreatePasien("PSN001", TestPerson);

        var act = () => booking.ResolvePasienId(pasien);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*sudah diregistrasi*");
    }

    [Fact]
    public void ResolvePasienId_WhenVoided_ShouldThrowInvalidOperationException()
    {
        var voidedAudit = AuditTrailType.Create("USR01", new DateTime(2026, 7, 10));
        voidedAudit.Batal("USR02", new DateTime(2026, 7, 11));
        var booking = CreateBooking("BOK001", TestPerson, auditTrail: voidedAudit);
        var pasien = CreatePasien("PSN001", TestPerson);

        var act = () => booking.ResolvePasienId(pasien);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*sudah dibatalkan (void)*");
    }

    [Fact]
    public void BookingDto_WhenRegIdEmpty_ToViewAndToModel_ShouldPreservePasienId()
    {
        var dto = new BookingDto(
            BookingId: "BOK001",
            BookingDate: new DateTime(2026, 7, 10),
            PasienName: "Test Patient",
            TglLahir: new DateTime(1990, 1, 1),
            Gender: "L",
            Alamat: "Jl. Mawar",
            TelpPasien: "08123456789",
            PasienId: "PSN009",
            RegId: "",
            TglBerobat: new DateTime(2026, 7, 15),
            JamPraktek: "08:00",
            LayananId: "LYN01",
            DokterId: "DR01",
            NoAntrian: 1,
            JadwalPraktekId: "JDW01",
            JadwalPraktekHarianId: "JDWH01",
            AsuransiName: "-",
            NoPeserta: "-",
            NoRujukan: "-",
            CrtUser: "USR01",
            CrtDate: new DateTime(2026, 7, 10),
            UpdUser: "",
            UpdDate: new DateTime(3000, 1, 1),
            VodUser: "",
            VodDate: new DateTime(3000, 1, 1),
            LayananName: "Poli Umum",
            DokterName: "Dr. Budi");

        var view = dto.ToView();
        var model = dto.ToModel(new BookingExternalDto("BOK001", "", "", ""));

        view.Reg.RegId.Should().Be("-");
        view.Reg.PasienId.Should().Be("PSN009");
        view.Reg.PasienName.Should().Be("Test Patient");

        model.Reg.RegId.Should().Be("-");
        model.Reg.PasienId.Should().Be("PSN009");
        model.Reg.PasienName.Should().Be("Test Patient");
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
