namespace Bilreg.Application.AdmisiContext.RegFeature;

public interface IAntrolJetliService
{
    Task<AntrolStatusResponse?> GetStatusAsync(string generateId, CancellationToken ct = default);
    Task<bool> AddAsync(AntrolAddRequest request, CancellationToken ct = default);
    Task<bool> SendTaskAsync(AntrolTaskRequest request, CancellationToken ct = default);
    Task<bool> BatalPasienAsync(AntrolBatalPasienRequest request, CancellationToken ct = default);
}

public record AntrolStatusResponse(
    string GenerateId,
    bool IsSent,
    bool IsRecorded,
    string? AntrianId,
    string? LastError,
    DateTime? UpdatedAt);

public record AntrolAddRequest(
    string DokterId,
    string TglPeriksa,
    string JamMulai,
    string NoAntrian,
    string GenerateId,
    string PasienId,
    int JenisPasien,
    int JenisKunjungan,
    bool IsPasienBaru,
    string NoRujukanBpjs,
    string NoKartuBpjs);

public record AntrolTaskRequest(
    string GenerateId,
    int TaskId,
    DateTime? Waktu = null);

public record AntrolBatalPasienRequest(
    string GenerateId,
    string Keterangan);
