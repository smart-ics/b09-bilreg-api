namespace Bilreg.Application.Shared.ShiftFeature;

public record ShiftDto(
    string KodeShift,
    string NamaShift,
    string JamMulai,
    string JamSelesai,
    int Urutan,
    bool IsAktif,
    string Keterangan = "");
