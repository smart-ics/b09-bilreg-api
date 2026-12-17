using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Domain.ChargeContext.AmbulanceFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using MediatR;

namespace Bilreg.Application.ChargeContext.AmbulanceFeature.UseCases;

public record AmbulanceListQuery() : IRequest<IEnumerable<AmbulanceGetResponse>>;

public record ListMasterAmbulanceQuery() : IRequest<IEnumerable<AmbulanceGetResponse>>;

public class AmbulanceListHandler :
    IRequestHandler<AmbulanceListQuery, IEnumerable<AmbulanceGetResponse>>,
    IRequestHandler<ListMasterAmbulanceQuery, IEnumerable<AmbulanceGetResponse>>
{
    private readonly IAmbulanceRepo _ambulanceRepo;
    private readonly IKomponenRepo _komponenRepo;

    public AmbulanceListHandler(IAmbulanceRepo ambulanceRepo, IKomponenRepo komponenRepo)
    {
        _ambulanceRepo = ambulanceRepo;
        _komponenRepo = komponenRepo;
    }

    public Task<IEnumerable<AmbulanceGetResponse>> Handle(AmbulanceListQuery request, CancellationToken cancellationToken)
    {
        return HandleInternal();
    }

    public Task<IEnumerable<AmbulanceGetResponse>> Handle(ListMasterAmbulanceQuery request, CancellationToken cancellationToken)
    {
        return HandleInternal();
    }

    private Task<IEnumerable<AmbulanceGetResponse>> HandleInternal()
    {
        var list = (_ambulanceRepo.ListData() ?? []).ToList();
        var kompKeys = list
            .SelectMany(a => a.ListKomponen)
            .Select(k => (IKomponenKey)KomponenType.Key(k.KomponenId))
            .DistinctBy(k => k.KomponenId)
            .ToList();

        var komponenNames = kompKeys.Count > 0
            ? (_komponenRepo.ListData(kompKeys) ?? []).ToDictionary(k => k.KomponenId, k => k.KomponenName)
            : new Dictionary<string, string>();

        var result = list.Select(ambulance =>
        {
            var listKomponen = ambulance.ListKomponen
                .Select(k => new AmbulanceKomponenResponse(
                    k.KomponenId,
                    komponenNames.GetValueOrDefault(k.KomponenId, string.Empty),
                    k.NilaiTarif,
                    k.IsTetap))
                .ToList();

            var listTujuan = ambulance.ListTujuan
                .Select(t => new AmbulanceTujuanResponse(t.TujuanTransportId, t.Konstanta))
                .ToList();

            return new AmbulanceGetResponse(
                ambulance.AmbulanceId,
                ambulance.AmbulanceName,
                ambulance.IsAktif,
                ambulance.Abonement,
                listKomponen,
                listTujuan);
        }).ToList();

        return Task.FromResult<IEnumerable<AmbulanceGetResponse>>(result);
    }
}
