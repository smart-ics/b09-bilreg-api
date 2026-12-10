using System.Globalization;
using Bilreg.Application.AdmisiContext.JaminanFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Microsoft.Extensions.Logging;

namespace Bilreg.Application.AdmisiContext.RegFeature;

public sealed class RajalAntrolSyncService : IRajalAntrolSyncService
{
    private const string DefaultVoidReason = "Pembatalan registrasi";
    private const int TaskIdRegistrasi = 3;
    private const int TaskIdBatalAntrean = 99;

    private readonly IAntrolJetliService _antrolJetliService;
    private readonly IGetGrupJaminanJetliService _getGrupJaminanJetliService;
    private readonly ILogger<RajalAntrolSyncService> _logger;

    public RajalAntrolSyncService(
        IAntrolJetliService antrolJetliService,
        IGetGrupJaminanJetliService getGrupJaminanJetliService,
        ILogger<RajalAntrolSyncService> logger)
    {
        _antrolJetliService = antrolJetliService;
        _getGrupJaminanJetliService = getGrupJaminanJetliService;
        _logger = logger;
    }

    public async Task SyncWalkInRegisteredAsync(RajalAntrolWalkInContext ctx, CancellationToken ct = default)
    {
        if (ctx.Reg.JenisReg != JenisRegEnum.RegJalan)
            return;

        var regId = ctx.Reg.RegId;
        try
        {
            var grupJaminan = _getGrupJaminanJetliService.Execute(
                new GetGrupJaminanJetliRequest(ctx.TipeJaminan.ToReff()));
            var jenisPasien = grupJaminan?.GroupJaminanId == "JKN" ? 1 : 0;
            var isPasienBaru = DateOnly.FromDateTime(ctx.Pasien.TglMedRec) == ctx.Reg.RegDate;

            var (jenisKunjungan, noRujukanBpjs, noKartuBpjs) = ResolveBpjsFields(ctx, jenisPasien);

            var status = await _antrolJetliService.GetStatusAsync(regId, ct);
            if (status is null)
            {
                _logger.LogWarning(
                    "Antrol status tidak tersedia untuk RegId {RegId}. Sinkronisasi Antrol dilewati.",
                    regId);
                return;
            }

            if (!status.IsSent)
            {
                var addRequest = new AntrolAddRequest(
                    DokterId: ctx.Dokter.PpaId,
                    TglPeriksa: ctx.Reg.RegDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    JamMulai: ctx.JamMulai.ToString("HH:mm", CultureInfo.InvariantCulture),
                    NoAntrian: ctx.NoAntrian,
                    GenerateId: regId,
                    PasienId: ctx.Reg.Pasien.PasienId,
                    JenisPasien: jenisPasien,
                    JenisKunjungan: jenisKunjungan,
                    IsPasienBaru: isPasienBaru,
                    NoRujukanBpjs: noRujukanBpjs,
                    NoKartuBpjs: noKartuBpjs);

                var addSuccess = await _antrolJetliService.AddAsync(addRequest, ct);
                if (!addSuccess)
                {
                    _logger.LogWarning(
                        "Antrol Add gagal untuk RegId {RegId} (JenisPasien {JenisPasien}). Task {TaskId} tidak dikirim.",
                        regId, jenisPasien, TaskIdRegistrasi);
                    return;
                }
            }

            var taskSuccess = await _antrolJetliService.SendTaskAsync(
                new AntrolTaskRequest(regId, TaskIdRegistrasi, ctx.OccurredAt),
                ct);

            if (taskSuccess)
            {
                _logger.LogInformation(
                    "Sinkronisasi Antrol berhasil untuk RegId {RegId} (JenisPasien {JenisPasien}, TaskId {TaskId}).",
                    regId, jenisPasien, TaskIdRegistrasi);
            }
            else
            {
                _logger.LogWarning(
                    "Antrol Task {TaskId} gagal untuk RegId {RegId} (JenisPasien {JenisPasien}).",
                    TaskIdRegistrasi, regId, jenisPasien);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Terjadi kesalahan saat sinkronisasi Antrol registrasi Rajal untuk RegId {RegId}.",
                regId);
        }
    }

    public async Task SyncRajalVoidedAsync(RajalAntrolVoidContext ctx, CancellationToken ct = default)
    {
        if (ctx.JenisReg != JenisRegEnum.RegJalan)
            return;

        var generateId = ResolveVoidGenerateId(ctx.BookingId, ctx.RegId);
        var keterangan = string.IsNullOrWhiteSpace(ctx.VoidReason)
            ? DefaultVoidReason
            : ctx.VoidReason.Trim();

        try
        {
            var success = await _antrolJetliService.BatalPasienAsync(
                new AntrolBatalPasienRequest(generateId, keterangan),
                ct);

            if (success)
            {
                _logger.LogInformation(
                    "Pembatalan Antrol berhasil untuk RegId {RegId}, GenerateId {GenerateId}.",
                    ctx.RegId, generateId);
                return;
            }

            _logger.LogWarning(
                "Pembatalan Antrol (BatalPasien) gagal untuk RegId {RegId}, GenerateId {GenerateId}. Mencoba fallback Task {TaskId}.",
                ctx.RegId, generateId, TaskIdBatalAntrean);

            var fallbackSuccess = await _antrolJetliService.SendTaskAsync(
                new AntrolTaskRequest(generateId, TaskIdBatalAntrean),
                ct);

            if (fallbackSuccess)
            {
                _logger.LogInformation(
                    "Fallback Antrol Task {TaskId} berhasil untuk RegId {RegId}, GenerateId {GenerateId}.",
                    TaskIdBatalAntrean, ctx.RegId, generateId);
            }
            else
            {
                _logger.LogWarning(
                    "Fallback Antrol Task {TaskId} gagal untuk RegId {RegId}, GenerateId {GenerateId}.",
                    TaskIdBatalAntrean, ctx.RegId, generateId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Terjadi kesalahan saat pembatalan Antrol untuk RegId {RegId}, GenerateId {GenerateId}.",
                ctx.RegId, generateId);
        }
    }

    private static (int JenisKunjungan, string NoRujukanBpjs, string NoKartuBpjs) ResolveBpjsFields(
        RajalAntrolWalkInContext ctx,
        int jenisPasien)
    {
        if (jenisPasien == 0)
            return (0, string.Empty, string.Empty);

        var jenisKunjungan = ctx.JenisKunjungan is >= 1 and <= 4
            ? ctx.JenisKunjungan.Value
            : 1;
        var noRujukanBpjs = ctx.NoRujukanBpjs?.Trim() ?? string.Empty;
        var noKartuBpjs = FirstValidString(ctx.NoKartuBpjs, ctx.PesertaJaminanId, ctx.Polis.NoPolis);

        return (jenisKunjungan, noRujukanBpjs, noKartuBpjs);
    }

    private static string ResolveVoidGenerateId(string? bookingId, string regId) =>
        !string.IsNullOrWhiteSpace(bookingId) && bookingId.Trim() != "-"
            ? bookingId.Trim()
            : regId;

    private static string FirstValidString(params string?[] candidates)
    {
        foreach (var candidate in candidates)
        {
            var trimmed = candidate?.Trim();
            if (!string.IsNullOrWhiteSpace(trimmed) && trimmed != "-")
                return trimmed;
        }
        return string.Empty;
    }
}
