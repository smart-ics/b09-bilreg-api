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

public record ReturBeliDirectConfirmCommand(
    string SupplierId,
    string GudangId,
    string AlasanRetur,
    KompensasiReturEnum Kompensasi,
    string UserId,
    IEnumerable<ReturBeliItemCommand> Items,
    string? DoReffId = null,
    decimal Pembulatan = 0m,
    DateTime? ReturBeliDate = null,
    DateTime? ConfirmedAt = null
) : IRequest<ReturBeliDirectConfirmResponse>;

public record ReturBeliDirectConfirmResponse(
    string ReturBeliId,
    string Status
);

public class ReturBeliDirectConfirmHandler
    : IRequestHandler<ReturBeliDirectConfirmCommand, ReturBeliDirectConfirmResponse>
{
    private readonly IReturBeliRepo _returBeliRepo;
    private readonly IPartnerRepo _partnerRepo;
    private readonly ILayananRepo _layananRepo;
    private readonly IBrgRepo _brgRepo;
    private readonly IReturBeliQueryDal _returBeliQueryDal;
    private readonly IMediator _mediator;
    private readonly ITglJamProvider _tglJamProvider;

    public ReturBeliDirectConfirmHandler(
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

    public ReturBeliDirectConfirmHandler(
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

    public async Task<ReturBeliDirectConfirmResponse> Handle(
        ReturBeliDirectConfirmCommand request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.SupplierId, nameof(request.SupplierId));
        Guard.Against.NullOrWhiteSpace(request.GudangId, nameof(request.GudangId));
        Guard.Against.NullOrWhiteSpace(request.AlasanRetur, nameof(request.AlasanRetur));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        var items = request.Items?.ToList() ?? [];
        if (items.Count == 0)
            throw new ArgumentException("Daftar item retur beli tidak boleh kosong.", nameof(request.Items));

        var supplier = ReturBeliMasterValidator.LoadActiveSupplier(_partnerRepo, request.SupplierId);
        ReturBeliMasterValidator.ValidateMandatoryDoReference(_returBeliQueryDal, request.DoReffId, supplier.PartnerId);
        var gudang = ReturBeliMasterValidator.LoadValidGudang(_layananRepo, request.GudangId);

        var validatedItems = items
            .Select(item => (Item: item, Master: ReturBeliMasterValidator.ValidateAndResolveItem(_brgRepo, item)))
            .ToList();

        var confirmedAt = request.ConfirmedAt ?? _tglJamProvider.Now;
        var model = ReturBeliModel.Create(
            supplier,
            gudang.ToReff(),
            request.DoReffId,
            request.AlasanRetur,
            request.Kompensasi,
            0m,
            request.UserId,
            confirmedAt,
            request.ReturBeliDate);

        foreach (var (item, master) in validatedItems)
        {
            model.AddItem(
                master.Brg,
                master.Satuan,
                master.Konversi,
                item.Qty,
                master.NoBatch,
                item.TglEd,
                item.HargaRetur,
                item.TaxPercentage);
        }

        model.SetPembulatan(request.Pembulatan);

        using var trans = TransHelper.NewScope();

        var stockCmd = new PostPurchaseReturnConsequenceCommand(
            TrsReffId: model.ReturBeliId,
            LayananId: model.Gudang.LayananId,
            TglMutasi: confirmedAt,
            UserId: request.UserId,
            Items: model.ListItem.Select(x => new PurchaseReturnStockItemRequest(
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

        return new ReturBeliDirectConfirmResponse(model.ReturBeliId, model.Status.ToString());
    }
}
