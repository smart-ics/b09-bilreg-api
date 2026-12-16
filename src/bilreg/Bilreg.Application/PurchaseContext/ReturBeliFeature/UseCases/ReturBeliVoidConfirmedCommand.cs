using Ardalis.GuardClauses;
using Bilreg.Application.InventoryContext.StockLedgerFeature.UseCases;
using Bilreg.Domain.PurchaseContext.ReturBeliFeature;
using MediatR;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.PurchaseContext.ReturBeliFeature.UseCases;

public record ReturBeliVoidConfirmedCommand(
    string ReturBeliId,
    string UserId,
    string VoidReason,
    DateTime? VoidedAt = null
) : IRequest<ReturBeliVoidConfirmedResponse>, IReturBeliKey;

public record ReturBeliVoidConfirmedResponse(
    string ReturBeliId,
    string Status
);

public class ReturBeliVoidConfirmedHandler
    : IRequestHandler<ReturBeliVoidConfirmedCommand, ReturBeliVoidConfirmedResponse>
{
    private readonly IReturBeliRepo _returBeliRepo;
    private readonly IMediator _mediator;
    private readonly ITglJamProvider _tglJamProvider;

    public ReturBeliVoidConfirmedHandler(
        IReturBeliRepo returBeliRepo,
        IMediator mediator,
        ITglJamProvider tglJamProvider)
    {
        _returBeliRepo = returBeliRepo;
        _mediator = mediator;
        _tglJamProvider = tglJamProvider;
    }

    public ReturBeliVoidConfirmedHandler(
        IReturBeliRepo returBeliRepo,
        IMediator mediator)
        : this(returBeliRepo, mediator, new DefaultTglJamProvider())
    {
    }

    private sealed class DefaultTglJamProvider : ITglJamProvider
    {
        public DateTime Now => DateTime.Now;
    }

    public async Task<ReturBeliVoidConfirmedResponse> Handle(
        ReturBeliVoidConfirmedCommand request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.ReturBeliId, nameof(request.ReturBeliId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));
        if (string.IsNullOrWhiteSpace(request.VoidReason))
            throw new ArgumentException("Alasan pembatalan (VoidReason) wajib diisi untuk dokumen yang sudah dikonfirmasi.", nameof(request.VoidReason));

        var model = _returBeliRepo.LoadEntity(ReturBeliModel.Key(request.ReturBeliId))
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"Dokumen retur beli '{request.ReturBeliId}' tidak ditemukan.")
            );

        if (model.Status == ReturBeliStatusEnum.Voided)
            throw new InvalidOperationException("Dokumen sudah dibatalkan sebelumnya.");
        if (model.Status != ReturBeliStatusEnum.Confirmed)
            throw new InvalidOperationException("Hanya dokumen berstatus Confirmed yang dapat dibatalkan melalui VoidConfirmed.");

        var voidedAt = request.VoidedAt ?? _tglJamProvider.Now;

        using var trans = TransHelper.NewScope();

        var voidCmd = new PostPurchaseReturnVoidConsequenceCommand(
            OriginalTrsReffId: model.ReturBeliId,
            TglMutasi: voidedAt,
            UserId: request.UserId,
            VoidTrsReffId: model.ReturBeliId);

        var voidResult = await _mediator.Send(voidCmd, cancellationToken);
        if (voidResult == null ||
            (voidResult.Outcome != PostPurchaseReturnVoidOutcomeEnum.Success &&
             voidResult.Outcome != PostPurchaseReturnVoidOutcomeEnum.Idempotent))
        {
            var reason = !string.IsNullOrWhiteSpace(voidResult?.InconsistencyReason)
                ? voidResult.InconsistencyReason
                : $"Gagal membalikkan konsekuensi stok retur beli '{model.ReturBeliId}' (Outcome: {voidResult?.Outcome}).";
            throw new InvalidOperationException(reason);
        }

        model.VoidConfirmed(request.UserId, voidedAt, request.VoidReason);
        _returBeliRepo.SaveChanges(model);

        trans.Complete();

        return new ReturBeliVoidConfirmedResponse(model.ReturBeliId, model.Status.ToString());
    }
}
