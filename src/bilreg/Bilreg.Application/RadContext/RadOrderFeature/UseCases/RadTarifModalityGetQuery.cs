using Ardalis.GuardClauses;
using MediatR;

namespace Bilreg.Application.RadContext.RadOrderFeature.UseCases;

public record RadTarifModalityGetQuery(string TarifId) : IRequest<RadTarifModalityDto?>;

public class RadTarifModalityGetHandler : IRequestHandler<RadTarifModalityGetQuery, RadTarifModalityDto?>
{
    private readonly IRadTarifModalityDal _dal;

    public RadTarifModalityGetHandler(IRadTarifModalityDal dal)
    {
        _dal = dal;
    }

    public Task<RadTarifModalityDto?> Handle(RadTarifModalityGetQuery request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.TarifId, nameof(request.TarifId));

        return Task.FromResult(_dal.GetData(request.TarifId.Trim()));
    }
}
