using MediatR;

namespace Bilreg.Application.ApotekContext.ConfigFeature;

public record GetAptConfigQry(string ConfigKey) : IRequest<AptConfigResponse>;

public class GetAptConfigHandler : IRequestHandler<GetAptConfigQry, AptConfigResponse>
{
    private readonly IAptConfigRepo _repo;

    public GetAptConfigHandler(IAptConfigRepo repo)
    {
        _repo = repo;
    }

    public Task<AptConfigResponse> Handle(GetAptConfigQry request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ConfigKey))
            throw new ArgumentException("ConfigKey wajib diisi.", nameof(request.ConfigKey));

        var normalizedKey = request.ConfigKey.Trim().ToUpperInvariant();
        var items = _repo.ListByKey(normalizedKey);
        var values = items.Select(x => x.ConfigValue).ToList();

        return Task.FromResult(new AptConfigResponse(normalizedKey, values));
    }
}
