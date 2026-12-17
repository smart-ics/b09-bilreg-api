using Ardalis.GuardClauses;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Domain.ChargeContext.AmbulanceFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using MediatR;

namespace Bilreg.Application.ChargeContext.AmbulanceFeature.UseCases;

public record AmbulanceGetQuery(string AmbulanceId) : IRequest<AmbulanceGetResponse>, IAmbulanceKey;

public record AmbulanceGetResponse(
    string AmbulanceId,
    string AmbulanceName,
    bool IsAktif,
    decimal Abonement,
    IEnumerable<AmbulanceKomponenResponse> ListKomponen,
    IEnumerable<AmbulanceTujuanResponse> ListTujuan);

public record AmbulanceKomponenResponse(
    string DetilTarifId,
    string DetilTarifName,
    decimal Tarif,
    bool IsTetap);

public record AmbulanceTujuanResponse(
    string TujuanTransportId,
    decimal Konstanta);

public class AmbulanceGetHandler : IRequestHandler<AmbulanceGetQuery, AmbulanceGetResponse>
{
    private readonly IAmbulanceRepo _ambulanceRepo;
    private readonly IKomponenRepo _komponenRepo;

    public AmbulanceGetHandler(IAmbulanceRepo ambulanceRepo, IKomponenRepo komponenRepo)
    {
        _ambulanceRepo = ambulanceRepo;
        _komponenRepo = komponenRepo;
    }

    public Task<AmbulanceGetResponse> Handle(AmbulanceGetQuery request, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.AmbulanceId, nameof(request.AmbulanceId));

        var ambulance = _ambulanceRepo.LoadEntity(request).Match(
            onSome: x => x,
            onNone: () => throw new KeyNotFoundException($"Ambulans dengan id '{request.AmbulanceId}' tidak ditemukan."));

        var kompKeys = ambulance.ListKomponen
            .Select(k => (IKomponenKey)KomponenType.Key(k.KomponenId))
            .DistinctBy(k => k.KomponenId)
            .ToList();

        var komponenNames = kompKeys.Count > 0
            ? (_komponenRepo.ListData(kompKeys) ?? []).ToDictionary(k => k.KomponenId, k => k.KomponenName)
            : new Dictionary<string, string>();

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

        var response = new AmbulanceGetResponse(
            ambulance.AmbulanceId,
            ambulance.AmbulanceName,
            ambulance.IsAktif,
            ambulance.Abonement,
            listKomponen,
            listTujuan);

        return Task.FromResult(response);
    }
}
