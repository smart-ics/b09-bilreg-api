using Ardalis.GuardClauses;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using MediatR;
using Nuna.Lib.AutoNumberHelper;

namespace Bilreg.Application.InventoryContext.StockLedgerFeature.UseCases;

/// <summary>
/// UC-STL-009 — Post Stock Transfer Void Consequence (fail-closed, idempotent 2-leg reversal: MT_IN_V + MT_OUT_V).
/// </summary>
public record PostStockTransferVoidConsequenceCommand(
    string BrgId,
    string SourceLayananId,
    string DestLayananId,
    string TrsReffId,
    decimal ExpectedQty,
    DateTime TglMutasi,
    string UserId,
    string? NoBatch = null,
    DateTime? TglEd = null,
    bool StrictBatchFilter = false,
    string? VoidTrsReffId = null) : IRequest<PostStockTransferVoidConsequenceResult>;

public enum PostStockTransferVoidOutcomeEnum
{
    Success = 0,
    Idempotent = 1,
    OriginalNotFound = 2,
    InsufficientDestStock = 3,
    AbortedInconsistent = 4
}

public record PostStockTransferVoidLineResult(
    string BrgMasukReffId,
    string LegacyBukuOutVoidId,
    string LegacyBukuInVoidId,
    string DestLegacyStokId,
    string SourceLegacyStokId,
    decimal QtyReversed);

public record PostStockTransferVoidConsequenceResult(
    PostStockTransferVoidOutcomeEnum Outcome,
    IReadOnlyList<PostStockTransferVoidLineResult> Lines,
    decimal ShortfallQty,
    string InconsistencyReason,
    string FailedBrgId,
    string FailedBrgMasukReffId);

public class PostStockTransferVoidConsequenceHandler
    : IRequestHandler<PostStockTransferVoidConsequenceCommand, PostStockTransferVoidConsequenceResult>
{
    private const string OriginalOutKind = "MT_OUT";
    private const string VoidInKind = "MT_IN_V";
    private const string VoidOutKind = "MT_OUT_V";

    private readonly ILegacyStockReadPort _legacyRead;
    private readonly IStockConsequenceUnitOfWork _uow;

    public PostStockTransferVoidConsequenceHandler(
        ILegacyStockReadPort legacyRead,
        IStockConsequenceUnitOfWork uow)
    {
        _legacyRead = legacyRead;
        _uow = uow;
    }

    public Task<PostStockTransferVoidConsequenceResult> Handle(
        PostStockTransferVoidConsequenceCommand request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request);
        Guard.Against.NullOrWhiteSpace(request.BrgId);
        Guard.Against.NullOrWhiteSpace(request.SourceLayananId);
        Guard.Against.NullOrWhiteSpace(request.DestLayananId);
        Guard.Against.NullOrWhiteSpace(request.TrsReffId);
        Guard.Against.NullOrWhiteSpace(request.UserId);

        var trsReffId = request.TrsReffId.Trim();
        if (trsReffId.Length > 10)
            throw new ArgumentException("TrsReffId must not exceed 10 characters.", nameof(request.TrsReffId));

        var voidTrsReffId = string.IsNullOrWhiteSpace(request.VoidTrsReffId)
            ? trsReffId
            : request.VoidTrsReffId.Trim();
        if (voidTrsReffId.Length > 10)
            throw new ArgumentException("VoidTrsReffId must not exceed 10 characters.", nameof(request.VoidTrsReffId));

        if (request.ExpectedQty <= 0)
            throw new ArgumentOutOfRangeException(nameof(request.ExpectedQty), "ExpectedQty must be positive.");

        var sourceLayananId = request.SourceLayananId.Trim();
        var destLayananId = request.DestLayananId.Trim();
        if (string.Equals(sourceLayananId, destLayananId, StringComparison.Ordinal))
            throw new ArgumentException("Source and destination LayananId must differ.");

        // 1. Idempotency check on MT_IN_V (Dest) and MT_OUT_V (Source)
        var priorInVoids = FilterByLot(
            _legacyRead.ListJournalsBySource(voidTrsReffId, request.BrgId, destLayananId, VoidInKind),
            request);
        var priorOutVoids = FilterByLot(
            _legacyRead.ListJournalsBySource(voidTrsReffId, request.BrgId, sourceLayananId, VoidOutKind),
            request);

        if (priorInVoids.Count > 0 || priorOutVoids.Count > 0)
        {
            var validShapes = priorInVoids.All(x => x.QtyOut > 0 && x.QtyIn == 0)
                && priorOutVoids.All(x => x.QtyIn > 0 && x.QtyOut == 0);
            var totalInVoid = priorInVoids.Sum(x => x.QtyOut);
            var totalOutVoid = priorOutVoids.Sum(x => x.QtyIn);

            if (!validShapes
                || priorInVoids.Count != priorOutVoids.Count
                || totalInVoid != request.ExpectedQty
                || totalOutVoid != request.ExpectedQty)
            {
                return Task.FromResult(new PostStockTransferVoidConsequenceResult(
                    PostStockTransferVoidOutcomeEnum.AbortedInconsistent,
                    [],
                    0m,
                    $"Partial or conflicting transfer void journals for VoidTrsReffId={voidTrsReffId}, BrgId={request.BrgId} " +
                    $"(MT_IN_V count={priorInVoids.Count} qty={totalInVoid}, MT_OUT_V count={priorOutVoids.Count} qty={totalOutVoid}, ExpectedQty={request.ExpectedQty}).",
                    request.BrgId,
                    string.Empty));
            }

            var idempotentLines = PairIdempotentLines(priorOutVoids, priorInVoids);
            return Task.FromResult(new PostStockTransferVoidConsequenceResult(
                PostStockTransferVoidOutcomeEnum.Idempotent,
                idempotentLines,
                0m,
                string.Empty,
                string.Empty,
                string.Empty));
        }

        // 2. Fail-closed original MT_OUT evidence check in tb_buku
        var originalOuts = FilterByLot(
            _legacyRead.ListJournalsBySource(trsReffId, request.BrgId, sourceLayananId, OriginalOutKind),
            request);

        if (originalOuts.Count == 0)
        {
            return Task.FromResult(new PostStockTransferVoidConsequenceResult(
                PostStockTransferVoidOutcomeEnum.OriginalNotFound,
                [],
                0m,
                $"No MT_OUT tb_buku evidence found for TrsReffId={trsReffId}, BrgId={request.BrgId}, SourceLayananId={sourceLayananId}.",
                request.BrgId,
                string.Empty));
        }

        if (originalOuts.Any(j => j.QtyOut <= 0 || j.QtyIn != 0))
        {
            return Task.FromResult(new PostStockTransferVoidConsequenceResult(
                PostStockTransferVoidOutcomeEnum.AbortedInconsistent,
                [],
                0m,
                $"Invalid MT_OUT tb_buku row(s) for TrsReffId={trsReffId}, BrgId={request.BrgId}.",
                request.BrgId,
                string.Empty));
        }

        var totalOriginalOut = originalOuts.Sum(j => j.QtyOut);
        if (totalOriginalOut != request.ExpectedQty)
        {
            return Task.FromResult(new PostStockTransferVoidConsequenceResult(
                PostStockTransferVoidOutcomeEnum.AbortedInconsistent,
                [],
                0m,
                $"MT_OUT total qty ({totalOriginalOut}) does not match ExpectedQty ({request.ExpectedQty}) for TrsReffId={trsReffId}, BrgId={request.BrgId}.",
                request.BrgId,
                string.Empty));
        }

        // 3. Verify destination (TRANS) active balances matching provenance & build 2-leg reversal ops
        var destBalances = _legacyRead.ListBalancesAtLocation(request.BrgId, destLayananId)
            .Where(b => b.QtySisa > 0)
            .OrderBy(b => b.TglMasuk)
            .ThenBy(b => b.LegacyStokId, StringComparer.Ordinal)
            .ToList();

        var remainingByStokId = destBalances.ToDictionary(b => b.LegacyStokId, b => b.QtySisa, StringComparer.Ordinal);
        var legacyOps = new List<LegacyStockWriteOperation>();
        var lineResults = new List<PostStockTransferVoidLineResult>(originalOuts.Count);

        foreach (var orig in originalOuts)
        {
            var matchingDest = destBalances
                .Where(b =>
                    string.Equals(b.BrgMasukReffId, orig.BrgMasukReffId, StringComparison.Ordinal)
                    && b.TglEd.Date == orig.TglEd.Date
                    && string.Equals((b.NoBatch ?? string.Empty).Trim(), (orig.NoBatch ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase)
                    && b.Hpp == orig.Hpp
                    && remainingByStokId[b.LegacyStokId] > 0)
                .ToList();

            var availableDest = matchingDest.Sum(b => remainingByStokId[b.LegacyStokId]);
            if (availableDest < orig.QtyOut)
            {
                return Task.FromResult(new PostStockTransferVoidConsequenceResult(
                    PostStockTransferVoidOutcomeEnum.InsufficientDestStock,
                    [],
                    orig.QtyOut - availableDest,
                    $"Insufficient stock at destination '{destLayananId}' for BrgId={request.BrgId}, BrgMasukReffId={orig.BrgMasukReffId}: required {orig.QtyOut}, available {availableDest}.",
                    request.BrgId,
                    orig.BrgMasukReffId));
            }

            var toDeplete = orig.QtyOut;
            var primaryDestStokId = string.Empty;
            foreach (var destRow in matchingDest)
            {
                if (toDeplete <= 0)
                    break;

                var avail = remainingByStokId[destRow.LegacyStokId];
                var take = Math.Min(avail, toDeplete);
                remainingByStokId[destRow.LegacyStokId] = avail - take;
                toDeplete -= take;

                if (string.IsNullOrEmpty(primaryDestStokId))
                    primaryDestStokId = destRow.LegacyStokId;

                legacyOps.Add(new LegacyStokDepleteWriteOperation(
                    new LegacyStokDepleteRequest(destRow.LegacyStokId, take)));
            }

            var legacyBukuInVoidId = LegacyStockIdGenerator.NextId("BK");
            legacyOps.Add(new LegacyReverseBukuWriteOperation(new LegacyReverseBukuWriteRequest(
                BrgId: orig.BrgId,
                BrgMasukReffId: orig.BrgMasukReffId,
                LayananId: destLayananId,
                QtyIn: 0m,
                QtyOut: orig.QtyOut,
                Hpp: orig.Hpp,
                TglEd: orig.TglEd,
                TglMutasi: request.TglMutasi,
                TrsReffId: voidTrsReffId,
                MovementKindString: VoidInKind,
                PoReffId: orig.PoReffId,
                NoBatch: orig.NoBatch,
                SatuanId: orig.SatuanId,
                LegacyBukuId: legacyBukuInVoidId)));

            var sourceStokIdIfRecreate = LegacyStockIdGenerator.NextId("ST");
            legacyOps.Add(new LegacyStokRestoreWriteOperation(new LegacyStokRestoreRequest(
                PreferredLegacyStokId: string.Empty,
                QtyIn: orig.QtyOut,
                BrgId: orig.BrgId,
                BrgMasukReffId: orig.BrgMasukReffId,
                LayananId: sourceLayananId,
                Hpp: orig.Hpp,
                TglEd: orig.TglEd,
                TglMasuk: orig.TglMutasi,
                TglMutasi: request.TglMutasi,
                TrsReffId: voidTrsReffId,
                PoReffId: orig.PoReffId,
                NoBatch: orig.NoBatch,
                SatuanId: orig.SatuanId,
                LegacyStokIdIfRecreate: sourceStokIdIfRecreate)));

            var legacyBukuOutVoidId = LegacyStockIdGenerator.NextId("BK");
            legacyOps.Add(new LegacyReverseBukuWriteOperation(new LegacyReverseBukuWriteRequest(
                BrgId: orig.BrgId,
                BrgMasukReffId: orig.BrgMasukReffId,
                LayananId: sourceLayananId,
                QtyIn: orig.QtyOut,
                QtyOut: 0m,
                Hpp: orig.Hpp,
                TglEd: orig.TglEd,
                TglMutasi: request.TglMutasi,
                TrsReffId: voidTrsReffId,
                MovementKindString: VoidOutKind,
                PoReffId: orig.PoReffId,
                NoBatch: orig.NoBatch,
                SatuanId: orig.SatuanId,
                LegacyBukuId: legacyBukuOutVoidId)));

            lineResults.Add(new PostStockTransferVoidLineResult(
                orig.BrgMasukReffId,
                legacyBukuOutVoidId,
                legacyBukuInVoidId,
                primaryDestStokId,
                sourceStokIdIfRecreate,
                orig.QtyOut));
        }

        _uow.Commit(new StockConsequenceDraft(
            BatchUpserts: [],
            MutasiInserts: [],
            BindingInserts: [],
            ScopeUpdates: [],
            LegacyOperations: legacyOps,
            UserId: request.UserId));

        return Task.FromResult(new PostStockTransferVoidConsequenceResult(
            PostStockTransferVoidOutcomeEnum.Success,
            lineResults,
            0m,
            string.Empty,
            string.Empty,
            string.Empty));
    }

    private static IReadOnlyList<LegacyStockJournalReadModel> FilterByLot(
        IReadOnlyList<LegacyStockJournalReadModel> journals,
        PostStockTransferVoidConsequenceCommand request)
    {
        IEnumerable<LegacyStockJournalReadModel> query = journals;

        if (request.StrictBatchFilter || !string.IsNullOrWhiteSpace(request.NoBatch))
        {
            var targetBatch = (request.NoBatch ?? string.Empty).Trim();
            query = query.Where(j =>
                string.Equals((j.NoBatch ?? string.Empty).Trim(), targetBatch, StringComparison.OrdinalIgnoreCase));
        }

        if (request.TglEd.HasValue)
        {
            var targetEd = request.TglEd.Value.Date;
            query = query.Where(j => j.TglEd.Date == targetEd);
        }

        return query.ToList();
    }

    private static IReadOnlyList<PostStockTransferVoidLineResult> PairIdempotentLines(
        IReadOnlyList<LegacyStockJournalReadModel> outVoids,
        IReadOnlyList<LegacyStockJournalReadModel> inVoids)
    {
        var remainingIns = inVoids.ToList();
        var results = new List<PostStockTransferVoidLineResult>(outVoids.Count);

        foreach (var outVoid in outVoids)
        {
            var matchIdx = remainingIns.FindIndex(i =>
                i.BrgMasukReffId == outVoid.BrgMasukReffId
                && i.TglEd.Date == outVoid.TglEd.Date
                && string.Equals((i.NoBatch ?? string.Empty).Trim(), (outVoid.NoBatch ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase)
                && i.QtyOut == outVoid.QtyIn);
            if (matchIdx < 0)
                matchIdx = 0;

            var inVoid = remainingIns[matchIdx];
            remainingIns.RemoveAt(matchIdx);

            results.Add(new PostStockTransferVoidLineResult(
                outVoid.BrgMasukReffId,
                outVoid.LegacyBukuId,
                inVoid.LegacyBukuId,
                string.Empty,
                string.Empty,
                outVoid.QtyIn));
        }

        return results;
    }
}
