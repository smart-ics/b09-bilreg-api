using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.InventoryContext.OpnameFeature.Ports;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext.OpnameFeature;
using MediatR;

namespace Bilreg.Application.InventoryContext.OpnameFeature.UseCases.Queries;

public record StockOpnameResultReportItemDto(
    string VarianceItemId,
    string SessionId,
    string BrgId,
    string BatchNo,
    string ExpiredDate,
    string BaseSatuanId,
    decimal CountQty,
    decimal SystemQty,
    decimal InitialVarianceQty,
    decimal? RecountQty,
    decimal FinalVarianceQty,
    decimal Hpp,
    decimal FinalValuation,
    DiscrepancyReasonEnum? DiscrepancyReason,
    string? DiscrepancyReasonName,
    string Notes,
    string RecountedBy,
    DateTime? RecountTime,
    bool IsVerified,
    string VerificationStatus,
    string? BrgName = null
);

public record StockOpnameResultReportDto(
    string SessionId,
    string LayananId,
    SessionScopeEnum ScopeMode,
    SessionStatusEnum Status,
    DateTime CutoffDate,
    string CreatedBy,
    DateTime CreatedAt,
    string CountingSubmittedBy,
    DateTime? CountingSubmittedAt,
    string VerifiedBy,
    DateTime? VerifiedAt,
    string ApprovedBy,
    DateTime? ApprovedAt,
    string RejectedBy,
    DateTime? RejectedAt,
    string CancelledBy,
    DateTime? CancelledAt,
    string CancelReason,
    string RevisionNotes,
    decimal TotalSurplusValuation,
    decimal TotalDeficitValuation,
    decimal NetDiscrepancyValuation,
    int TotalVarianceItems,
    int TotalVerifiedItems,
    int TotalUnverifiedItems,
    bool AllVerified,
    IReadOnlyList<StockOpnameResultReportItemDto> Items,
    string? AdjustmentTransactionNumber = null
);

public record GetSessionResultReportQuery(string SessionId) : IRequest<StockOpnameResultReportDto?>;

public class GetSessionResultReportHandler : IRequestHandler<GetSessionResultReportQuery, StockOpnameResultReportDto?>
{
    private readonly IStockOpnameSessionRepo _sessionRepo;
    private readonly IBrgRepo? _brgRepo;
    private readonly IStockOpnameAdjustmentRepo? _adjustmentRepo;

    public GetSessionResultReportHandler(
        IStockOpnameSessionRepo sessionRepo,
        IBrgRepo? brgRepo = null,
        IStockOpnameAdjustmentRepo? adjustmentRepo = null)
    {
        _sessionRepo = sessionRepo;
        _brgRepo = brgRepo;
        _adjustmentRepo = adjustmentRepo;
    }

    public Task<StockOpnameResultReportDto?> Handle(
        GetSessionResultReportQuery request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.SessionId))
            return Task.FromResult<StockOpnameResultReportDto?>(null);

        var maybe = _sessionRepo.LoadEntity(new StockOpnameSessionKey(request.SessionId));
        if (!maybe.HasValue)
            return Task.FromResult<StockOpnameResultReportDto?>(null);

        var session = maybe.Value;
        var brgNameById = BuildBrgNameMap(session.VarianceItems);

        var items = session.VarianceItems.Select(v => new StockOpnameResultReportItemDto(
            v.VarianceItemId,
            v.SessionId,
            v.BrgId,
            v.BatchNo,
            v.ExpiredDate,
            v.BaseSatuanId,
            v.CountQty,
            v.SystemQty,
            v.VarianceQty,
            v.RecountResult?.RecountQty,
            v.FinalVarianceQty,
            v.Hpp,
            v.FinalValuation,
            v.RecountResult?.DiscrepancyReason,
            v.RecountResult?.DiscrepancyReason.ToString(),
            v.RecountResult?.Notes ?? string.Empty,
            v.RecountResult?.RecountedBy ?? string.Empty,
            StockOpnameSessionModel.NormalizeToUtc(v.RecountResult?.RecountTime),
            v.IsVerified,
            v.IsVerified ? "Verified" : "Unverified",
            brgNameById.GetValueOrDefault(v.BrgId)
        )).ToList();

        var totalVarianceItems = items.Count;
        var totalVerifiedItems = items.Count(i => i.IsVerified);
        var totalUnverifiedItems = totalVarianceItems - totalVerifiedItems;
        var allVerified = totalVarianceItems == 0 || totalUnverifiedItems == 0;
        var adjustmentTransactionNumber = ResolveAdjustmentTransactionNumber(session.SessionId);

        var report = new StockOpnameResultReportDto(
            session.SessionId,
            session.LayananId,
            session.ScopeMode,
            session.Status,
            StockOpnameSessionModel.NormalizeToUtc(session.CutoffDate),
            session.CreatedBy,
            StockOpnameSessionModel.NormalizeToUtc(session.CreatedAt),
            session.CountingSubmittedBy,
            StockOpnameSessionModel.NormalizeToUtc(session.CountingSubmittedAt),
            session.VerifiedBy,
            StockOpnameSessionModel.NormalizeToUtc(session.VerifiedAt),
            session.ApprovedBy,
            StockOpnameSessionModel.NormalizeToUtc(session.ApprovedAt),
            session.RejectedBy,
            StockOpnameSessionModel.NormalizeToUtc(session.RejectedAt),
            session.CancelledBy,
            StockOpnameSessionModel.NormalizeToUtc(session.CancelledAt),
            session.CancelReason,
            session.RevisionNotes,
            session.SurplusValuation,
            session.DeficitValuation,
            session.NetValuation,
            totalVarianceItems,
            totalVerifiedItems,
            totalUnverifiedItems,
            allVerified,
            items,
            adjustmentTransactionNumber
        );

        return Task.FromResult<StockOpnameResultReportDto?>(report);
    }

    private Dictionary<string, string?> BuildBrgNameMap(IEnumerable<StockOpnameVarianceItemModel> varianceItems)
    {
        var map = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (_brgRepo is null)
            return map;

        foreach (var brgId in varianceItems.Select(v => v.BrgId).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var brgMaybe = _brgRepo.LoadEntity(new BrgKey(brgId));
            map[brgId] = brgMaybe.HasValue ? brgMaybe.Value.BrgName : null;
        }

        return map;
    }

    private string? ResolveAdjustmentTransactionNumber(string sessionId)
    {
        if (_adjustmentRepo is null)
            return null;

        var refs = _adjustmentRepo.ListBySessionId(sessionId)
            .Select(a => !string.IsNullOrWhiteSpace(a.LegacyBukuId)
                ? a.LegacyBukuId.Trim()
                : (a.AdjustmentId ?? string.Empty).Trim())
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return refs.Count > 0 ? string.Join(", ", refs) : null;
    }
}
