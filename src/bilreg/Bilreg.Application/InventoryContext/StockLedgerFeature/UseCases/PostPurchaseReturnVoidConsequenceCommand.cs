using Ardalis.GuardClauses;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using MediatR;

namespace Bilreg.Application.InventoryContext.StockLedgerFeature.UseCases;

/// <summary>
/// Post Purchase Return Void Consequence (reverse-journal RB_V on tb_buku + RestoreStok on tb_stok).
/// </summary>
public record PostPurchaseReturnVoidConsequenceCommand(
    string OriginalTrsReffId,
    DateTime TglMutasi,
    string UserId,
    string? VoidTrsReffId = null) : IRequest<PostPurchaseReturnVoidConsequenceResult>;

public enum PostPurchaseReturnVoidOutcomeEnum
{
    Success = 0,
    Idempotent = 1,
    OriginalNotFound = 2,
    AbortedInconsistent = 3
}

public record PostPurchaseReturnVoidLineResult(
    string BrgId,
    string BrgMasukReffId,
    string OriginalLegacyBukuId,
    decimal QtyRestored,
    string NoBatch = "",
    DateTime TglEd = default,
    decimal Hpp = 0m,
    string PoReffId = "",
    string SatuanId = "");

public record PostPurchaseReturnVoidConsequenceResult(
    PostPurchaseReturnVoidOutcomeEnum Outcome,
    IReadOnlyList<PostPurchaseReturnVoidLineResult> Lines,
    string InconsistencyReason,
    string FailedBrgId,
    string FailedBrgMasukReffId);

public class PostPurchaseReturnVoidConsequenceHandler
    : IRequestHandler<PostPurchaseReturnVoidConsequenceCommand, PostPurchaseReturnVoidConsequenceResult>
{
    private const string OriginalLegacyKindString = "RB";
    private const string VoidLegacyKindString = "RB_V";

    private readonly ILegacyStockReadPort _legacyRead;
    private readonly IStockConsequenceUnitOfWork _uow;

    public PostPurchaseReturnVoidConsequenceHandler(
        ILegacyStockReadPort legacyRead,
        IStockConsequenceUnitOfWork uow)
    {
        _legacyRead = legacyRead;
        _uow = uow;
    }

    public Task<PostPurchaseReturnVoidConsequenceResult> Handle(
        PostPurchaseReturnVoidConsequenceCommand request,
        CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.OriginalTrsReffId);
        Guard.Against.NullOrWhiteSpace(request.UserId);

        var originalTrsReffId = request.OriginalTrsReffId.Trim();
        if (originalTrsReffId.Length > 10)
            throw new ArgumentException("OriginalTrsReffId must be at most 10 characters.", nameof(request.OriginalTrsReffId));

        var voidTrsReffId = string.IsNullOrWhiteSpace(request.VoidTrsReffId)
            ? originalTrsReffId
            : request.VoidTrsReffId.Trim();
        if (voidTrsReffId.Length > 10)
            throw new ArgumentException("VoidTrsReffId must be at most 10 characters.", nameof(request.VoidTrsReffId));

        var voidRefJournals = _legacyRead.ListJournalsBySource(voidTrsReffId);
        var isSameRef = string.Equals(voidTrsReffId, originalTrsReffId, StringComparison.Ordinal);
        var hasConflict = isSameRef
            ? voidRefJournals.Any(x => x.MovementKindString != VoidLegacyKindString && x.MovementKindString != OriginalLegacyKindString)
            : voidRefJournals.Any(x => x.MovementKindString != VoidLegacyKindString);

        if (hasConflict)
        {
            throw new InvalidOperationException(
                $"VoidTrsReffId={voidTrsReffId} already has non-purchase-return-void movements " +
                $"(expected only {VoidLegacyKindString}).");
        }

        var priorVoidJournals = voidRefJournals
            .Where(x => x.MovementKindString == VoidLegacyKindString)
            .ToList();

        if (priorVoidJournals.Count > 0)
        {
            var idempotentLines = priorVoidJournals
                .Select(j => new PostPurchaseReturnVoidLineResult(
                    j.BrgId,
                    j.BrgMasukReffId,
                    j.LegacyBukuId,
                    j.QtyIn,
                    j.NoBatch,
                    j.TglEd,
                    j.Hpp,
                    j.PoReffId,
                    j.SatuanId))
                .ToList();

            return Task.FromResult(new PostPurchaseReturnVoidConsequenceResult(
                PostPurchaseReturnVoidOutcomeEnum.Idempotent,
                idempotentLines,
                string.Empty,
                string.Empty,
                string.Empty));
        }

        var originalJournals = (isSameRef
                ? voidRefJournals
                : _legacyRead.ListJournalsBySource(originalTrsReffId))
            .Where(j => j.MovementKindString == OriginalLegacyKindString)
            .ToList();

        if (originalJournals.Count == 0)
        {
            return Task.FromResult(new PostPurchaseReturnVoidConsequenceResult(
                PostPurchaseReturnVoidOutcomeEnum.OriginalNotFound,
                [],
                $"No purchase-return tb_buku rows found for OriginalTrsReffId={originalTrsReffId}.",
                string.Empty,
                string.Empty));
        }

        var anomalous = originalJournals.FirstOrDefault(j => j.QtyOut <= 0m || j.QtyIn != 0m);
        if (anomalous is not null)
        {
            return Task.FromResult(new PostPurchaseReturnVoidConsequenceResult(
                PostPurchaseReturnVoidOutcomeEnum.AbortedInconsistent,
                [],
                $"Ambiguous tb_buku purchase-return rows for OriginalTrsReffId={originalTrsReffId}.",
                anomalous.BrgId,
                anomalous.BrgMasukReffId));
        }

        var legacyOps = new List<LegacyStockWriteOperation>();
        var lineResults = new List<PostPurchaseReturnVoidLineResult>();

        foreach (var orig in originalJournals)
        {
            legacyOps.Add(new LegacyReverseBukuWriteOperation(new LegacyReverseBukuWriteRequest(
                orig.BrgId,
                orig.BrgMasukReffId,
                orig.LayananId,
                orig.QtyOut,
                0m,
                orig.Hpp,
                orig.TglEd,
                request.TglMutasi,
                voidTrsReffId,
                VoidLegacyKindString,
                orig.PoReffId,
                orig.NoBatch,
                orig.SatuanId)));

            legacyOps.Add(new LegacyStokRestoreWriteOperation(new LegacyStokRestoreRequest(
                string.Empty,
                orig.QtyOut,
                orig.BrgId,
                orig.BrgMasukReffId,
                orig.LayananId,
                orig.Hpp,
                orig.TglEd,
                orig.TglMutasi,
                request.TglMutasi,
                voidTrsReffId,
                orig.PoReffId,
                orig.NoBatch,
                orig.SatuanId)));

            lineResults.Add(new PostPurchaseReturnVoidLineResult(
                orig.BrgId,
                orig.BrgMasukReffId,
                orig.LegacyBukuId,
                orig.QtyOut,
                orig.NoBatch,
                orig.TglEd,
                orig.Hpp,
                orig.PoReffId,
                orig.SatuanId));
        }

        _uow.Commit(new StockConsequenceDraft([], [], [], [], legacyOps, request.UserId));

        return Task.FromResult(new PostPurchaseReturnVoidConsequenceResult(
            PostPurchaseReturnVoidOutcomeEnum.Success,
            lineResults,
            string.Empty,
            string.Empty,
            string.Empty));
    }
}
