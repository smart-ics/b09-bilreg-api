using Bilreg.Application.AdmisiContext.AntrianFeature;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.ApotekContext.Shared;
using Bilreg.Domain.AdmisiContext.AntrianFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.ApotekContext.QueueFeature;
using Bilreg.Domain.Shared.Helpers;
using MediatR;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.ApotekContext.QueueFeature.UseCases;

/// <summary>
/// Command intake tiket antrean farmasi dari mesin kiosk mandiri atau pemanggil terprogram.
/// </summary>
public record PharmacyQueueIntakeCmd(
    string ServicePointId = "",
    string LayananId = "",
    string RegId = "",
    string UserId = "KIOSK",
    string WorkstationId = "") : IRequest<PharmacyQueueIntakeResponse>
{
    public PharmacyQueueIntakeCmd(PharmacyQueueIntakeReq req)
        : this(
            ServicePointId: req.ServicePointId ?? "",
            LayananId: req.LayananId ?? "",
            RegId: req.RegId ?? "",
            UserId: string.IsNullOrWhiteSpace(req.UserId) ? "KIOSK" : req.UserId,
            WorkstationId: req.WorkstationId ?? "")
    {
    }
}

/// <summary>
/// Handler untuk use case alokasi on-demand tiket antrean farmasi.
/// Resolusi target ServicePoint dilakukan secara dinamis berdasarkan Workstation Kiosk dan IntakeScope.
/// </summary>
public class PharmacyQueueIntakeHandler : IRequestHandler<PharmacyQueueIntakeCmd, PharmacyQueueIntakeResponse>
{
    private readonly IPharmacyServicePointRepo _servicePoints;
    private readonly IApotekQueueEntryRepo _queueEntries;
    private readonly IAntrianRepo _antrianRepo;
    private readonly IAntrianFactory _antrianFactory;
    private readonly ISequencer _sequencer;
    private readonly IPharmacyQueuePublisher _publisher;
    private readonly ITglJamProvider _clock;
    private readonly IAptAuthorizationPolicy _auth;
    private readonly IRegRepo? _regRepo;
    private readonly IPharmacyWorkstationRepo? _workstations;
    private readonly IServicePointWorkstationRepo? _spWorkstations;

    public PharmacyQueueIntakeHandler(
        IPharmacyServicePointRepo servicePoints,
        IApotekQueueEntryRepo queueEntries,
        IAntrianRepo antrianRepo,
        IAntrianFactory antrianFactory,
        ISequencer sequencer,
        IPharmacyQueuePublisher publisher,
        ITglJamProvider clock,
        IAptAuthorizationPolicy auth,
        IRegRepo? regRepo = null,
        IPharmacyWorkstationRepo? workstations = null,
        IServicePointWorkstationRepo? spWorkstations = null)
    {
        _servicePoints = servicePoints;
        _queueEntries = queueEntries;
        _antrianRepo = antrianRepo;
        _antrianFactory = antrianFactory;
        _sequencer = sequencer;
        _publisher = publisher;
        _clock = clock;
        _auth = auth;
        _regRepo = regRepo;
        _workstations = workstations;
        _spWorkstations = spWorkstations;
    }

    public async Task<PharmacyQueueIntakeResponse> Handle(
        PharmacyQueueIntakeCmd request,
        CancellationToken cancellationToken)
    {
        _auth.AssertCommandAllowed(nameof(PharmacyQueueIntakeCmd), request.UserId);

        RegModel? reg = null;
        if (!string.IsNullOrWhiteSpace(request.RegId))
        {
            var regKey = RegModel.Key(request.RegId.Trim());
            reg = _regRepo.LoadEntity(regKey)
                .GetValueOrThrow($"Registrasi '{request.RegId}' tidak ditemukan.");
        }

        var (candidateIntakePoints, effectiveLayananId) = ResolveCandidateIntakePoints(request);
        var servicePoint = SelectTargetServicePoint(candidateIntakePoints, reg, request.ServicePointId);

        if (!servicePoint.Active)
            throw new InvalidOperationException($"Pharmacy service point '{servicePoint.ServicePointId}' is not active.");
        if (servicePoint.ServiceStage != ServiceStageEnum.Intake)
            throw new InvalidOperationException($"Pharmacy service point '{servicePoint.ServicePointId}' is not an Intake service point.");

        var occurredAt = _clock.Now;
        var businessDate = DateOnly.FromDateTime(occurredAt);

        var reference = new ServicePointType(servicePoint.ServicePointId, servicePoint.DisplayName);
        var sequenceTag = AntrianModel.GenSequenceTag(businessDate, TimeOnly.MinValue, reference);

        var queue = ResolveOrCreateQueue(servicePoint, businessDate, sequenceTag);

        PharmacyQueueIntakeResponse response;
        try
        {
            response = CommitIntake(queue, servicePoint, sequenceTag, occurredAt, reg, request.UserId);
        }
        catch (AdmissionQueueSessionRaceException)
        {
            var winner = ReloadWinnerSession(businessDate, sequenceTag);
            response = CommitIntake(winner, servicePoint, sequenceTag, occurredAt, reg, request.UserId);
        }

        var broadcastLayanan = !string.IsNullOrWhiteSpace(servicePoint.LayananId)
            ? servicePoint.LayananId
            : effectiveLayananId;

        await _publisher.PublishWorklistRefresh(broadcastLayanan, cancellationToken);
        return response;
    }

    private (IReadOnlyList<PharmacyServicePointModel> Candidates, string LayananId) ResolveCandidateIntakePoints(
        PharmacyQueueIntakeCmd request)
    {
        if (!string.IsNullOrWhiteSpace(request.WorkstationId))
        {
            if (_workstations is null || _spWorkstations is null)
                throw new InvalidOperationException("Workstation repositories are not configured.");

            var wsId = request.WorkstationId.Trim();
            var ws = _workstations.LoadEntity(PharmacyWorkstationModel.Key(wsId))
                .GetValueOrThrow($"Workstation '{wsId}' tidak ditemukan.");

            if (!ws.Active)
                throw new InvalidOperationException($"Workstation '{wsId}' sedang nonaktif.");
            if (ws.WorkstationType != WorkstationTypeEnum.Kiosk)
                throw new InvalidOperationException($"Workstation '{wsId}' bukan bertipe Kiosk.");

            var assigned = _spWorkstations.ListByWorkstation(ws.WorkstationId);
            var candidates = new List<PharmacyServicePointModel>();
            foreach (var link in assigned)
            {
                var spOpt = _servicePoints.LoadEntity(PharmacyServicePointModel.Key(link.ServicePointId));
                if (spOpt.HasValue &&
                    spOpt.Value.Active &&
                    spOpt.Value.ServiceStage == ServiceStageEnum.Intake &&
                    string.Equals(spOpt.Value.LayananId, ws.LayananId, StringComparison.OrdinalIgnoreCase))
                {
                    candidates.Add(spOpt.Value);
                }
            }

            if (candidates.Count == 0)
                throw new InvalidOperationException($"Kiosk '{wsId}' belum memiliki ServicePoint Intake aktif.");

            return (candidates, ws.LayananId);
        }

        // Programmatic caller without WorkstationId
        if (!string.IsNullOrWhiteSpace(request.ServicePointId))
        {
            var explicitSp = _servicePoints.LoadEntity(PharmacyServicePointModel.Key(request.ServicePointId.Trim()))
                .GetValueOrThrow($"Pharmacy service point '{request.ServicePointId}' not found");
            return ([explicitSp], explicitSp.LayananId);
        }

        var layananId = request.LayananId?.Trim() ?? string.Empty;
        var list = !string.IsNullOrWhiteSpace(layananId)
            ? _servicePoints.ListData(layananId, activeOnly: true)
            : _servicePoints.ListAll(activeOnly: true);

        var intakePoints = list
            .Where(sp => sp.Active && sp.ServiceStage == ServiceStageEnum.Intake)
            .ToList();

        if (intakePoints.Count == 0)
            throw new InvalidOperationException("Tidak ada ServicePoint Intake aktif yang tersedia.");

        return (intakePoints, layananId);
    }

    private static PharmacyServicePointModel SelectTargetServicePoint(
        IReadOnlyList<PharmacyServicePointModel> candidates,
        RegModel? reg,
        string? requestedServicePointId)
    {
        if (reg is not null)
        {
            var targetScope = IsBpjs(reg) ? IntakeScopeEnum.Bpjs : IntakeScopeEnum.Umum;
            return candidates.FirstOrDefault(sp => sp.IntakeScope == targetScope)
                ?? candidates.FirstOrDefault(sp => sp.IntakeScope == IntakeScopeEnum.All)
                ?? throw new InvalidOperationException($"Tidak ada ServicePoint Intake aktif untuk scope '{targetScope}'.");
        }

        if (!string.IsNullOrWhiteSpace(requestedServicePointId))
        {
            var id = requestedServicePointId.Trim();
            return candidates.FirstOrDefault(sp => string.Equals(sp.ServicePointId, id, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"ServicePoint '{id}' tidak termasuk dalam cakupan Kiosk ini.");
        }

        return candidates.FirstOrDefault(sp => sp.IntakeScope == IntakeScopeEnum.Umum)
            ?? candidates.FirstOrDefault(sp => sp.IntakeScope == IntakeScopeEnum.All)
            ?? candidates.FirstOrDefault()
            ?? throw new InvalidOperationException("Tidak ada ServicePoint Intake aktif yang tersedia.");
    }

    private static bool IsBpjs(RegModel reg)
    {
        if (reg.TipeJaminan is null)
            return false;

        var id = reg.TipeJaminan.TipeJaminanId?.Trim() ?? string.Empty;
        var name = reg.TipeJaminan.TipeJaminanName?.Trim() ?? string.Empty;

        if (id == "1" || id.Contains("BPJS", StringComparison.OrdinalIgnoreCase))
            return true;

        if (name.Contains("BPJS", StringComparison.OrdinalIgnoreCase))
            return true;

        return false;
    }

    private AntrianModel ResolveOrCreateQueue(
        PharmacyServicePointModel servicePoint,
        DateOnly businessDate,
        string sequenceTag)
    {
        var existingView = _antrianRepo.ListData(businessDate)
            .FirstOrDefault(x => x.SequenceTag == sequenceTag);

        if (existingView is not null)
            return _antrianRepo.LoadEntity(existingView).Value;

        var reference = new ServicePointType(servicePoint.ServicePointId, servicePoint.DisplayName);
        return _antrianFactory.Create(reference, businessDate);
    }

    private AntrianModel ReloadWinnerSession(DateOnly businessDate, string sequenceTag)
    {
        var winnerView = _antrianRepo.ListData(businessDate)
            .FirstOrDefault(x => x.SequenceTag == sequenceTag)
            ?? throw new AdmissionQueueConcurrencyException(
                $"Daily queue session for '{sequenceTag}' was created concurrently but could not be reloaded.");

        return _antrianRepo.LoadEntity(winnerView)
            .GetValueOrThrow($"Admission queue session '{winnerView.AntrianId}' not found after concurrent create.");
    }

    private PharmacyQueueIntakeResponse CommitIntake(
        AntrianModel queue,
        PharmacyServicePointModel servicePoint,
        string sequenceTag,
        DateTime occurredAt,
        RegModel? reg,
        string userId)
    {
        var genericEntry = queue.AddEntry(occurredAt);

        var regId = reg?.RegId ?? string.Empty;
        var pasienId = reg?.Pasien?.PasienId ?? string.Empty;

        var aptEntry = ApotekQueueEntryModel.Create(
            queue.AntrianId,
            genericEntry.NoUrut,
            servicePoint.ServicePointId,
            servicePoint.QueuePrefix,
            occurredAt,
            regId: regId,
            pasienId: pasienId);

        using (var trans = TransHelper.NewScope())
        {
            _antrianRepo.SaveNewEntry(queue, genericEntry);
            _queueEntries.Save(aptEntry);
            trans.Complete();
        }

        var waitingAheadCount = _queueEntries.ListByPhase(servicePoint.LayananId, ApotekPhaseEnum.TAKEN)
            .Count(x => x.ServicePointId == servicePoint.ServicePointId && x.NoUrut < aptEntry.NoUrut);

        return new PharmacyQueueIntakeResponse(
            AntrianId: queue.AntrianId,
            NoUrut: aptEntry.NoUrut,
            QueueLabel: aptEntry.QueueLabel,
            ServicePointId: servicePoint.ServicePointId,
            ServicePointName: servicePoint.DisplayName,
            QueuePrefix: servicePoint.QueuePrefix,
            ApotekPhase: aptEntry.ApotekPhase,
            TakenAt: aptEntry.TakenAt,
            WaitingAheadCount: waitingAheadCount,
            PatientName: reg?.Pasien?.PasienName ?? string.Empty,
            MedicalRecordNo: pasienId,
            Penjamin: reg?.TipeJaminan?.TipeJaminanName ?? string.Empty,
            RegId: regId);
    }
}
