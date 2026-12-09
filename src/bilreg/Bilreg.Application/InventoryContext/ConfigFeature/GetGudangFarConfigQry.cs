using MediatR;

namespace Bilreg.Application.InventoryContext.ConfigFeature;

public record GetGudangFarConfigQry(string ConfigKey) : IRequest<GudangFarConfigResponse>;

public class GetGudangFarConfigHandler : IRequestHandler<GetGudangFarConfigQry, GudangFarConfigResponse>
{
    private readonly IGudangFarConfigRepo _repo;

    public GetGudangFarConfigHandler(IGudangFarConfigRepo repo)
    {
        _repo = repo;
    }

    public Task<GudangFarConfigResponse> Handle(GetGudangFarConfigQry request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ConfigKey))
            throw new ArgumentException("ConfigKey wajib diisi.", nameof(request.ConfigKey));

        var normalizedKey = request.ConfigKey.Trim().ToUpperInvariant();
        var items = _repo.ListByKey(normalizedKey);
        var values = items.Select(x => x.ConfigValue).ToList();

        return Task.FromResult(new GudangFarConfigResponse(normalizedKey, values));
    }
}
