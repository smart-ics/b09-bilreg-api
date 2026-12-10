using MediatR;

namespace Bilreg.Application.InventoryContext.ConfigFeature;

public record GetLayananGudangQry : IRequest<IReadOnlyList<LayananGudangOption>>;

public class GetLayananGudangHandler : IRequestHandler<GetLayananGudangQry, IReadOnlyList<LayananGudangOption>>
{
    private readonly IGudangFarConfigRepo _repo;

    public GetLayananGudangHandler(IGudangFarConfigRepo repo)
    {
        _repo = repo;
    }

    public Task<IReadOnlyList<LayananGudangOption>> Handle(GetLayananGudangQry request, CancellationToken cancellationToken)
    {
        var result = _repo.ListLayananGudang();
        return Task.FromResult(result);
    }
}
