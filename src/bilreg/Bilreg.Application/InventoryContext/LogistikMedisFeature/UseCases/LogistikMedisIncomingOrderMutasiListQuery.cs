using Ardalis.GuardClauses;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using Bilreg.Domain.Shared.Helpers;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.InventoryContext.LogistikMedisFeature.UseCases;

public record LogistikMedisIncomingOrderMutasiListQuery(
    string LayananTujuanId,
    string TglYmd1,
    string TglYmd2
) : IRequest<LogistikMedisIncomingOrderMutasiListResponse>;

public record LogistikMedisIncomingOrderMutasiListResponse(
    IReadOnlyList<LogistikMedisIncomingOrderMutasiDto> ActiveQueue,
    IReadOnlyList<LogistikMedisIncomingOrderMutasiDto> HistoryList
);

public record LogistikMedisIncomingOrderMutasiDto(
    string OrderMutasiId,
    string OrderMutasiDate,
    string State,
    string Priority,
    string LayananOrderId,
    string LayananOrderName,
    string LayananTujuanId,
    string LayananTujuanName,
    string OrderNote,
    string DecisionReason,
    string CrtUser,
    int TotalItem,
    decimal TotalQty,
    decimal TotalQtyTerpenuhi,
    decimal TotalSisaBackorder,
    IReadOnlyList<LogistikMedisIncomingOrderMutasiItemDto> ListItem
);

public record LogistikMedisIncomingOrderMutasiItemDto(
    int NoUrut,
    string BrgId,
    string BrgName,
    decimal Qty,
    decimal QtyTerpenuhi,
    decimal SisaBackorder,
    decimal StokTersediaPenyedia,
    string SatuanId,
    string SatuanName
);

public class LogistikMedisIncomingOrderMutasiListHandler
    : IRequestHandler<LogistikMedisIncomingOrderMutasiListQuery, LogistikMedisIncomingOrderMutasiListResponse>
{
    private readonly ILogistikMedisBffDal _bffDal;

    public LogistikMedisIncomingOrderMutasiListHandler(ILogistikMedisBffDal bffDal)
    {
        _bffDal = bffDal;
    }

    public Task<LogistikMedisIncomingOrderMutasiListResponse> Handle(
        LogistikMedisIncomingOrderMutasiListQuery request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.LayananTujuanId, nameof(request.LayananTujuanId));
        Guard.Against.InvalidDateFormat(request.TglYmd1, nameof(request.TglYmd1));
        Guard.Against.InvalidDateFormat(request.TglYmd2, nameof(request.TglYmd2));

        var layananTujuanId = request.LayananTujuanId.Trim();
        var tgl1 = request.TglYmd1.ToDate("yyyy-MM-dd").Date;
        var tgl2 = request.TglYmd2.ToDate("yyyy-MM-dd").Date.AddDays(1).AddSeconds(-1);

        var activeHeaders = (_bffDal.ListIncomingOrderMutasiActive(layananTujuanId) ?? [])
            .Where(x => x.State is OrderMutasiStateEnum.Approved or OrderMutasiStateEnum.PartiallyFulfilled)
            .OrderByDescending(x => x.Priority == OrderMutasiPriorityEnum.Cito)
            .ThenBy(x => x.OrderMutasiDate)
            .ToList();

        var historyHeaders = (_bffDal.ListIncomingOrderMutasiHistory(layananTujuanId, tgl1, tgl2) ?? [])
            .Where(x => x.State is OrderMutasiStateEnum.Completed or OrderMutasiStateEnum.ForceClosed)
            .OrderByDescending(x => x.OrderMutasiDate)
            .ToList();

        if (activeHeaders.Count == 0 && historyHeaders.Count == 0)
        {
            return Task.FromResult(new LogistikMedisIncomingOrderMutasiListResponse([], []));
        }

        var allIds = activeHeaders
            .Concat(historyHeaders)
            .Select(x => x.OrderMutasiId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var itemsLookup = (_bffDal.ListOrderMutasiItems(allIds) ?? [])
            .ToLookup(x => x.OrderMutasiId, StringComparer.OrdinalIgnoreCase);

        var stokByBrg = (_bffDal.ListStokSaldoBatch([layananTujuanId]) ?? [])
            .GroupBy(x => x.BrgId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.QtySisa), StringComparer.OrdinalIgnoreCase);

        var activeQueue = activeHeaders
            .Select(h => MapHeader(h, itemsLookup[h.OrderMutasiId], stokByBrg))
            .Where(x => x.TotalSisaBackorder > 0m)
            .ToList();

        var historyList = historyHeaders
            .Select(h => MapHeader(h, itemsLookup[h.OrderMutasiId], stokByBrg))
            .ToList();

        return Task.FromResult(new LogistikMedisIncomingOrderMutasiListResponse(activeQueue, historyList));
    }

    private static LogistikMedisIncomingOrderMutasiDto MapHeader(
        LogistikMedisOrderMutasiHeaderRowDto h,
        IEnumerable<LogistikMedisOrderMutasiItemRowDto> rawItems,
        IReadOnlyDictionary<string, decimal> stokByBrg)
    {
        var listItem = rawItems
            .OrderBy(i => i.NoUrut)
            .Select(i =>
            {
                var sisaBackorder = Math.Max(0m, i.Qty - i.QtyTerpenuhi);
                var stokTersedia = stokByBrg.GetValueOrDefault(i.BrgId, 0m);
                return new LogistikMedisIncomingOrderMutasiItemDto(
                    NoUrut: i.NoUrut,
                    BrgId: i.BrgId,
                    BrgName: i.BrgName,
                    Qty: i.Qty,
                    QtyTerpenuhi: i.QtyTerpenuhi,
                    SisaBackorder: sisaBackorder,
                    StokTersediaPenyedia: stokTersedia,
                    SatuanId: i.SatuanId,
                    SatuanName: i.SatuanName);
            })
            .ToList();

        return new LogistikMedisIncomingOrderMutasiDto(
            OrderMutasiId: h.OrderMutasiId,
            OrderMutasiDate: h.OrderMutasiDate.ToString("yyyy-MM-dd HH:mm:ss"),
            State: h.State.ToString(),
            Priority: h.Priority.ToString(),
            LayananOrderId: h.LayananOrderId,
            LayananOrderName: h.LayananOrderName,
            LayananTujuanId: h.LayananTujuanId,
            LayananTujuanName: h.LayananTujuanName,
            OrderNote: h.OrderNote ?? string.Empty,
            DecisionReason: h.DecisionReason ?? string.Empty,
            CrtUser: h.CrtUser ?? string.Empty,
            TotalItem: listItem.Count,
            TotalQty: listItem.Sum(x => x.Qty),
            TotalQtyTerpenuhi: listItem.Sum(x => x.QtyTerpenuhi),
            TotalSisaBackorder: listItem.Sum(x => x.SisaBackorder),
            ListItem: listItem);
    }
}
