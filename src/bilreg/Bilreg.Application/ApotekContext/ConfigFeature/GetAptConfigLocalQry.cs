using MediatR;

namespace Bilreg.Application.ApotekContext.ConfigFeature;

public record GetAptConfigLocalQry(string ConfigKey, string WorkstationId) : IRequest<AptConfigLocalResponse>;

public class GetAptConfigLocalHandler : IRequestHandler<GetAptConfigLocalQry, AptConfigLocalResponse>
{
    private readonly IAptConfigLocalRepo _repo;

    public GetAptConfigLocalHandler(IAptConfigLocalRepo repo)
    {
        _repo = repo;
    }

    public Task<AptConfigLocalResponse> Handle(GetAptConfigLocalQry request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ConfigKey))
            throw new ArgumentException("ConfigKey wajib diisi.", nameof(request.ConfigKey));
        if (string.IsNullOrWhiteSpace(request.WorkstationId))
            throw new ArgumentException("WorkstationId wajib diisi.", nameof(request.WorkstationId));

        var normalizedKey = request.ConfigKey.Trim().ToUpperInvariant();
        var normalizedWorkstationId = request.WorkstationId.Trim();

        var items = _repo.ListByKeyWorkstation(normalizedKey, normalizedWorkstationId);
        var values = items.Select(x => x.ConfigValue).ToList();

        return Task.FromResult(new AptConfigLocalResponse(normalizedKey, normalizedWorkstationId, values));
    }
}
