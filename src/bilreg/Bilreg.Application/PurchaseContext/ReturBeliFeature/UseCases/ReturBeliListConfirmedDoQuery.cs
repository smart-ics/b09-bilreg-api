using MediatR;

namespace Bilreg.Application.PurchaseContext.ReturBeliFeature.UseCases;

public record ReturBeliListConfirmedDoQuery(
    string? SupplierId = null,
    string? LayananId = null,
    string? Search = null,
    string? TglAwal = null,
    string? TglAkhir = null,
    int Limit = 50
) : IRequest<IEnumerable<ReturBeliConfirmedDoResponse>>;

public record ReturBeliConfirmedDoResponse(
    string DoId,
    string DoDate,
    string SuratJalanNo,
    string PoId,
    string SupplierId,
    string SupplierName,
    string LayananId,
    string LayananName,
    string Keterangan,
    IReadOnlyList<ReturBeliConfirmedDoItemResponse> Items
);

public record ReturBeliConfirmedDoItemResponse(
    int NoUrut,
    string BrgId,
    string BrgName,
    string SatuanId,
    string SatuanName,
    string SatuanKecilId,
    string SatuanBesarId,
    int Konversi,
    decimal QtyDiterima,
    string NoBatch,
    string TglEd,
    decimal Harga,
    decimal Diskon,
    decimal HargaNetto,
    decimal TaxPercentage
);

public class ReturBeliListConfirmedDoHandler
    : IRequestHandler<ReturBeliListConfirmedDoQuery, IEnumerable<ReturBeliConfirmedDoResponse>>
{
    private readonly IReturBeliQueryDal _queryDal;

    public ReturBeliListConfirmedDoHandler(IReturBeliQueryDal queryDal)
    {
        _queryDal = queryDal;
    }

    public Task<IEnumerable<ReturBeliConfirmedDoResponse>> Handle(
        ReturBeliListConfirmedDoQuery request,
        CancellationToken cancellationToken)
    {
        var rows = _queryDal.ListConfirmedDo(
            request.SupplierId,
            request.LayananId,
            request.Search,
            request.TglAwal,
            request.TglAkhir,
            request.Limit) ?? [];

        var response = rows
            .GroupBy(x => new
            {
                x.DoId,
                x.DoDate,
                x.SuratJalanNo,
                x.PoId,
                x.SupplierId,
                x.SupplierName,
                x.LayananId,
                x.LayananName,
                x.Keterangan
            })
            .Select(g => new ReturBeliConfirmedDoResponse(
                g.Key.DoId,
                g.Key.DoDate.ToString("yyyy-MM-dd HH:mm:ss"),
                g.Key.SuratJalanNo,
                g.Key.PoId,
                g.Key.SupplierId,
                g.Key.SupplierName,
                g.Key.LayananId,
                g.Key.LayananName,
                g.Key.Keterangan,
                g.Select(i => new ReturBeliConfirmedDoItemResponse(
                    i.NoUrut,
                    i.BrgId,
                    i.BrgName,
                    i.SatuanId,
                    i.SatuanName,
                    i.SatuanKecilId,
                    i.SatuanBesarId,
                    i.Konversi,
                    i.QtyDiterima,
                    i.NoBatch,
                    i.TglEd != default && i.TglEd.Year < 3000
                        ? i.TglEd.ToString("yyyy-MM-dd")
                        : string.Empty,
                    i.Harga,
                    i.Diskon,
                    i.HargaNetto,
                    i.TaxPercentage
                )).ToList()
            ));

        return Task.FromResult(response);
    }
}
