using Bilreg.Domain.AdmisiContext.JaminanFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.PasienContext.PasienFeature;

namespace Bilreg.Application.AdmisiContext.RegFeature;

public interface IRajalAntrolSyncService
{
    Task SyncWalkInRegisteredAsync(RajalAntrolWalkInContext ctx, CancellationToken ct = default);
    Task SyncRajalVoidedAsync(RajalAntrolVoidContext ctx, CancellationToken ct = default);
}

public record RajalAntrolWalkInContext(
    RegModel Reg,
    PasienModel Pasien,
    TipeJaminanType TipeJaminan,
    PolisModel Polis,
    PpaType Dokter,
    TimeOnly JamMulai,
    string NoAntrian,
    DateTime OccurredAt,
    string? PesertaJaminanId = null,
    int? JenisKunjungan = null,
    string? NoRujukanBpjs = null,
    string? NoKartuBpjs = null);

public record RajalAntrolVoidContext(
    JenisRegEnum JenisReg,
    string RegId,
    string? BookingId,
    string? VoidReason);

public sealed class NullRajalAntrolSyncService : IRajalAntrolSyncService
{
    public Task SyncWalkInRegisteredAsync(RajalAntrolWalkInContext ctx, CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task SyncRajalVoidedAsync(RajalAntrolVoidContext ctx, CancellationToken ct = default) =>
        Task.CompletedTask;
}
