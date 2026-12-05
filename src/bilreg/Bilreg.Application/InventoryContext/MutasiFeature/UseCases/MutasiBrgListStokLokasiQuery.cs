using Ardalis.GuardClauses;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using MediatR;

namespace Bilreg.Application.InventoryContext.MutasiFeature.UseCases;

public record MutasiBrgListStokLokasiQuery(string LayananId, string? Keyword = null)
    : IRequest<IEnumerable<MutasiBrgListStokLokasiResponse>>;

public record MutasiBrgListStokLokasiResponse(
    string BrgId,
    string BrgName,
    decimal TotalStok,
    string SatuanId,
    string SatuanName,
    string GroupRekDkId,
    decimal HppDefault,
    IReadOnlyList<MutasiBrgStokBatchResponse> Batches
);

public record MutasiBrgStokBatchResponse(
    string NoBatch,
    string TglEd,
    decimal QtySisa,
    decimal Hpp
);

public class MutasiBrgListStokLokasiHandler
    : IRequestHandler<MutasiBrgListStokLokasiQuery, IEnumerable<MutasiBrgListStokLokasiResponse>>
{
    private readonly ILegacyStockReadPort _legacyStockReadPort;

    public MutasiBrgListStokLokasiHandler(ILegacyStockReadPort legacyStockReadPort)
    {
        _legacyStockReadPort = legacyStockReadPort;
    }

    public Task<IEnumerable<MutasiBrgListStokLokasiResponse>> Handle(
        MutasiBrgListStokLokasiQuery request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.LayananId, nameof(request.LayananId));

        var rows = _legacyStockReadPort.ListLocationStockItems(request.LayananId) ?? [];

        var groupedByBrg = rows
            .Where(x => x.QtySisa > 0)
            .GroupBy(x => x.BrgId.Trim());

        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var kw = request.Keyword.Trim();
            groupedByBrg = groupedByBrg.Where(g =>
            {
                var first = g.First();
                return first.BrgName.Trim().Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                       g.Key.Contains(kw, StringComparison.OrdinalIgnoreCase);
            });
        }

        var response = groupedByBrg.Select(group =>
        {
            var first = group.First();
            var hppDefault = group.FirstOrDefault(b => b.Hpp > 0)?.Hpp ?? first.Hpp;
            var totalStok = group.Sum(b => b.QtySisa);

            var batches = group
                .OrderBy(b => b.TglEd)
                .Select(b => new
                {
                    NoBatch = b.NoBatch?.Trim() ?? string.Empty,
                    TglEdDate = b.TglEd,
                    TglEd = b.TglEd == default || b.TglEd.Year >= 3000 ? string.Empty : b.TglEd.ToString("yyyy-MM-dd"),
                    b.QtySisa,
                    b.Hpp
                })
                .GroupBy(b => (b.NoBatch, b.TglEd))
                .OrderBy(g => g.Min(b => b.TglEdDate))
                .Select(g => new MutasiBrgStokBatchResponse(
                    g.Key.NoBatch,
                    g.Key.TglEd,
                    g.Sum(b => b.QtySisa),
                    g.FirstOrDefault(b => b.Hpp > 0)?.Hpp ?? hppDefault
                )).ToList();

            return new MutasiBrgListStokLokasiResponse(
                group.Key,
                first.BrgName.Trim(),
                totalStok,
                first.SatuanId.Trim(),
                first.SatuanName.Trim(),
                first.GroupRekDkId.Trim(),
                hppDefault,
                batches);
        });

        return Task.FromResult(response);
    }
}
