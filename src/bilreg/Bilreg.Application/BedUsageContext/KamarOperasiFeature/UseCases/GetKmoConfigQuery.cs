using MediatR;

namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;

/// <summary>Query to retrieve KMO screen configuration, effective values, active services, and fallback metadata.</summary>
public sealed record GetKmoConfigQuery : IRequest<KmoConfigResponse>;

public sealed class GetKmoConfigHandler : IRequestHandler<GetKmoConfigQuery, KmoConfigResponse>
{
    private readonly IKmoConfigResolver _resolver;

    public GetKmoConfigHandler(IKmoConfigResolver resolver)
    {
        _resolver = resolver;
    }

    public Task<KmoConfigResponse> Handle(GetKmoConfigQuery request, CancellationToken cancellationToken)
        => Task.FromResult(_resolver.ResolveAll());
}
