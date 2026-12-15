using Ardalis.GuardClauses;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.PurchaseContext.ReturBeliFeature.UseCases;

public record ReturBeliListByPeriodeQuery(string TglYmdAwal, string TglYmdAkhir)
    : IRequest<IEnumerable<ReturBeliListByPeriodeResponse>>;

public record ReturBeliListByPeriodeResponse(
    string ReturBeliId,
    string ReturBeliDate,
    string SupplierId,
    string SupplierName,
    string GudangId,
    string GudangName,
    string DoReffId,
    string AlasanRetur,
    string Kompensasi,
    string Status,
    decimal SubTotal,
    decimal TaxTotal,
    decimal Pembulatan,
    decimal GrandTotal
);

public class ReturBeliListByPeriodeHandler
    : IRequestHandler<ReturBeliListByPeriodeQuery, IEnumerable<ReturBeliListByPeriodeResponse>>
{
    private readonly IReturBeliRepo _returBeliRepo;

    public ReturBeliListByPeriodeHandler(IReturBeliRepo returBeliRepo)
    {
        _returBeliRepo = returBeliRepo;
    }

    public Task<IEnumerable<ReturBeliListByPeriodeResponse>> Handle(
        ReturBeliListByPeriodeQuery request,
        CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.TglYmdAwal);
        Guard.Against.NullOrWhiteSpace(request.TglYmdAkhir);

        var tglAwal = request.TglYmdAwal.ToDate("yyyy-MM-dd");
        var tglAkhir = request.TglYmdAkhir.ToDate("yyyy-MM-dd");
        var periode = new Periode(tglAwal, tglAkhir);

        var listReturBeli = _returBeliRepo.ListData(periode)
            .GetValueOrDefault([]);

        var response = listReturBeli.Select(x => new ReturBeliListByPeriodeResponse(
            x.ReturBeliId,
            x.ReturBeliDate.ToString("yyyy-MM-dd HH:mm:ss"),
            x.Supplier.PartnerId,
            x.Supplier.PartnerName,
            x.Gudang.LayananId,
            x.Gudang.LayananName,
            x.DoReffId,
            x.AlasanRetur,
            x.Kompensasi.ToString(),
            x.Status.ToString(),
            x.SubTotal,
            x.TaxTotal,
            x.Pembulatan,
            x.GrandTotal
        ));

        return Task.FromResult(response);
    }
}
