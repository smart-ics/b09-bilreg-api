using Ardalis.GuardClauses;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using Bilreg.Domain.Shared.Helpers;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.InventoryContext.LogistikMedisFeature.UseCases;

public enum LogistikMedisApprovalQueueScope
{
    Scoped,
    AllServices
}

public record LogistikMedisApprovalQueueQuery(
    string TglYmd1,
    string TglYmd2,
    string? LayananOrderIds = null,
    LogistikMedisApprovalQueueScope Scope = LogistikMedisApprovalQueueScope.Scoped,
    bool AllServicesAuthorized = false
) : IRequest<LogistikMedisApprovalQueueResponse>;

public record LogistikMedisApprovalQueueResponse(
    IReadOnlyList<LogistikMedisApprovalQueueHeaderDto> PendingList,
    IReadOnlyList<LogistikMedisApprovalQueueHeaderDto> CompletedList
);

public record LogistikMedisApprovalQueueHeaderDto(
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
    string ApprovalUserId,
    string ApprovalDate,
    string RejectionUserId,
    string RejectionDate,
    int TotalItem,
    decimal TotalQty,
    IReadOnlyList<LogistikMedisApprovalQueueItemDto> ListItem
);

public record LogistikMedisApprovalQueueItemDto(
    int NoUrut,
    string BrgId,
    string BrgName,
    decimal StokCurrent,
    decimal MinStok,
    decimal MaxStok,
    decimal SaranQty,
    decimal Qty,
    decimal QtyTerpenuhi,
    string SatuanId,
    string SatuanName
);

public class LogistikMedisApprovalQueueHandler
    : IRequestHandler<LogistikMedisApprovalQueueQuery, LogistikMedisApprovalQueueResponse>
{
    private readonly ILogistikMedisBffDal _bffDal;

    public LogistikMedisApprovalQueueHandler(ILogistikMedisBffDal bffDal)
    {
        _bffDal = bffDal;
    }

    public Task<LogistikMedisApprovalQueueResponse> Handle(
        LogistikMedisApprovalQueueQuery request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.InvalidDateFormat(request.TglYmd1, nameof(request.TglYmd1));
        Guard.Against.InvalidDateFormat(request.TglYmd2, nameof(request.TglYmd2));

        var tgl1 = request.TglYmd1.ToDate("yyyy-MM-dd").Date;
        var tgl2 = request.TglYmd2.ToDate("yyyy-MM-dd").Date.AddDays(1).AddSeconds(-1);
        var layananFilter = ParseLayananIds(request.LayananOrderIds);

        // The application contract is fail-closed: only the two defined scope
        // values may reach the DAL. This protects direct MediatR callers from
        // undefined enum values that cannot be normalized by the controller.
        if (request.Scope is not LogistikMedisApprovalQueueScope.Scoped
            and not LogistikMedisApprovalQueueScope.AllServices)
            return Task.FromResult(new LogistikMedisApprovalQueueResponse([], []));

        var allServices = request.Scope == LogistikMedisApprovalQueueScope.AllServices
            && request.AllServicesAuthorized;

        // Scoped is fail-closed. Only an explicit, authorized AllServices request
        // may pass an empty service list to the DAL.
        if (request.Scope == LogistikMedisApprovalQueueScope.Scoped && layananFilter.Count == 0)
            return Task.FromResult(new LogistikMedisApprovalQueueResponse([], []));

        if (request.Scope == LogistikMedisApprovalQueueScope.AllServices && !request.AllServicesAuthorized)
            return Task.FromResult(new LogistikMedisApprovalQueueResponse([], []));

        var pendingHeaders = (_bffDal.ListApprovalQueuePending(layananFilter, allServices) ?? [])
            .Where(x => x.State == OrderMutasiStateEnum.Submitted)
            .OrderByDescending(x => x.Priority == OrderMutasiPriorityEnum.Cito)
            .ThenBy(x => x.OrderMutasiDate)
            .ToList();

        var completedHeaders = (_bffDal.ListApprovalQueueHistory(layananFilter, tgl1, tgl2, allServices) ?? [])
            .Where(x => x.State is OrderMutasiStateEnum.Approved or OrderMutasiStateEnum.Rejected)
            .OrderByDescending(x => x.OrderMutasiDate)
            .ToList();

        if (pendingHeaders.Count == 0 && completedHeaders.Count == 0)
        {
            return Task.FromResult(new LogistikMedisApprovalQueueResponse([], []));
        }

        var allHeaders = pendingHeaders.Concat(completedHeaders).ToList();
        var allOrderIds = allHeaders
            .Select(x => x.OrderMutasiId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var allLayananOrderIds = allHeaders
            .Select(x => x.LayananOrderId)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var itemsLookup = (_bffDal.ListOrderMutasiItems(allOrderIds) ?? [])
            .ToLookup(x => x.OrderMutasiId, StringComparer.OrdinalIgnoreCase);

        var minMaxLookup = (_bffDal.ListBarangLayananBatch(allLayananOrderIds) ?? [])
            .GroupBy(x => BuildKey(x.LayananId, x.BrgId), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var stokLookup = (_bffDal.ListStokSaldoBatch(allLayananOrderIds) ?? [])
            .GroupBy(x => BuildKey(x.LayananId, x.BrgId), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.QtySisa), StringComparer.OrdinalIgnoreCase);

        var pendingList = pendingHeaders
            .Select(h => MapHeader(h, itemsLookup[h.OrderMutasiId], minMaxLookup, stokLookup))
            .ToList();

        var completedList = completedHeaders
            .Select(h => MapHeader(h, itemsLookup[h.OrderMutasiId], minMaxLookup, stokLookup))
            .ToList();

        return Task.FromResult(new LogistikMedisApprovalQueueResponse(pendingList, completedList));
    }

    private static LogistikMedisApprovalQueueHeaderDto MapHeader(
        LogistikMedisOrderMutasiHeaderRowDto h,
        IEnumerable<LogistikMedisOrderMutasiItemRowDto> rawItems,
        IReadOnlyDictionary<string, LogistikMedisBarangLayananBatchRowDto> minMaxLookup,
        IReadOnlyDictionary<string, decimal> stokLookup)
    {
        var listItem = rawItems
            .OrderBy(i => i.NoUrut)
            .Select(i =>
            {
                var key = BuildKey(h.LayananOrderId, i.BrgId);
                var hasLimit = minMaxLookup.TryGetValue(key, out var limit);
                var minStok = hasLimit ? limit!.MinStok : 0m;
                var maxStok = hasLimit ? limit!.MaxStok : 0m;
                var stokCurrent = stokLookup.TryGetValue(key, out var liveStok) ? liveStok : i.StokCurrent;
                var saranQty = Math.Max(0m, maxStok - stokCurrent);

                return new LogistikMedisApprovalQueueItemDto(
                    NoUrut: i.NoUrut,
                    BrgId: i.BrgId,
                    BrgName: i.BrgName,
                    StokCurrent: stokCurrent,
                    MinStok: minStok,
                    MaxStok: maxStok,
                    SaranQty: saranQty,
                    Qty: i.Qty,
                    QtyTerpenuhi: i.QtyTerpenuhi,
                    SatuanId: i.SatuanId,
                    SatuanName: i.SatuanName);
            })
            .ToList();

        return new LogistikMedisApprovalQueueHeaderDto(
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
            ApprovalUserId: h.ApprovalUserId ?? string.Empty,
            ApprovalDate: FormatNullableDate(h.ApprovalDate),
            RejectionUserId: h.RejectionUserId ?? string.Empty,
            RejectionDate: FormatNullableDate(h.RejectionDate),
            TotalItem: listItem.Count,
            TotalQty: listItem.Sum(x => x.Qty),
            ListItem: listItem);
    }

    private static List<string> ParseLayananIds(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return [];

        return raw
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string BuildKey(string layananId, string brgId)
        => $"{layananId.Trim()}::{brgId.Trim()}";

    private static string FormatNullableDate(DateTime? dt)
        => dt.HasValue && dt.Value.Year < 3000
            ? dt.Value.ToString("yyyy-MM-dd HH:mm:ss")
            : string.Empty;
}
