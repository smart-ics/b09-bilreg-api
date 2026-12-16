using MediatR;

namespace Bilreg.Application.LabContext.ConfigFeature;

public record GetLabConfigQry(string ConfigKey) : IRequest<LabConfigResponse>;

public class GetLabConfigHandler : IRequestHandler<GetLabConfigQry, LabConfigResponse>
{
    private readonly ILabConfigRepo _repo;

    public GetLabConfigHandler(ILabConfigRepo repo)
    {
        _repo = repo;
    }

    public Task<LabConfigResponse> Handle(GetLabConfigQry request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ConfigKey))
            throw new ArgumentException("ConfigKey wajib diisi.", nameof(request.ConfigKey));

        var normalizedKey = request.ConfigKey.Trim().ToUpperInvariant();
        var items = _repo.ListByKey(normalizedKey);
        var values = items.Select(x => x.ConfigValue).ToList();

        return Task.FromResult(new LabConfigResponse(normalizedKey, values));
    }
}
