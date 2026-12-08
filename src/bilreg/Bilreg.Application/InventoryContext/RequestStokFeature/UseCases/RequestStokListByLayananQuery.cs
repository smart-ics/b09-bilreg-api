using Ardalis.GuardClauses;
using MediatR;

namespace Bilreg.Application.InventoryContext.RequestStokFeature.UseCases;

public record RequestStokListByLayananQuery(
    string LayananId,
    bool OpenOnly = true
) : IRequest<IEnumerable<RequestStokItemDto>>;

public class RequestStokListByLayananHandler
    : IRequestHandler<RequestStokListByLayananQuery, IEnumerable<RequestStokItemDto>>
{
    private readonly IRequestStokRepo _requestStokRepo;

    public RequestStokListByLayananHandler(IRequestStokRepo requestStokRepo)
    {
        _requestStokRepo = requestStokRepo;
    }

    public Task<IEnumerable<RequestStokItemDto>> Handle(
        RequestStokListByLayananQuery request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.LayananId, nameof(request.LayananId));

        var models = (_requestStokRepo.ListByLayanan(request.LayananId.Trim(), request.OpenOnly) ?? []).ToList();
        if (models.Count == 0)
            return Task.FromResult<IEnumerable<RequestStokItemDto>>([]);

        var summaryMap = request.OpenOnly
            ? _requestStokRepo.ListInFlightSummary(models.Select(m => (m.Layanan.LayananId, m.Brg.BrgId)))
              ?? new Dictionary<(string LayananId, string BrgId), RequestStokInFlightSummary>()
            : new Dictionary<(string LayananId, string BrgId), RequestStokInFlightSummary>();

        var list = models
            .Select(model =>
            {
                summaryMap.TryGetValue((model.Layanan.LayananId, model.Brg.BrgId), out var summary);
                return RequestStokItemDto.FromModel(
                    model,
                    summary?.InTransitQty ?? 0m,
                    summary?.ActiveOrderQty ?? 0m);
            })
            .ToList();

        return Task.FromResult<IEnumerable<RequestStokItemDto>>(list);
    }
}
