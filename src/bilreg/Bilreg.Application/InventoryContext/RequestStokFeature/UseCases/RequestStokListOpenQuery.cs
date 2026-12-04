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
        var list = (_requestStokRepo.ListOpen() ?? [])
            .Select(RequestStokItemDto.FromModel)
            .ToList();

        return Task.FromResult<IEnumerable<RequestStokItemDto>>(list);
    }
}
