using Bilreg.Domain.ApotekContext.QueueFeature;
using MediatR;

namespace Bilreg.Application.ApotekContext.QueueFeature.UseCases;

public record GetWorkstationServicePointsQry(string WorkstationId) : IRequest<WorkstationServicePointsResponse>;

public record UpdateWorkstationServicePointsCmd(
    string WorkstationId,
    IReadOnlyList<string> ServicePointIds,
    string UserId) : IRequest<WorkstationServicePointsResponse>;

public class ServicePointWorkstationHandlers :
    IRequestHandler<GetWorkstationServicePointsQry, WorkstationServicePointsResponse>,
    IRequestHandler<UpdateWorkstationServicePointsCmd, WorkstationServicePointsResponse>
{
    private readonly IPharmacyWorkstationRepo _wsRepo;
    private readonly IPharmacyServicePointRepo _spRepo;
    private readonly IServicePointWorkstationRepo _spwRepo;

    public ServicePointWorkstationHandlers(
        IPharmacyWorkstationRepo wsRepo,
        IPharmacyServicePointRepo spRepo,
        IServicePointWorkstationRepo spwRepo)
    {
        _wsRepo = wsRepo;
        _spRepo = spRepo;
        _spwRepo = spwRepo;
    }

    public Task<WorkstationServicePointsResponse> Handle(
        GetWorkstationServicePointsQry request,
        CancellationToken cancellationToken)
    {
        var key = PharmacyWorkstationModel.Key(request.WorkstationId);
        if (!_wsRepo.LoadEntity(key).HasValue)
            throw new KeyNotFoundException($"Workstation '{request.WorkstationId}' tidak ditemukan.");

        var ids = _spwRepo.ListByWorkstation(key.WorkstationId)
            .Select(x => x.ServicePointId)
            .ToList();

        return Task.FromResult(new WorkstationServicePointsResponse(key.WorkstationId, ids));
    }

    public Task<WorkstationServicePointsResponse> Handle(
        UpdateWorkstationServicePointsCmd request,
        CancellationToken cancellationToken)
    {
        var key = PharmacyWorkstationModel.Key(request.WorkstationId);
        var wsMaybe = _wsRepo.LoadEntity(key);
        if (!wsMaybe.HasValue)
            throw new KeyNotFoundException($"Workstation '{request.WorkstationId}' tidak ditemukan.");

        var ws = wsMaybe.Value;
        var rawIds = request.ServicePointIds ?? [];
        var distinctIds = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in rawIds)
        {
            if (string.IsNullOrWhiteSpace(raw))
                throw new ArgumentException("ServicePointId tidak boleh kosong.", nameof(request.ServicePointIds));
            var trimmed = raw.Trim();
            if (seen.Add(trimmed))
                distinctIds.Add(trimmed);
        }

        var now = DateTime.Now;
        var actor = string.IsNullOrWhiteSpace(request.UserId) ? "SYSTEM" : request.UserId.Trim();
        var items = new List<ServicePointWorkstationModel>(distinctIds.Count);

        for (var i = 0; i < distinctIds.Count; i++)
        {
            var spId = distinctIds[i];
            var spMaybe = _spRepo.LoadEntity(PharmacyServicePointModel.Key(spId));
            if (!spMaybe.HasValue)
                throw new KeyNotFoundException($"ServicePoint '{spId}' tidak ditemukan.");

            var sp = spMaybe.Value;
            if (!sp.Active)
                throw new InvalidOperationException($"ServicePoint '{spId}' sedang nonaktif.");

            if (!string.Equals(sp.LayananId, ws.LayananId, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(
                    $"ServicePoint '{spId}' (Layanan '{sp.LayananId}') tidak cocok dengan Workstation '{ws.WorkstationId}' (Layanan '{ws.LayananId}').");

            if (ws.WorkstationType == WorkstationTypeEnum.Kiosk && sp.ServiceStage == ServiceStageEnum.Handover)
                throw new InvalidOperationException(
                    $"Kiosk workstation '{ws.WorkstationId}' tidak dapat di-assign ke Handover ServicePoint '{spId}'.");

            items.Add(ServicePointWorkstationModel.Create(spId, ws.WorkstationId, i + 1, actor, now));
        }

        _spwRepo.ReplaceByWorkstation(ws.WorkstationId, items);

        return Task.FromResult(new WorkstationServicePointsResponse(ws.WorkstationId, distinctIds));
    }
}
