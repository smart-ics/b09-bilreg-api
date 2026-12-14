using MediatR;

namespace Bilreg.Application.InventoryContext.RequestStokFeature.UseCases;

public record RequestStokListOpenQuery() : IRequest<IEnumerable<RequestStokItemDto>>;

public class RequestStokListOpenHandler
    : IRequestHandler<RequestStokListOpenQuery, IEnumerable<RequestStokItemDto>>
{
    private readonly IRequestStokRepo _requestStokRepo;

    public RequestStokListOpenHandler(IRequestStokRepo requestStokRepo)
    {
        _requestStokRepo = requestStokRepo;
    }

    public Task<IEnumerable<RequestStokItemDto>> Handle(
        RequestStokListOpenQuery request,
        CancellationToken cancellationToken)
    {
        var models = (_requestStokRepo.ListOpen() ?? []).ToList();
        if (models.Count == 0)
            return Task.FromResult<IEnumerable<RequestStokItemDto>>([]);

        var summaryMap = _requestStokRepo.ListInFlightSummary(
            models.Select(m => (m.Layanan.LayananId, m.Brg.BrgId)))
            ?? new Dictionary<(string LayananId, string BrgId), RequestStokInFlightSummary>();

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
