using Ardalis.GuardClauses;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Domain.InventoryContext.StockLedgerFeature;
using MediatR;

namespace Bilreg.Application.InventoryContext.StockLedgerFeature.UseCases;

/// <summary>
/// Item request for <see cref="PostPurchaseReturnConsequenceCommand"/>.
/// </summary>
public record PurchaseReturnStockItemRequest(
    string BrgId,
    decimal QtyDasar,
    string? PreferredNoBatch = null,
    DateTime? PreferredTglEd = null);

/// <summary>
/// Post Purchase Return Consequence (outbound RB on tb_buku + DepleteStok on tb_stok).
/// </summary>
public record PostPurchaseReturnConsequenceCommand(
    string TrsReffId,
    string LayananId,
    DateTime TglMutasi,
    string UserId,
    IReadOnlyList<PurchaseReturnStockItemRequest> Items,
    string? PreferredDoReffId = null) : IRequest<PostPurchaseReturnConsequenceResult>;

public enum PostPurchaseReturnOutcomeEnum
{
    Success = 0,
    Idempotent = 1,
    InsufficientStock = 2,
    AbortedInconsistent = 3
}

public record PostPurchaseReturnLineResult(
    string BrgId,
    string BrgMasukReffId,
    string LegacyBukuId,
    string LegacyStokId,
    decimal QtyOut,
    string NoBatch = "",
    DateTime TglEd = default,
    decimal Hpp = 0m,
    decimal StokCurrent = 0m,
    string PoReffId = "",
    string SatuanId = "");

public record PostPurchaseReturnConsequenceResult(
    PostPurchaseReturnOutcomeEnum Outcome,
    IReadOnlyList<PostPurchaseReturnLineResult> Lines,
    decimal ShortfallQty,
    string InconsistencyReason,
    string FailedBrgId,
    string FailedBrgMasukReffId);

public class PostPurchaseReturnConsequenceHandler
    : IRequestHandler<PostPurchaseReturnConsequenceCommand, PostPurchaseReturnConsequenceResult>
{
    private const string LegacyKindString = "RB";

    private readonly ILegacyStockReadPort _legacyRead;
    private readonly IStockConsequenceUnitOfWork _uow;

    public PostPurchaseReturnConsequenceHandler(
        ILegacyStockReadPort legacyRead,
        IStockConsequenceUnitOfWork uow)
    {
        _legacyRead = legacyRead;
        _uow = uow;
    }

    public Task<PostPurchaseReturnConsequenceResult> Handle(
        PostPurchaseReturnConsequenceCommand request,
        CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.TrsReffId);
        Guard.Against.NullOrWhiteSpace(request.LayananId);
        Guard.Against.NullOrWhiteSpace(request.UserId);
        Guard.Against.Null(request.Items);

        var trsReffId = request.TrsReffId.Trim();
        if (trsReffId.Length > 10)
            throw new ArgumentException("TrsReffId must be at most 10 characters.", nameof(request.TrsReffId));

        var layananId = request.LayananId.Trim();
        var preferredDoReffId = (request.PreferredDoReffId ?? string.Empty).Trim();
        if (preferredDoReffId.Length > 10)
            throw new ArgumentException("PreferredDoReffId must be at most 10 characters.", nameof(request.PreferredDoReffId));

        if (request.Items.Count == 0)
            throw new ArgumentException("Items must not be empty.", nameof(request.Items));

        foreach (var item in request.Items)
        {
            Guard.Against.Null(item);
            Guard.Against.NullOrWhiteSpace(item.BrgId);
            if (item.QtyDasar <= 0)
                throw new ArgumentOutOfRangeException(nameof(request.Items), "QtyDasar must be positive.");

            var noBatch = (item.PreferredNoBatch ?? string.Empty).Trim();
            if (noBatch.Length > 15)
                throw new ArgumentException("PreferredNoBatch must be at most 15 characters.", nameof(request.Items));
        }

        var priorJournals = _legacyRead.ListJournalsBySource(
            trsReffId,
            layananId: layananId);

        if (priorJournals.Count > 0)
            return Task.FromResult(ResolveIdempotency(trsReffId, request.Items, priorJournals));

        var balancesByBrgId = new Dictionary<string, IReadOnlyList<LegacyStockBalanceReadModel>>(StringComparer.Ordinal);
        var balanceByStokId = new Dictionary<string, LegacyStockBalanceReadModel>(StringComparer.Ordinal);
        var remainingByStokId = new Dictionary<string, decimal>(StringComparer.Ordinal);

        var legacyOps = new List<LegacyStockWriteOperation>();
        var lineResults = new List<PostPurchaseReturnLineResult>();

        foreach (var item in request.Items)
        {
            var brgId = item.BrgId.Trim();
            if (!balancesByBrgId.TryGetValue(brgId, out var balances))
            {
                balances = _legacyRead.ListBalancesAtLocation(brgId, layananId);
                balancesByBrgId[brgId] = balances;
                foreach (var b in balances)
                {
                    balanceByStokId[b.LegacyStokId] = b;
                    remainingByStokId[b.LegacyStokId] = b.QtySisa;
                }
            }

            var positiveBalances = balances
                .Where(b => remainingByStokId.GetValueOrDefault(b.LegacyStokId) > 0m)
                .ToList();

            var totalAvailable = positiveBalances.Sum(b => remainingByStokId[b.LegacyStokId]);
            if (totalAvailable < item.QtyDasar)
            {
                return Task.FromResult(new PostPurchaseReturnConsequenceResult(
                    PostPurchaseReturnOutcomeEnum.InsufficientStock,
                    [],
                    item.QtyDasar - totalAvailable,
                    string.Empty,
                    brgId,
                    preferredDoReffId));
            }

            var orderedBalances = OrderCandidatesWithPreference(
                positiveBalances,
                remainingByStokId,
                preferredDoReffId,
                item.PreferredNoBatch,
                item.PreferredTglEd);

            var remainingToAllocate = item.QtyDasar;
            foreach (var balance in orderedBalances)
            {
                if (remainingToAllocate <= 0m)
                    break;

                var available = remainingByStokId[balance.LegacyStokId];
                var take = Math.Min(available, remainingToAllocate);
                if (take <= 0m)
                    continue;

                remainingByStokId[balance.LegacyStokId] = available - take;
                remainingToAllocate -= take;

                legacyOps.Add(new LegacyOutboundBukuWriteOperation(new LegacyOutboundBukuWriteRequest(
                    brgId,
                    balance.BrgMasukReffId,
                    layananId,
                    take,
                    balance.Hpp,
                    balance.TglEd,
                    request.TglMutasi,
                    trsReffId,
                    LegacyKindString,
                    balance.PoReffId,
                    balance.NoBatch,
                    balance.SatuanId)));

                legacyOps.Add(new LegacyStokDepleteWriteOperation(new LegacyStokDepleteRequest(
                    balance.LegacyStokId,
                    take)));

                lineResults.Add(new PostPurchaseReturnLineResult(
                    brgId,
                    balance.BrgMasukReffId,
                    string.Empty,
                    balance.LegacyStokId,
                    take,
                    balance.NoBatch,
                    balance.TglEd,
                    balance.Hpp,
                    remainingByStokId[balance.LegacyStokId],
                    balance.PoReffId,
                    balance.SatuanId));
            }
        }

        _uow.Commit(new StockConsequenceDraft([], [], [], [], legacyOps, request.UserId));

        return Task.FromResult(new PostPurchaseReturnConsequenceResult(
            PostPurchaseReturnOutcomeEnum.Success,
            lineResults,
            0m,
            string.Empty,
            string.Empty,
            string.Empty));
    }

    private static PostPurchaseReturnConsequenceResult ResolveIdempotency(
        string trsReffId,
        IReadOnlyList<PurchaseReturnStockItemRequest> items,
        IReadOnlyList<LegacyStockJournalReadModel> priorJournals)
    {
        if (priorJournals.Any(x => x.MovementKindString != LegacyKindString || x.QtyIn != 0m || x.QtyOut <= 0m))
        {
            throw new InvalidOperationException(
                $"TrsReffId={trsReffId} already has non-purchase-return or invalid movements " +
                $"(expected only {LegacyKindString}).");
        }

        var requestedByBrg = items
            .GroupBy(i => i.BrgId.Trim(), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.QtyDasar), StringComparer.Ordinal);

        var priorByBrg = priorJournals
            .GroupBy(j => j.BrgId.Trim(), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.QtyOut), StringComparer.Ordinal);

        if (requestedByBrg.Count != priorByBrg.Count ||
            requestedByBrg.Any(kvp => !priorByBrg.TryGetValue(kvp.Key, out var priorQty) || priorQty != kvp.Value))
        {
            throw new InvalidOperationException(
                $"Partial or conflicting purchase-return idempotency for TrsReffId={trsReffId}: " +
                "existing RB legs do not match requested item quantities.");
        }

        var idempotentLines = priorJournals
            .Select(j => new PostPurchaseReturnLineResult(
                j.BrgId,
                j.BrgMasukReffId,
                j.LegacyBukuId,
                string.Empty,
                j.QtyOut,
                j.NoBatch,
                j.TglEd,
                j.Hpp,
                0m,
                j.PoReffId,
                j.SatuanId))
            .ToList();

        return new PostPurchaseReturnConsequenceResult(
            PostPurchaseReturnOutcomeEnum.Idempotent,
            idempotentLines,
            0m,
            string.Empty,
            string.Empty,
            string.Empty);
    }

    private static IReadOnlyList<LegacyStockBalanceReadModel> OrderCandidatesWithPreference(
        IReadOnlyList<LegacyStockBalanceReadModel> positiveBalances,
        IReadOnlyDictionary<string, decimal> remainingByStokId,
        string preferredDoReffId,
        string? preferredNoBatch,
        DateTime? preferredTglEd)
    {
        var hasDoPref = !string.IsNullOrEmpty(preferredDoReffId);
        var normBatch = (preferredNoBatch ?? string.Empty).Trim();
        var hasBatchPref = !string.IsNullOrEmpty(normBatch);
        var hasEdPref = preferredTglEd.HasValue && preferredTglEd.Value.Date != StockLedgerSentinel.EmptyDate;

        if (!hasDoPref && !hasBatchPref && !hasEdPref)
            return OrderPartition(positiveBalances, remainingByStokId);

        var priority1 = new List<LegacyStockBalanceReadModel>();
        var priority2 = new List<LegacyStockBalanceReadModel>();

        foreach (var b in positiveBalances)
        {
            var matchesDo = !hasDoPref ||
                string.Equals((b.BrgMasukReffId ?? string.Empty).Trim(), preferredDoReffId, StringComparison.Ordinal);
            var matchesBatch = !hasBatchPref ||
                string.Equals((b.NoBatch ?? string.Empty).Trim(), normBatch, StringComparison.OrdinalIgnoreCase);
            var matchesEd = !hasEdPref ||
                b.TglEd.Date == preferredTglEd!.Value.Date;

            if (matchesDo && matchesBatch && matchesEd)
                priority1.Add(b);
            else
                priority2.Add(b);
        }

        var result = new List<LegacyStockBalanceReadModel>(positiveBalances.Count);
        if (priority1.Count > 0)
            result.AddRange(OrderPartition(priority1, remainingByStokId));
        if (priority2.Count > 0)
            result.AddRange(OrderPartition(priority2, remainingByStokId));

        return result;
    }

    private static IReadOnlyList<LegacyStockBalanceReadModel> OrderPartition(
        IReadOnlyList<LegacyStockBalanceReadModel> partition,
        IReadOnlyDictionary<string, decimal> remainingByStokId)
    {
        if (partition.Count <= 1)
            return partition;

        var byStokId = partition.ToDictionary(b => b.LegacyStokId, StringComparer.Ordinal);

        // Pre-sort by LegacyStokId so StockOutboundAllocator.OrderForPreview's stable sort
        // preserves LegacyStokId as the deterministic tie-breaker.
        var candidates = partition
            .OrderBy(b => b.LegacyStokId, StringComparer.Ordinal)
            .Select(b => new StockAllocationCandidateType(
                b.BrgId,
                b.LayananId,
                b.LegacyStokId,
                b.LegacyStokId,
                b.BrgMasukReffId,
                b.TglEd,
                b.TglMasuk,
                remainingByStokId[b.LegacyStokId]))
            .ToList();

        var ordered = StockOutboundAllocator.OrderForPreview(candidates);
        return ordered.Select(c => byStokId[c.StokLokasiId]).ToList();
    }
}
