using Bilreg.Application.ChargeContext.TindakanFeature;
using MediatR;

namespace Bilreg.Application.ChargeContext.AmbulanceFeature.UseCases;

public record KomponenLookupQuery() : IRequest<IEnumerable<KomponenLookupResponse>>;

public record KomponenLookupResponse(
    string DetilTarifId,
    string DetilTarifName);

public class KomponenLookupHandler : IRequestHandler<KomponenLookupQuery, IEnumerable<KomponenLookupResponse>>
{
    private readonly IKomponenRepo _komponenRepo;

    public KomponenLookupHandler(IKomponenRepo komponenRepo)
    {
        _komponenRepo = komponenRepo;
    }

    public Task<IEnumerable<KomponenLookupResponse>> Handle(KomponenLookupQuery request, CancellationToken cancellationToken)
    {
        var list = _komponenRepo.ListData() ?? [];
        var result = list
            .Select(k => new KomponenLookupResponse(k.KomponenId, k.KomponenName))
            .OrderBy(k => k.DetilTarifId)
            .ToList();

        return Task.FromResult<IEnumerable<KomponenLookupResponse>>(result);
    }
}
