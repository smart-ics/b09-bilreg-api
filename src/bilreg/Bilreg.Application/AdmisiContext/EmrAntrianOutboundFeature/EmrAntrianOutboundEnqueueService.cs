using System.Globalization;
using Bilreg.Application.AdmisiContext.BookingFeature;
using Bilreg.Application.AdmisiContext.JadwalPraktekFeature;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Domain.AdmisiContext.EmrAntrianOutboundFeature;

namespace Bilreg.Application.AdmisiContext.EmrAntrianOutboundFeature;

public class EmrAntrianOutboundEnqueueService
{
    private readonly IEmrAntrianOutboundQueueRepo _queueRepo;
    private readonly IJadwalPraktekRepo? _jadwalPraktekRepo;

    public EmrAntrianOutboundEnqueueService(
        IEmrAntrianOutboundQueueRepo queueRepo,
        IJadwalPraktekRepo? jadwalPraktekRepo = null)
    {
        _queueRepo = queueRepo;
        _jadwalPraktekRepo = jadwalPraktekRepo;
    }

    /// <summary>
    /// Enqueue Booking Queue Number Assigned delivery to EMR. Returns QueueId or null when an active row already exists.
    /// </summary>
    public string? TryEnqueueAddBooking(AddAntrianEmrByBookingCmd cmd, DateTime createdAt)
    {
        if (_queueRepo.FindActiveBySource(cmd.BookingId, EmrAntrianOutboundQueueModel.MessageTypeAddBooking).HasValue)
            return null;

        var resolvedCmd = cmd with
        {
            jamJadwal = ResolveJamJadwalReal(cmd.DokterId, cmd.LayananId, cmd.TglBerobat, cmd.jamJadwal)
        };
        var payloadJson = EmrAntrianOutboundPayloadBuilder.SerializeBooking(resolvedCmd);
        var queue = EmrAntrianOutboundQueueModel.CreatePending(
            cmd.BookingId,
            EmrAntrianOutboundQueueModel.MessageTypeAddBooking,
            payloadJson,
            createdAt);
        _queueRepo.SaveChanges(queue);
        return queue.QueueId;
    }

    /// <summary>
    /// Enqueue registration queue publication to EMR. Returns QueueId or null when an active row already exists.
    /// </summary>
    public string? TryEnqueueAddReg(AddAntrianEmrByRegCommand cmd, DateTime createdAt)
    {
        if (_queueRepo.FindActiveBySource(cmd.RegId, EmrAntrianOutboundQueueModel.MessageTypeAddReg).HasValue)
            return null;

        var resolvedCmd = cmd with
        {
            JamJadwal = ResolveJamJadwalReal(cmd.DokterId, cmd.LayananId, cmd.TglBerobat, cmd.JamJadwal)
        };
        var payloadJson = EmrAntrianOutboundPayloadBuilder.SerializeReg(resolvedCmd);
        var queue = EmrAntrianOutboundQueueModel.CreatePending(
            cmd.RegId,
            EmrAntrianOutboundQueueModel.MessageTypeAddReg,
            payloadJson,
            createdAt);
        _queueRepo.SaveChanges(queue);
        return queue.QueueId;
    }

    /// <summary>
    /// Enqueue or update registration queue publication to EMR.
    /// Pending -> updates payload in place; Processing -> returns existing QueueId;
    /// Failed -> refreshes payload and resets to Pending; Succeeded/none -> inserts new Pending row.
    /// </summary>
    public string EnqueueOrUpdateAddReg(AddAntrianEmrByRegCommand cmd, DateTime createdAt)
    {
        var resolvedCmd = cmd with
        {
            JamJadwal = ResolveJamJadwalReal(cmd.DokterId, cmd.LayananId, cmd.TglBerobat, cmd.JamJadwal)
        };
        var payloadJson = EmrAntrianOutboundPayloadBuilder.SerializeReg(resolvedCmd);

        var active = _queueRepo.FindPendingOrProcessingBySource(cmd.RegId, EmrAntrianOutboundQueueModel.MessageTypeAddReg);
        if (active.HasValue)
        {
            var existing = active.Value;
            if (existing.QueueStatus == EmrAntrianOutboundQueueStatusEnum.Pending)
            {
                existing.RefreshPayload(payloadJson);
                _queueRepo.SaveChanges(existing);
            }

            return existing.QueueId;
        }

        var failed = _queueRepo.FindLatestFailedBySource(cmd.RegId, EmrAntrianOutboundQueueModel.MessageTypeAddReg);
        if (failed.HasValue)
        {
            var existingFailed = failed.Value;
            existingFailed.RefreshPayload(payloadJson);
            _queueRepo.SaveChanges(existingFailed);
            return existingFailed.QueueId;
        }

        var queue = EmrAntrianOutboundQueueModel.CreatePending(
            cmd.RegId,
            EmrAntrianOutboundQueueModel.MessageTypeAddReg,
            payloadJson,
            createdAt);
        _queueRepo.SaveChanges(queue);
        return queue.QueueId;
    }

    private string ResolveJamJadwalReal(string dokterId, string layananId, string tglBerobat, string jamJadwal)
    {
        if (_jadwalPraktekRepo is null ||
            string.IsNullOrWhiteSpace(dokterId) ||
            string.IsNullOrWhiteSpace(tglBerobat) ||
            string.IsNullOrWhiteSpace(jamJadwal))
        {
            return jamJadwal;
        }

        if (!DateOnly.TryParseExact(tglBerobat, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var tgl) &&
            !DateOnly.TryParse(tglBerobat, CultureInfo.InvariantCulture, DateTimeStyles.None, out tgl))
        {
            return jamJadwal;
        }

        var fnHari = (int)tgl.DayOfWeek + 1;
        var jamReal = _jadwalPraktekRepo.GetJamMulaiReal(dokterId, fnHari, jamJadwal, layananId);
        return string.IsNullOrWhiteSpace(jamReal) ? jamJadwal : jamReal.Trim();
    }
}
