using Bilreg.Domain.AdmisiContext.AntrianFeature;
using Bilreg.Domain.AdmisiContext.JadwalPraktekFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Infrastructure.AdmisiContext.JadwalPraktekFeature;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.AdmisiContext.BookingFeature;

public class JadwalPraktekDtoTest
{
    [Fact]
    public void UT01_FromModel_And_ToModel_PreserveJadwalCodeAndJamMulai()
    {
        var model = new JadwalPraktekType(
            "JADW001",
            new PpaReff("DR001", "Dr. Test"),
            new LayananReff("LY001", "Poli Umum"),
            new LayananDkReff("DK001", "Umum"),
            new GroupSpesialisType("GS01", "Spesialis"),
            new RuangType("R001", "Ruang 1", "A"),
            DayOfWeek.Tuesday,
            new TimeOnly(8, 30),
            new TimeOnly(11, 0),
            20,
            AntrianPatternType.Default,
            "JADW001_08:00");

        var dto = JadwalPraktekDto.FromModel(model);
        var restored = dto.ToModel();

        dto.JadwalCode.Should().Be("JADW001_08:00");
        dto.JamMulai.Should().Be("08:30");
        restored.JadwalCode.Should().Be("JADW001_08:00");
        restored.JamMulai.Should().Be(new TimeOnly(8, 30));
        restored.GetJamJadwalFormal().Should().Be(new TimeOnly(8, 0));
    }

    [Fact]
    public void UT02_DefaultJadwalCode_IsEmptyString()
    {
        var dto = new JadwalPraktekDto(
            "JADW002", "DR001", "LY001", "R001", 1, "08:00", "10:00", 10, "",
            "Dr. Test", "Poli", "", "", "", "", "Ruang 1", "A");

        dto.JadwalCode.Should().BeEmpty();
        dto.ToModel().JadwalCode.Should().BeEmpty();
    }
}
