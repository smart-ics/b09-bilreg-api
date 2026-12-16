using Ardalis.GuardClauses;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature.UseCases;
using Bilreg.Application.PurchaseContext.PurchaseOrderFeature;
using Bilreg.Domain.PurchaseContext.ReturBeliFeature;
using MediatR;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.PurchaseContext.ReturBeliFeature.UseCases;

public record ReturBeliConfirmCommand(
    string ReturBeliId,
    string UserId,
    DateTime? ConfirmedAt = null
) : IRequest<ReturBeliConfirmResponse>, IReturBeliKey;

public record ReturBeliConfirmResponse(
    string ReturBeliId,
    string Status
);

public class ReturBeliConfirmHandler
    : IRequestHandler<ReturBeliConfirmCommand, ReturBeliConfirmResponse>
{
    private readonly IReturBeliRepo _returBeliRepo;
    private readonly IPartnerRepo _partnerRepo;
    private readonly ILayananRepo _layananRepo;
    private readonly IBrgRepo _brgRepo;
    private readonly IReturBeliQueryDal _returBeliQueryDal;
    private readonly IMediator _mediator;
    private readonly ITglJamProvider _tglJamProvider;

    public ReturBeliConfirmHandler(
        IReturBeliRepo returBeliRepo,
        IPartnerRepo partnerRepo,
        ILayananRepo layananRepo,
        IBrgRepo brgRepo,
        IReturBeliQueryDal returBeliQueryDal,
        IMediator mediator,
        ITglJamProvider tglJamProvider)
    {
        _returBeliRepo = returBeliRepo;
        _partnerRepo = partnerRepo;
        _layananRepo = layananRepo;
        _brgRepo = brgRepo;
        _returBeliQueryDal = returBeliQueryDal;
        _mediator = mediator;
        _tglJamProvider = tglJamProvider;
    }

    public ReturBeliConfirmHandler(
        IReturBeliRepo returBeliRepo,
        IPartnerRepo partnerRepo,
        ILayananRepo layananRepo,
        IBrgRepo brgRepo,
        IReturBeliQueryDal returBeliQueryDal,
        IMediator mediator)
        : this(returBeliRepo, partnerRepo, layananRepo, brgRepo, returBeliQueryDal, mediator, new DefaultTglJamProvider())
    {
    }

    private sealed class DefaultTglJamProvider : ITglJamProvider
    {
        public DateTime Now => DateTime.Now;
    }

    public async Task<ReturBeliConfirmResponse> Handle(
        ReturBeliConfirmCommand request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.ReturBeliId, nameof(request.ReturBeliId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        var model = _returBeliRepo.LoadEntity(ReturBeliModel.Key(request.ReturBeliId))
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"Dokumen retur beli '{request.ReturBeliId}' tidak ditemukan.")
            );

        if (model.Status == ReturBeliStatusEnum.Confirmed)
            throw new InvalidOperationException("Dokumen sudah berstatus Confirmed.");
        if (model.Status == ReturBeliStatusEnum.Voided)
            throw new InvalidOperationException("Dokumen yang sudah dibatalkan tidak dapat dikonfirmasi.");
        if (model.Status != ReturBeliStatusEnum.Draft)
            throw new InvalidOperationException($"Hanya dokumen berstatus Draft yang dapat dikonfirmasi. Status saat ini: {model.Status}.");

        var items = model.ListItem.ToList();
        if (items.Count == 0)
            throw new InvalidOperationException("Tidak dapat mengonfirmasi dokumen yang tidak memiliki item.");

        var supplier = ReturBeliMasterValidator.LoadActiveSupplier(_partnerRepo, model.Supplier.PartnerId);
        ReturBeliMasterValidator.ValidateMandatoryDoReference(_returBeliQueryDal, model.DoReffId, supplier.PartnerId);
        ReturBeliMasterValidator.LoadValidGudang(_layananRepo, model.Gudang.LayananId);
        foreach (var item in items)
            ReturBeliMasterValidator.ValidateExistingItem(_brgRepo, item);

        var confirmedAt = request.ConfirmedAt ?? _tglJamProvider.Now;
        using var trans = TransHelper.NewScope();

        var stockCmd = new PostPurchaseReturnConsequenceCommand(
            TrsReffId: model.ReturBeliId,
            LayananId: model.Gudang.LayananId,
            TglMutasi: confirmedAt,
            UserId: request.UserId,
            Items: items.Select(x => new PurchaseReturnStockItemRequest(
                x.Brg.BrgId,
                x.QtyDasar,
                string.IsNullOrWhiteSpace(x.NoBatch) ? null : x.NoBatch,
                x.TglEd)).ToList(),
            PreferredDoReffId: string.IsNullOrWhiteSpace(model.DoReffId) ? null : model.DoReffId);

        var stockResult = await _mediator.Send(stockCmd, cancellationToken);
        if (stockResult == null ||
            (stockResult.Outcome != PostPurchaseReturnOutcomeEnum.Success &&
             stockResult.Outcome != PostPurchaseReturnOutcomeEnum.Idempotent))
        {
            var reason = stockResult?.Outcome == PostPurchaseReturnOutcomeEnum.InsufficientStock
                ? $"Stok tidak mencukupi untuk barang '{stockResult.FailedBrgId}' (kurang {stockResult.ShortfallQty})."
                : stockResult?.InconsistencyReason ?? "Gagal memposting konsekuensi stok retur beli.";
            throw new InvalidOperationException(reason);
        }

        model.Confirm(request.UserId, confirmedAt);
        _returBeliRepo.SaveChanges(model);

        trans.Complete();

        return new ReturBeliConfirmResponse(model.ReturBeliId, model.Status.ToString());
    }
}
