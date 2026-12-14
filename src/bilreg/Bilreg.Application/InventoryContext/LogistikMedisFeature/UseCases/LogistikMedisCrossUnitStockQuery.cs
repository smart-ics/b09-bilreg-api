using Ardalis.GuardClauses;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using MediatR;

namespace Bilreg.Application.InventoryContext.LogistikMedisFeature.UseCases;

public record LogistikMedisCrossUnitStockQuery(
    IReadOnlyList<string> BrgIds,
    string? ExcludeLayananId = null
) : IRequest<LogistikMedisCrossUnitStockResponse>;

public record LogistikMedisCrossUnitStockResponse(
    IReadOnlyList<LogistikMedisCrossUnitLayananDto> LayananList
);

public record LogistikMedisCrossUnitLayananDto(
    string LayananId,
    string LayananName,
    int AvailableItemCount,
    IReadOnlyList<LogistikMedisCrossUnitItemDto> Items
);

public record LogistikMedisCrossUnitItemDto(
    string BrgId,
    string BrgName,
    decimal TotalStok,
    string SatuanId,
    string SatuanName
);

public class LogistikMedisCrossUnitStockHandler
    : IRequestHandler<LogistikMedisCrossUnitStockQuery, LogistikMedisCrossUnitStockResponse>
{
    private readonly ILegacyStockReadPort _legacyStockReadPort;

    public LogistikMedisCrossUnitStockHandler(ILegacyStockReadPort legacyStockReadPort)
    {
        _legacyStockReadPort = legacyStockReadPort;
    }

    public Task<LogistikMedisCrossUnitStockResponse> Handle(
        LogistikMedisCrossUnitStockQuery request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));

        var normalizedBrgIds = (request.BrgIds ?? [])
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (normalizedBrgIds.Count == 0)
            return Task.FromResult(new LogistikMedisCrossUnitStockResponse([]));

        var excludeLayananId = string.IsNullOrWhiteSpace(request.ExcludeLayananId)
            ? null
            : request.ExcludeLayananId.Trim();

        var rows = _legacyStockReadPort.ListCrossUnitStockSummary(normalizedBrgIds, excludeLayananId) ?? [];

        var layananList = rows
            .Where(x => x.TotalStok > 0m)
            .GroupBy(x => x.LayananId, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var first = group.First();
                var items = group
                    .OrderBy(x => x.BrgName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(x => x.BrgId, StringComparer.OrdinalIgnoreCase)
                    .Select(x => new LogistikMedisCrossUnitItemDto(
                        BrgId: x.BrgId,
                        BrgName: x.BrgName,
                        TotalStok: x.TotalStok,
                        SatuanId: x.SatuanId,
                        SatuanName: x.SatuanName))
                    .ToList();

                var availableItemCount = items
                    .Select(x => x.BrgId)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Count();

                return new LogistikMedisCrossUnitLayananDto(
                    LayananId: first.LayananId,
                    LayananName: first.LayananName,
                    AvailableItemCount: availableItemCount,
                    Items: items);
            })
            .OrderByDescending(x => x.AvailableItemCount)
            .ThenBy(x => x.LayananName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.LayananId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Task.FromResult(new LogistikMedisCrossUnitStockResponse(layananList));
    }
}
