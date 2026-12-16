using System.Globalization;
using Bilreg.Domain.AdmisiContext.AntrianFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;

namespace Bilreg.Domain.AdmisiContext.JadwalPraktekFeature;

public record JadwalPraktekType : IJadwalPraktekKey
{
    public JadwalPraktekType(string jadwalPraktekId, 
        PpaReff dokter, LayananReff layanan, LayananDkReff layanandk, 
        GroupSpesialisType groupSpesiallis, RuangType ruang,
        DayOfWeek hari, TimeOnly jamMulai, TimeOnly jamSelesai, int maxPasien,
        AntrianPatternType antrianPattern, string jadwalCode = "")
    {
        JadwalPraktekId = jadwalPraktekId;
        Dokter = dokter;
        Layanan = layanan;
        LayananDk = layanandk;
        GroupSpesialis = groupSpesiallis;
        Ruang = ruang;
        Hari = hari;
        JamMulai = jamMulai;
        JamSelesai = jamSelesai;
        MaxPasien = maxPasien;
        AntrianPattern = antrianPattern;
        JadwalCode = jadwalCode;
    }
    public static JadwalPraktekType Default 
        => new("-", PpaType.Default.ToReff(), LayananType.Default.ToReff(), 
            LayananDkType.Default.ToReff(), GroupSpesialisType.Default, RuangType.Default,
            DayOfWeek.Monday, TimeOnly.MinValue, TimeOnly.MinValue, 0, AntrianPatternType.Default);
    public static IJadwalPraktekKey Key(string id) => Default with { JadwalPraktekId = id };
    
    public string JadwalPraktekId { get; init; }
    public PpaReff Dokter { get; init; }
    public LayananReff Layanan { get; init; }
    public LayananDkReff LayananDk { get; init; }
    public GroupSpesialisType GroupSpesialis { get; init; }
    public RuangType Ruang { get; init; }
    public DayOfWeek Hari { get; init; }
    public TimeOnly JamMulai { get; init; }
    public TimeOnly JamSelesai { get; init; }
    public AntrianPatternType AntrianPattern { get; init; }
    public int MaxPasien {  get; init; }
    public string JadwalCode { get; init; }

    public TimeOnly GetJamJadwalFormal()
        => ParseJamJadwalFormal(JadwalCode, JamMulai);

    public static TimeOnly ParseJamJadwalFormal(string? jadwalCode, TimeOnly fallback)
    {
        if (string.IsNullOrWhiteSpace(jadwalCode) || jadwalCode == "-")
            return fallback;

        var sepIdx = jadwalCode.LastIndexOf('_');
        if (sepIdx < 0 || sepIdx >= jadwalCode.Length - 1)
            return fallback;

        var jamPart = jadwalCode[(sepIdx + 1)..].Trim();
        if (TimeOnly.TryParseExact(jamPart, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return parsed;

        return fallback;
    }
}

public interface IJadwalPraktekKey
{
    string JadwalPraktekId { get; }
}

