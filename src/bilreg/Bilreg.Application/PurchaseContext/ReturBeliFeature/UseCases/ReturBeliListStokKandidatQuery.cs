using Ardalis.GuardClauses;
using MediatR;

namespace Bilreg.Application.PurchaseContext.ReturBeliFeature.UseCases;

public record ReturBeliListStokKandidatQuery(
    string LayananId,
    string? Search = null,
    int Limit = 100
) : IRequest<IEnumerable<ReturBeliListStokKandidatResponse>>;

public record ReturBeliListStokKandidatResponse(
    string BrgId,
    string BrgName,
    string SatuanKecilId,
    string SatuanKecilName,
    string SatuanBesarId,
    string SatuanBesarName,
    int Konversi,
    string DoReffId,
    string SuratJalanNo,
    string NoBatch,
    string TglEd,
    decimal QtySisa,
    decimal Hpp
);

public class ReturBeliListStokKandidatHandler
    : IRequestHandler<ReturBeliListStokKandidatQuery, IEnumerable<ReturBeliListStokKandidatResponse>>
{
    private readonly IReturBeliQueryDal _queryDal;

    public ReturBeliListStokKandidatHandler(IReturBeliQueryDal queryDal)
    {
        _queryDal = queryDal;
    }

    public Task<IEnumerable<ReturBeliListStokKandidatResponse>> Handle(
        ReturBeliListStokKandidatQuery request,
        CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.LayananId);

        var items = _queryDal.ListStokKandidat(request.LayananId.Trim(), request.Search, request.Limit) ?? [];

        var response = items.Select(x => new ReturBeliListStokKandidatResponse(
            x.BrgId,
            x.BrgName,
            x.SatuanKecilId,
            x.SatuanKecilName,
            x.SatuanBesarId,
            x.SatuanBesarName,
            x.Konversi,
            x.DoReffId,
            x.SuratJalanNo,
            x.NoBatch,
            x.TglEd != default && x.TglEd.Year < 3000
                ? x.TglEd.ToString("yyyy-MM-dd")
                : string.Empty,
            x.QtySisa,
            x.Hpp
        ));

        return Task.FromResult(response);
    }
}
