using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.ApotekContext.ConfigFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.ApotekContext.ConfigFeature;
using Bilreg.Domain.ApotekContext.QueueFeature;
using MediatR;

namespace Bilreg.Application.ApotekContext.QueueFeature.UseCases;

public record CreateWorkstationCmd(
    string WorkstationId,
    string LayananId,
    WorkstationTypeEnum WorkstationType,
    string DisplayName) : IRequest<PharmacyWorkstationSummaryResponse>;

public record UpdateWorkstationCmd(
    string WorkstationId,
    string LayananId,
    WorkstationTypeEnum WorkstationType,
    string DisplayName,
    bool Active) : IRequest<PharmacyWorkstationSummaryResponse>;

public record DeleteWorkstationCmd(string WorkstationId) : IRequest<Unit>;

public record ListWorkstationsQry(
    string? LayananId = null,
    WorkstationTypeEnum? Type = null,
    bool ActiveOnly = false) : IRequest<IReadOnlyList<PharmacyWorkstationSummaryResponse>>;

public record GetWorkstationQry(string WorkstationId) : IRequest<PharmacyWorkstationDetailResponse>;

public class WorkstationCommandsHandler :
    IRequestHandler<CreateWorkstationCmd, PharmacyWorkstationSummaryResponse>,
    IRequestHandler<UpdateWorkstationCmd, PharmacyWorkstationSummaryResponse>,
    IRequestHandler<DeleteWorkstationCmd, Unit>,
    IRequestHandler<ListWorkstationsQry, IReadOnlyList<PharmacyWorkstationSummaryResponse>>,
    IRequestHandler<GetWorkstationQry, PharmacyWorkstationDetailResponse>
{
    private readonly IPharmacyWorkstationRepo _wsRepo;
    private readonly IServicePointWorkstationRepo _spwRepo;
    private readonly IPharmacyServicePointRepo _spRepo;
    private readonly IPharmacyQueueOperationRepo _opRepo;
    private readonly IApotekQueueEntryRepo _queueEntryRepo;
    private readonly IAptConfigLocalRepo _configLocalRepo;
    private readonly ILayananRepo _layananRepo;

    public WorkstationCommandsHandler(
        IPharmacyWorkstationRepo wsRepo,
        IServicePointWorkstationRepo spwRepo,
        IPharmacyServicePointRepo spRepo,
        IPharmacyQueueOperationRepo opRepo,
        IApotekQueueEntryRepo queueEntryRepo,
        IAptConfigLocalRepo configLocalRepo,
        ILayananRepo layananRepo)
    {
        _wsRepo = wsRepo;
        _spwRepo = spwRepo;
        _spRepo = spRepo;
        _opRepo = opRepo;
        _queueEntryRepo = queueEntryRepo;
        _configLocalRepo = configLocalRepo;
        _layananRepo = layananRepo;
    }

    public Task<PharmacyWorkstationSummaryResponse> Handle(CreateWorkstationCmd request, CancellationToken cancellationToken)
    {
        var key = PharmacyWorkstationModel.Key(request.WorkstationId);
        if (_wsRepo.LoadEntity(key).HasValue)
            throw new InvalidOperationException($"Workstation '{key.WorkstationId}' sudah terdaftar.");

        var layanan = _layananRepo.LoadEntity(LayananType.Key(request.LayananId.Trim()));
        if (!layanan.HasValue)
            throw new KeyNotFoundException($"Layanan '{request.LayananId}' tidak ditemukan.");

        var model = PharmacyWorkstationModel.Create(
            request.WorkstationId,
            request.LayananId,
            request.WorkstationType,
            request.DisplayName);

        _wsRepo.SaveChanges(model);
        return Task.FromResult(ToSummary(model, layanan.Value.LayananName));
    }

    public Task<PharmacyWorkstationSummaryResponse> Handle(UpdateWorkstationCmd request, CancellationToken cancellationToken)
    {
        var key = PharmacyWorkstationModel.Key(request.WorkstationId);
        var existing = _wsRepo.LoadEntity(key);
        if (!existing.HasValue)
            throw new KeyNotFoundException($"Workstation '{request.WorkstationId}' tidak ditemukan.");

        var layanan = _layananRepo.LoadEntity(LayananType.Key(request.LayananId.Trim()));
        if (!layanan.HasValue)
            throw new KeyNotFoundException($"Layanan '{request.LayananId}' tidak ditemukan.");

        var model = existing.Value;
        model.Update(request.LayananId, request.WorkstationType, request.DisplayName);
        if (request.Active) model.Activate();
        else model.Deactivate();

        _wsRepo.SaveChanges(model);
        return Task.FromResult(ToSummary(model, layanan.Value.LayananName));
    }

    public Task<Unit> Handle(DeleteWorkstationCmd request, CancellationToken cancellationToken)
    {
        var key = PharmacyWorkstationModel.Key(request.WorkstationId);
        if (!_wsRepo.LoadEntity(key).HasValue)
            throw new KeyNotFoundException($"Workstation '{request.WorkstationId}' tidak ditemukan.");

        if (_wsRepo.HasActiveCall(key.WorkstationId))
            throw new InvalidOperationException($"Workstation '{key.WorkstationId}' sedang memiliki panggilan aktif dan tidak dapat dihapus.");

        _spwRepo.ReplaceByWorkstation(key.WorkstationId, []);
        _wsRepo.DeleteEntity(key);
        return Task.FromResult(Unit.Value);
    }

    public Task<IReadOnlyList<PharmacyWorkstationSummaryResponse>> Handle(ListWorkstationsQry request, CancellationToken cancellationToken)
    {
        var list = _wsRepo.ListData(request.LayananId, request.Type, request.ActiveOnly);
        var layananNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var result = new List<PharmacyWorkstationSummaryResponse>(list.Count);
        foreach (var ws in list)
        {
            if (!layananNames.TryGetValue(ws.LayananId, out var layananName))
            {
                var layanan = _layananRepo.LoadEntity(LayananType.Key(ws.LayananId));
                layananName = layanan.HasValue ? layanan.Value.LayananName : ws.LayananId;
                layananNames[ws.LayananId] = layananName;
            }
            result.Add(ToSummary(ws, layananName));
        }

        return Task.FromResult<IReadOnlyList<PharmacyWorkstationSummaryResponse>>(result);
    }

    public Task<PharmacyWorkstationDetailResponse> Handle(GetWorkstationQry request, CancellationToken cancellationToken)
    {
        var key = PharmacyWorkstationModel.Key(request.WorkstationId);
        var wsMaybe = _wsRepo.LoadEntity(key);
        if (!wsMaybe.HasValue)
            throw new KeyNotFoundException($"Workstation '{request.WorkstationId}' tidak ditemukan.");

        var ws = wsMaybe.Value;
        var layanan = _layananRepo.LoadEntity(LayananType.Key(ws.LayananId));
        var layananName = layanan.HasValue ? layanan.Value.LayananName : ws.LayananId;

        var assignedIds = _spwRepo.ListByWorkstation(ws.WorkstationId);
        var servicePoints = new List<PharmacyServicePointResponse>(assignedIds.Count);
        foreach (var link in assignedIds)
        {
            var spMaybe = _spRepo.LoadEntity(PharmacyServicePointModel.Key(link.ServicePointId));
            if (spMaybe.HasValue)
            {
                var sp = spMaybe.Value;
                servicePoints.Add(new PharmacyServicePointResponse(
                    sp.ServicePointId,
                    sp.LayananId,
                    sp.DisplayName,
                    sp.QueuePrefix,
                    sp.Active,
                    layananName,
                    sp.ServiceStage,
                    sp.IntakeScope));
            }
        }

        var deviceConfig = ReadDeviceConfig(ws.WorkstationId);

        PharmacyWorkstationActiveCallResponse? activeCall = null;
        if (ws.WorkstationType == WorkstationTypeEnum.Operator)
        {
            var callRec = _opRepo.GetWorkstationCall(ws.WorkstationId);
            if (callRec.HasValue)
            {
                var c = callRec.Value.Call;
                var queueLabel = string.Empty;
                if (c.HasActiveClaim)
                {
                    var entryMaybe = _queueEntryRepo.LoadEntity(ApotekQueueEntryModel.Key(c.AntrianId, c.NoUrut));
                    queueLabel = entryMaybe.HasValue ? entryMaybe.Value.QueueLabel : string.Empty;
                }

                activeCall = new PharmacyWorkstationActiveCallResponse(
                    c.AntrianId,
                    c.NoUrut,
                    queueLabel,
                    c.CalledServicePointId,
                    c.ClaimState,
                    c.IsActive,
                    c.AnnouncementVersion,
                    c.CalledAt,
                    c.ServiceStartedAt,
                    c.ReleasedAt,
                    c.RowVersion);
            }
        }

        return Task.FromResult(new PharmacyWorkstationDetailResponse(
            ws.WorkstationId,
            ws.LayananId,
            layananName,
            ws.WorkstationType,
            ws.DisplayName,
            ws.Active,
            servicePoints,
            deviceConfig,
            activeCall));
    }

    private PharmacyWorkstationDeviceConfigResponse ReadDeviceConfig(string workstationId)
    {
        var portStr = _configLocalRepo.ListByKeyWorkstation(AptConfigKeys.PrinterProxyPort, workstationId).FirstOrDefault()?.ConfigValue;
        var audioStr = _configLocalRepo.ListByKeyWorkstation(AptConfigKeys.AudioEnabled, workstationId).FirstOrDefault()?.ConfigValue;
        var pollStr = _configLocalRepo.ListByKeyWorkstation(AptConfigKeys.PollIntervalMs, workstationId).FirstOrDefault()?.ConfigValue;
        var locStr = _configLocalRepo.ListByKeyWorkstation(AptConfigKeys.LocationName, workstationId).FirstOrDefault()?.ConfigValue;

        int? port = int.TryParse(portStr, out var p) ? p : null;
        bool? audio = bool.TryParse(audioStr, out var a) ? a : null;
        int? poll = int.TryParse(pollStr, out var m) ? m : null;
        var loc = string.IsNullOrWhiteSpace(locStr) ? null : locStr;

        return new PharmacyWorkstationDeviceConfigResponse(port, audio, poll, loc);
    }

    private static PharmacyWorkstationSummaryResponse ToSummary(PharmacyWorkstationModel ws, string layananName)
        => new(ws.WorkstationId, ws.LayananId, layananName, ws.WorkstationType, ws.DisplayName, ws.Active);
}
