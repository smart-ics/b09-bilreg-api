using MediatR;

namespace Bilreg.Application.ApotekContext.ConfigFeature;

public record GetLayananApotekQry : IRequest<IReadOnlyList<LayananApotekOption>>;

public class GetLayananApotekHandler : IRequestHandler<GetLayananApotekQry, IReadOnlyList<LayananApotekOption>>
{
    private readonly IAptConfigRepo _repo;

    public GetLayananApotekHandler(IAptConfigRepo repo)
    {
        _repo = repo;
    }

    public Task<IReadOnlyList<LayananApotekOption>> Handle(GetLayananApotekQry request, CancellationToken cancellationToken)
    {
        var result = _repo.ListLayananApotek();
        return Task.FromResult(result);
    }
}
