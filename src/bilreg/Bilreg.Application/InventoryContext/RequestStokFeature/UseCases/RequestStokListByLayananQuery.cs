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

        var list = (_requestStokRepo.ListByLayanan(request.LayananId.Trim(), request.OpenOnly) ?? [])
            .Select(RequestStokItemDto.FromModel)
            .ToList();

        return Task.FromResult<IEnumerable<RequestStokItemDto>>(list);
    }
}
