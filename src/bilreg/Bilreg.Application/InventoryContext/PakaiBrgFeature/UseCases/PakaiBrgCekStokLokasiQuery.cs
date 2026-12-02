using Ardalis.GuardClauses;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Domain.BrgContext.BrgFeature;
using MediatR;

namespace Bilreg.Application.InventoryContext.PakaiBrgFeature.UseCases;

public record PakaiBrgCekStokLokasiQuery(string LayananId, IReadOnlyList<string> BrgIds)
    : IRequest<IReadOnlyList<PakaiBrgCekStokLokasiResponse>>;

public record PakaiBrgCekStokLokasiResponse(
    string BrgId,
    decimal TotalStok,
    string SatuanKecilId,
    string SatuanKecilName);

public class PakaiBrgCekStokLokasiHandler
    : IRequestHandler<PakaiBrgCekStokLokasiQuery, IReadOnlyList<PakaiBrgCekStokLokasiResponse>>
{
    private readonly ILegacyStockReadPort _legacyStockReadPort;
    private readonly IBrgRepo _brgRepo;

    public PakaiBrgCekStokLokasiHandler(
        ILegacyStockReadPort legacyStockReadPort,
        IBrgRepo brgRepo)
    {
        _legacyStockReadPort = legacyStockReadPort;
        _brgRepo = brgRepo;
    }

    public Task<IReadOnlyList<PakaiBrgCekStokLokasiResponse>> Handle(
        PakaiBrgCekStokLokasiQuery request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.LayananId, nameof(request.LayananId));

        var layananId = request.LayananId.Trim();
        var uniqueBrgIds = (request.BrgIds ?? [])
            .Select(x => (x ?? string.Empty).Trim())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (uniqueBrgIds.Count == 0)
        {
            return Task.FromResult<IReadOnlyList<PakaiBrgCekStokLokasiResponse>>([]);
        }

        var result = new List<PakaiBrgCekStokLokasiResponse>(uniqueBrgIds.Count);
        foreach (var brgId in uniqueBrgIds)
        {
            var balances = _legacyStockReadPort.ListBalancesAtLocation(brgId, layananId) ?? [];
            var totalStok = balances.Where(b => b.QtySisa > 0).Sum(b => b.QtySisa);

            var brgMaybe = _brgRepo.LoadEntity(new BrgKey(brgId));
            var satuanKecilId = brgMaybe.Match(
                onSome: b => b.SatuanKecil?.SatuanId ?? string.Empty,
                onNone: () => string.Empty);
            var satuanKecilName = brgMaybe.Match(
                onSome: b => b.SatuanKecil?.SatuanName ?? string.Empty,
                onNone: () => string.Empty);

            result.Add(new PakaiBrgCekStokLokasiResponse(
                brgId,
                totalStok,
                satuanKecilId,
                satuanKecilName));
        }

        return Task.FromResult<IReadOnlyList<PakaiBrgCekStokLokasiResponse>>(result);
    }
}
