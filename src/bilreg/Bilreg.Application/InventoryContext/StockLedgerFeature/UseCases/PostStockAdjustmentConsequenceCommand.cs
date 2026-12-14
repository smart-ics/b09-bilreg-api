using Ardalis.GuardClauses;
using Bilreg.Application.InventoryContext.OpnameFeature.Ports;
using Bilreg.Application.InventoryContext.OpnameFeature.UseCases.Commands;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Application.Shared;
using Bilreg.Domain.InventoryContext.OpnameFeature;
using Bilreg.Domain.InventoryContext.StockLedgerFeature;
using MediatR;
using Nuna.Lib.AutoNumberHelper;
using Nuna.Lib.TransactionHelper;

namespace Bilreg.Application.InventoryContext.StockLedgerFeature.UseCases;

public record StockAdjustmentItemRequest(
    string BrgId,
    string BatchNo,
    string ExpiredDate,
    decimal AdjustmentQty,
    decimal Hpp,
    string SatuanId,
    string ExecutedBy);

public record PostStockAdjustmentConsequenceCommand(
    string SessionId,
    string LayananId,
    IEnumerable<StockAdjustmentItemRequest> Items) : IRequest<PostStockAdjustmentConsequenceResult>;

public enum PostStockAdjustmentOutcomeEnum
{
    Success = 0,
    InsufficientStock = 1,
    Failed = 2
}

public record PostStockAdjustmentConsequenceResult(
    PostStockAdjustmentOutcomeEnum Outcome,
    string SessionId,
    IReadOnlyList<StockOpnameAdjustmentModel> Adjustments,
    string ErrorMessage = "");

public class PostStockAdjustmentConsequenceHandler
    : IRequestHandler<PostStockAdjustmentConsequenceCommand, PostStockAdjustmentConsequenceResult>
{
    private readonly ILegacyStockReadPort _legacyRead;
    private readonly IStockConsequenceUnitOfWork _uow;
    private readonly IStockOpnameAdjustmentRepo _adjustmentRepo;
    private readonly IOpnameItemInfoProvider? _itemInfoProvider;
    private readonly IBusinessDateStatus? _businessDateStatus;

    public PostStockAdjustmentConsequenceHandler(
        ILegacyStockReadPort legacyRead,
        IStockConsequenceUnitOfWork uow,
        IStockOpnameAdjustmentRepo adjustmentRepo,
        IOpnameItemInfoProvider? itemInfoProvider = null,
        IBusinessDateStatus? businessDateStatus = null)
    {
        _legacyRead = legacyRead;
        _uow = uow;
        _adjustmentRepo = adjustmentRepo;
        _itemInfoProvider = itemInfoProvider;
        _businessDateStatus = businessDateStatus;
    }

    public Task<PostStockAdjustmentConsequenceResult> Handle(
        PostStockAdjustmentConsequenceCommand request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.SessionId, nameof(request.SessionId));
        Guard.Against.NullOrWhiteSpace(request.LayananId, nameof(request.LayananId));

        var itemsToAdjust = (request.Items ?? [])
            .Where(x => x.AdjustmentQty != 0)
            .ToList();

        if (itemsToAdjust.Count == 0)
        {
            return Task.FromResult(new PostStockAdjustmentConsequenceResult(
                PostStockAdjustmentOutcomeEnum.Success,
                request.SessionId,
                []));
        }

        using var trans = TransHelper.NewScope();

        var legacyOps = new List<LegacyStockWriteOperation>();
        var adjustmentRecords = new List<StockOpnameAdjustmentModel>();
        var legacyDepletions = new Dictionary<string, decimal>(StringComparer.Ordinal);
        var executedAt = _businessDateStatus?.SystemNow ?? DateTime.Now;

        foreach (var item in itemsToAdjust)
        {
            Guard.Against.NullOrWhiteSpace(item.BrgId, nameof(item.BrgId));
            var executedBy = string.IsNullOrWhiteSpace(item.ExecutedBy) ? "SYSTEM" : item.ExecutedBy;
            var tglEd = DateTime.TryParse(item.ExpiredDate, out var parsedEd)
                ? parsedEd.Date
                : StockLedgerSentinel.EmptyDate;
            var adjustmentId = LegacyStockIdGenerator.NextId("AJ");

            if (item.AdjustmentQty > 0)
            {
                var adjModel = BuildSurplusOperations(
                    request.SessionId,
                    request.LayananId,
                    item,
                    adjustmentId,
                    tglEd,
                    executedAt,
                    executedBy,
                    legacyOps);
                adjustmentRecords.Add(adjModel);
            }
            else
            {
                var adjModel = BuildDeficitOperations(
                    request.SessionId,
                    request.LayananId,
                    item,
                    adjustmentId,
                    tglEd,
                    executedAt,
                    executedBy,
                    legacyDepletions,
                    legacyOps);
                adjustmentRecords.Add(adjModel);
            }
        }

        var draftUserId = itemsToAdjust
            .Select(x => x.ExecutedBy)
            .FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? "SYSTEM";

        var draft = new StockConsequenceDraft(
            BatchUpserts: [],
            MutasiInserts: [],
            BindingInserts: [],
            ScopeUpdates: [],
            LegacyOperations: legacyOps,
            UserId: draftUserId);

        _uow.Commit(draft);
        _adjustmentRepo.Insert(adjustmentRecords);

        trans.Complete();

        return Task.FromResult(new PostStockAdjustmentConsequenceResult(
            PostStockAdjustmentOutcomeEnum.Success,
            request.SessionId,
            adjustmentRecords));
    }

    private StockOpnameAdjustmentModel BuildSurplusOperations(
        string sessionId,
        string layananId,
        StockAdjustmentItemRequest item,
        string adjustmentId,
        DateTime tglEd,
        DateTime executedAt,
        string executedBy,
        List<LegacyStockWriteOperation> legacyOps)
    {
        var effectiveHpp = ResolveSurplusHpp(item.BrgId, layananId, item.Hpp);
        var legacyBukuId = LegacyStockIdGenerator.NextId("BK");
        var legacyStokId = LegacyStockIdGenerator.NextId("ST");

        legacyOps.Add(new LegacyInboundWriteOperation(new LegacyInboundWriteRequest(
            BrgId: item.BrgId,
            BrgMasukReffId: adjustmentId,
            LayananId: layananId,
            Qty: item.AdjustmentQty,
            Hpp: effectiveHpp,
            TglEd: tglEd,
            TglMasuk: executedAt,
            TglMutasi: executedAt,
            TrsReffId: adjustmentId,
            MovementKindString: "AJ_PLUS",
            PoReffId: adjustmentId,
            NoBatch: item.BatchNo,
            SatuanId: item.SatuanId,
            LegacyBukuId: legacyBukuId,
            LegacyStokId: legacyStokId)));

        return StockOpnameAdjustmentModel.Create(
            adjustmentId: adjustmentId,
            sessionId: sessionId,
            brgId: item.BrgId,
            batchNo: item.BatchNo ?? string.Empty,
            expiredDate: item.ExpiredDate ?? string.Empty,
            layananId: layananId,
            adjustmentQty: item.AdjustmentQty,
            baseSatuanId: item.SatuanId ?? string.Empty,
            hpp: effectiveHpp,
            stokMutasiId: string.Empty,
            legacyBukuId: legacyBukuId,
            movementKind: (int)MovementKindEnum.AdjustmentPlus,
            executedAt: executedAt,
            executedBy: executedBy);
    }

    private decimal ResolveSurplusHpp(string brgId, string layananId, decimal inputHpp)
    {
        if (inputHpp > 0)
            return inputHpp;

        var locBalances = _legacyRead.ListBalancesAtLocation(brgId, layananId);
        var activeHpp = locBalances.FirstOrDefault(b => b.Hpp > 0)?.Hpp;
        if (activeHpp.HasValue && activeHpp.Value > 0)
            return activeHpp.Value;

        var providerHpp = _itemInfoProvider?.GetHpp(brgId);
        return providerHpp.HasValue && providerHpp.Value > 0
            ? providerHpp.Value
            : inputHpp;
    }

    private StockOpnameAdjustmentModel BuildDeficitOperations(
        string sessionId,
        string layananId,
        StockAdjustmentItemRequest item,
        string adjustmentId,
        DateTime tglEd,
        DateTime executedAt,
        string executedBy,
        Dictionary<string, decimal> legacyDepletions,
        List<LegacyStockWriteOperation> legacyOps)
    {
        var neededDeficit = Math.Abs(item.AdjustmentQty);
        var rawBalances = _legacyRead.ListBalancesAtLocation(item.BrgId, layananId);
        var allocations = AllocateDeficitBalances(
            rawBalances,
            item.BrgId,
            layananId,
            item.BatchNo,
            tglEd,
            neededDeficit,
            legacyDepletions);

        var primaryLegacyBukuId = string.Empty;

        foreach (var (lb, slice) in allocations)
        {
            legacyOps.Add(new LegacyStokDepleteWriteOperation(
                new LegacyStokDepleteRequest(lb.LegacyStokId, slice)));

            var legacyBukuId = LegacyStockIdGenerator.NextId("BK");
            legacyOps.Add(new LegacyOutboundBukuWriteOperation(new LegacyOutboundBukuWriteRequest(
                BrgId: item.BrgId,
                BrgMasukReffId: lb.BrgMasukReffId,
                LayananId: layananId,
                QtyOut: slice,
                Hpp: lb.Hpp > 0 ? lb.Hpp : item.Hpp,
                TglEd: lb.TglEd,
                TglMutasi: executedAt,
                TrsReffId: adjustmentId,
                MovementKindString: "AJ_MIN",
                PoReffId: lb.PoReffId,
                NoBatch: lb.NoBatch,
                SatuanId: !string.IsNullOrWhiteSpace(item.SatuanId) ? item.SatuanId : lb.SatuanId,
                LegacyBukuId: legacyBukuId)));

            if (string.IsNullOrEmpty(primaryLegacyBukuId))
                primaryLegacyBukuId = legacyBukuId;
        }

        return StockOpnameAdjustmentModel.Create(
            adjustmentId: adjustmentId,
            sessionId: sessionId,
            brgId: item.BrgId,
            batchNo: item.BatchNo ?? string.Empty,
            expiredDate: item.ExpiredDate ?? string.Empty,
            layananId: layananId,
            adjustmentQty: item.AdjustmentQty,
            baseSatuanId: item.SatuanId ?? string.Empty,
            hpp: item.Hpp,
            stokMutasiId: string.Empty,
            legacyBukuId: primaryLegacyBukuId,
            movementKind: (int)MovementKindEnum.AdjustmentMinus,
            executedAt: executedAt,
            executedBy: executedBy);
    }

    private static List<(LegacyStockBalanceReadModel Balance, decimal Slice)> AllocateDeficitBalances(
        IReadOnlyList<LegacyStockBalanceReadModel> rawBalances,
        string brgId,
        string layananId,
        string batchNo,
        DateTime tglEd,
        decimal neededDeficit,
        Dictionary<string, decimal> legacyDepletions)
    {
        decimal GetAvailable(LegacyStockBalanceReadModel b) =>
            Math.Max(0m, b.QtySisa - legacyDepletions.GetValueOrDefault(b.LegacyStokId, 0m));

        var remainingDeficit = neededDeficit;
        var allocations = new List<(LegacyStockBalanceReadModel Balance, decimal Slice)>();
        var targetBatchNo = batchNo?.Trim() ?? string.Empty;

        // Priority 1: Tuple Preferred (matching NoBatch case-insensitively and TglEd, or NoBatch when TglEd is EmptyDate)
        var preferredCandidates = rawBalances
            .Where(lb => GetAvailable(lb) > 0
                && string.Equals(lb.NoBatch?.Trim() ?? string.Empty, targetBatchNo, StringComparison.OrdinalIgnoreCase)
                && (tglEd == StockLedgerSentinel.EmptyDate || lb.TglEd == tglEd))
            .OrderBy(lb => lb.TglEd)
            .ThenBy(lb => lb.TglMasuk)
            .ThenBy(lb => lb.LegacyStokId, StringComparer.Ordinal)
            .ToList();

        ConsumeCandidates(preferredCandidates, ref remainingDeficit, GetAvailable, allocations, legacyDepletions);

        // Priority 2: FEFO Fallback across remaining positive tb_stok rows at location
        if (remainingDeficit > 0)
        {
            var fallbackCandidates = rawBalances
                .Where(lb => GetAvailable(lb) > 0)
                .OrderBy(lb => lb.TglEd)
                .ThenBy(lb => lb.TglMasuk)
                .ThenBy(lb => lb.LegacyStokId, StringComparer.Ordinal)
                .ToList();

            ConsumeCandidates(fallbackCandidates, ref remainingDeficit, GetAvailable, allocations, legacyDepletions);
        }

        if (remainingDeficit > 0)
        {
            throw new InvalidOperationException(
                $"Insufficient stock for BrgId '{brgId}' at location '{layananId}' " +
                $"to deduct deficit of {neededDeficit}. Shortfall: {remainingDeficit}.");
        }

        return allocations;
    }

    private static void ConsumeCandidates(
        IEnumerable<LegacyStockBalanceReadModel> candidates,
        ref decimal remainingDeficit,
        Func<LegacyStockBalanceReadModel, decimal> getAvailable,
        List<(LegacyStockBalanceReadModel Balance, decimal Slice)> allocations,
        Dictionary<string, decimal> legacyDepletions)
    {
        foreach (var lb in candidates)
        {
            if (remainingDeficit <= 0) break;
            var avail = getAvailable(lb);
            if (avail <= 0) continue;

            var slice = Math.Min(remainingDeficit, avail);
            allocations.Add((lb, slice));
            legacyDepletions[lb.LegacyStokId] =
                legacyDepletions.GetValueOrDefault(lb.LegacyStokId, 0m) + slice;
            remainingDeficit -= slice;
        }
    }
}
