using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.ApotekContext.ConfigFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.ApotekContext.ConfigFeature;
using Bilreg.Domain.ApotekContext.QueueFeature;
using MediatR;

namespace Bilreg.Application.ApotekContext.QueueFeature.UseCases;

public record GetPharmacyDisplaySnapshotQry(string WorkstationId) : IRequest<PharmacyDisplaySnapshotResponse>;

public class GetPharmacyDisplaySnapshotHandler : IRequestHandler<GetPharmacyDisplaySnapshotQry, PharmacyDisplaySnapshotResponse>
{
    private readonly IPharmacyWorkstationRepo _wsRepo;
    private readonly IServicePointWorkstationRepo _spwRepo;
    private readonly IPharmacyServicePointRepo _spRepo;
    private readonly IPharmacyQueueOperationRepo _opRepo;
    private readonly IApotekQueueEntryRepo _queueRepo;
    private readonly IAptConfigLocalRepo _configLocalRepo;
    private readonly ILayananRepo _layananRepo;

    public GetPharmacyDisplaySnapshotHandler(
        IPharmacyWorkstationRepo wsRepo,
        IServicePointWorkstationRepo spwRepo,
        IPharmacyServicePointRepo spRepo,
        IPharmacyQueueOperationRepo opRepo,
        IApotekQueueEntryRepo queueRepo,
        IAptConfigLocalRepo configLocalRepo,
        ILayananRepo layananRepo)
    {
        _wsRepo = wsRepo;
        _spwRepo = spwRepo;
        _spRepo = spRepo;
        _opRepo = opRepo;
        _queueRepo = queueRepo;
        _configLocalRepo = configLocalRepo;
        _layananRepo = layananRepo;
    }

    public Task<PharmacyDisplaySnapshotResponse> Handle(
        GetPharmacyDisplaySnapshotQry request,
        CancellationToken cancellationToken)
    {
        var key = PharmacyWorkstationModel.Key(request.WorkstationId);
        var ws = _wsRepo.LoadEntity(key)
            .GetValueOrThrow($"Display workstation '{request.WorkstationId}' tidak ditemukan.");

        if (!ws.Active)
            throw new InvalidOperationException($"Display workstation '{ws.WorkstationId}' sedang nonaktif.");
        if (ws.WorkstationType != WorkstationTypeEnum.Display)
            throw new InvalidOperationException($"Workstation '{ws.WorkstationId}' bukan bertipe Display.");

        var layanan = _layananRepo.LoadEntity(LayananType.Key(ws.LayananId));
        var layananName = layanan.HasValue ? layanan.Value.LayananName : ws.LayananId;

        var deviceConfig = ReadDeviceConfig(ws.WorkstationId);

        var assignedLinks = _spwRepo.ListByWorkstation(ws.WorkstationId);
        var assignedSpIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var hasIntakeAssigned = false;
        var hasHandoverAssigned = false;

        foreach (var link in assignedLinks)
        {
            assignedSpIds.Add(link.ServicePointId);
            var spOpt = _spRepo.LoadEntity(PharmacyServicePointModel.Key(link.ServicePointId));
            if (spOpt.HasValue && spOpt.Value.Active)
            {
                if (spOpt.Value.ServiceStage == ServiceStageEnum.Intake) hasIntakeAssigned = true;
                if (spOpt.Value.ServiceStage == ServiceStageEnum.Handover) hasHandoverAssigned = true;
            }
        }

        var activeEntries = _queueRepo.ListActiveByDepo(ws.LayananId);
        var entryLookup = activeEntries.ToDictionary(
            e => (AntrianId: e.AntrianId.Trim().ToUpperInvariant(), e.NoUrut),
            e => e);

        var activeCalls = _opRepo.ListActiveWorkstationCalls(ws.LayananId)
            .Where(r => r.Call.IsActive && assignedSpIds.Contains(r.Call.CalledServicePointId))
            .OrderByDescending(r => r.Call.CalledAt)
            .Select(r =>
            {
                entryLookup.TryGetValue((r.Call.AntrianId.Trim().ToUpperInvariant(), r.Call.NoUrut), out var entry);
                return new PharmacyDisplayActiveCallItem(
                    r.Workstation.WorkstationId,
                    r.Workstation.DisplayName,
                    r.Call.CalledServicePointId,
                    r.Call.AntrianId,
                    r.Call.NoUrut,
                    entry?.QueueLabel ?? string.Empty,
                    r.Call.ClaimState,
                    r.Call.AnnouncementVersion,
                    r.Call.CalledAt);
            })
            .ToList();

        var waiting = hasIntakeAssigned
            ? activeEntries
                .Where(e => e.ApotekPhase == ApotekPhaseEnum.TAKEN && assignedSpIds.Contains(e.ServicePointId))
                .OrderBy(e => e.TakenAt)
                .ThenBy(e => e.NoUrut)
                .Select(ToQueueItem)
                .ToList()
            : new List<PharmacyDisplayQueueItem>();

        var preparing = activeEntries
            .Where(e => e.ApotekPhase is ApotekPhaseEnum.PENERIMAAN or ApotekPhaseEnum.PENYIAPAN)
            .Where(e => hasHandoverAssigned || assignedSpIds.Contains(e.ServicePointId))
            .OrderBy(e => e.TakenAt)
            .ThenBy(e => e.NoUrut)
            .Select(ToQueueItem)
            .ToList();

        var readyHandover = hasHandoverAssigned
            ? activeEntries
                .Where(e => e.ApotekPhase is ApotekPhaseEnum.SIAP_SERAH or ApotekPhaseEnum.SERAH_OBAT)
                .OrderBy(e => e.PreparedAt)
                .ThenBy(e => e.NoUrut)
                .Select(ToQueueItem)
                .ToList()
            : new List<PharmacyDisplayQueueItem>();

        var summary = new PharmacyWorkstationSummaryResponse(
            ws.WorkstationId, ws.LayananId, layananName, ws.WorkstationType, ws.DisplayName, ws.Active);

        return Task.FromResult(new PharmacyDisplaySnapshotResponse(
            summary,
            deviceConfig,
            activeCalls,
            waiting,
            preparing,
            readyHandover));
    }

    private PharmacyWorkstationDeviceConfigResponse ReadDeviceConfig(string workstationId)
    {
        var audioStr = _configLocalRepo.ListByKeyWorkstation(AptConfigKeys.AudioEnabled, workstationId).FirstOrDefault()?.ConfigValue;
        var pollStr = _configLocalRepo.ListByKeyWorkstation(AptConfigKeys.PollIntervalMs, workstationId).FirstOrDefault()?.ConfigValue;
        var locStr = _configLocalRepo.ListByKeyWorkstation(AptConfigKeys.LocationName, workstationId).FirstOrDefault()?.ConfigValue;

        bool? audio = bool.TryParse(audioStr, out var a) ? a : null;
        int? poll = int.TryParse(pollStr, out var m) ? m : null;
        var loc = string.IsNullOrWhiteSpace(locStr) ? null : locStr;

        return new PharmacyWorkstationDeviceConfigResponse(null, audio, poll, loc);
    }

    private static PharmacyDisplayQueueItem ToQueueItem(ApotekQueueEntryModel e)
        => new(e.AntrianId, e.NoUrut, e.QueueLabel, e.ServicePointId, e.ApotekPhase, e.TakenAt, e.PreparedAt);
}
