using Bilreg.Domain.AdmisiContext.AntrianFeature;
using Bilreg.Domain.AdmisiContext.BookingFeature;
using Bilreg.Domain.AdmisiContext.JadwalPraktekFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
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
}
