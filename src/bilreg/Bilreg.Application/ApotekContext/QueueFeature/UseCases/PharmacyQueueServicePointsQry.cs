using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.ApotekContext.QueueFeature;
using MediatR;

namespace Bilreg.Application.ApotekContext.QueueFeature.UseCases;

/// <summary>
/// Query daftar titik layanan (service point) antrean layanan farmasi.
/// </summary>
public record PharmacyQueueServicePointsQry(
    string? LayananId = null,
    bool ActiveOnly = true,
    ServiceStageEnum? ServiceStage = null) : IRequest<IReadOnlyList<PharmacyServicePointResponse>>;

/// <summary>
/// Handler untuk query daftar service point layanan farmasi.
/// </summary>
public class PharmacyQueueServicePointsHandler
    : IRequestHandler<PharmacyQueueServicePointsQry, IReadOnlyList<PharmacyServicePointResponse>>
{
    private readonly IPharmacyServicePointRepo _repo;
    private readonly ILayananRepo? _layananRepo;

    public PharmacyQueueServicePointsHandler(
        IPharmacyServicePointRepo repo,
        ILayananRepo? layananRepo = null)
    {
        _repo = repo;
        _layananRepo = layananRepo;
    }

    public Task<IReadOnlyList<PharmacyServicePointResponse>> Handle(
        PharmacyQueueServicePointsQry request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<PharmacyServicePointModel> list = !string.IsNullOrWhiteSpace(request.LayananId)
            ? _repo.ListData(request.LayananId.Trim(), request.ActiveOnly)
            : _repo.ListAll(request.ActiveOnly);

        if (request.ServiceStage.HasValue)
            list = list.Where(x => x.ServiceStage == request.ServiceStage.Value).ToList();

        var layananNames = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var result = new List<PharmacyServicePointResponse>(list.Count);
        foreach (var sp in list)
        {
            string? layananName = null;
            if (!string.IsNullOrWhiteSpace(sp.LayananId) && _layananRepo is not null)
            {
                if (!layananNames.TryGetValue(sp.LayananId, out layananName))
                {
                    var layanan = _layananRepo.LoadEntity(LayananType.Key(sp.LayananId));
                    layananName = layanan.HasValue ? layanan.Value.LayananName : null;
                    layananNames[sp.LayananId] = layananName;
                }
            }

            result.Add(new PharmacyServicePointResponse(
                sp.ServicePointId,
                sp.LayananId,
                sp.DisplayName,
                sp.QueuePrefix,
                sp.Active,
                layananName,
                sp.ServiceStage,
                sp.IntakeScope));
        }

        return Task.FromResult<IReadOnlyList<PharmacyServicePointResponse>>(result);
    }
}
