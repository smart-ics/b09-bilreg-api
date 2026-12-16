using Ardalis.GuardClauses;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.PurchaseContext.PurchaseOrderFeature;
using Bilreg.Domain.PurchaseContext.ReturBeliFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.PurchaseContext.ReturBeliFeature.UseCases;

public record ReturBeliUpdateDraftCommand(
    string ReturBeliId,
    string SupplierId,
    string GudangId,
    string AlasanRetur,
    KompensasiReturEnum Kompensasi,
    string UserId,
    IEnumerable<ReturBeliItemCommand> Items,
    string? DoReffId = null,
    decimal Pembulatan = 0m,
    DateTime? ReturBeliDate = null
) : IRequest<ReturBeliUpdateDraftResponse>, IReturBeliKey;

public record ReturBeliUpdateDraftResponse(
    string ReturBeliId,
    string Status = "Draft"
);

public class ReturBeliUpdateDraftHandler
    : IRequestHandler<ReturBeliUpdateDraftCommand, ReturBeliUpdateDraftResponse>
{
    private readonly IReturBeliRepo _returBeliRepo;
    private readonly IPartnerRepo _partnerRepo;
    private readonly ILayananRepo _layananRepo;
    private readonly IBrgRepo _brgRepo;
    private readonly IReturBeliQueryDal _returBeliQueryDal;
    private readonly ITglJamProvider _tglJamProvider;

    public ReturBeliUpdateDraftHandler(
        IReturBeliRepo returBeliRepo,
        IPartnerRepo partnerRepo,
        ILayananRepo layananRepo,
        IBrgRepo brgRepo,
        IReturBeliQueryDal returBeliQueryDal,
        ITglJamProvider tglJamProvider)
    {
        _returBeliRepo = returBeliRepo;
        _partnerRepo = partnerRepo;
        _layananRepo = layananRepo;
        _brgRepo = brgRepo;
        _returBeliQueryDal = returBeliQueryDal;
        _tglJamProvider = tglJamProvider;
    }

    public ReturBeliUpdateDraftHandler(
        IReturBeliRepo returBeliRepo,
        IPartnerRepo partnerRepo,
        ILayananRepo layananRepo,
        IBrgRepo brgRepo,
        IReturBeliQueryDal returBeliQueryDal)
        : this(returBeliRepo, partnerRepo, layananRepo, brgRepo, returBeliQueryDal, new DefaultTglJamProvider())
    {
    }

    private sealed class DefaultTglJamProvider : ITglJamProvider
    {
        public DateTime Now => DateTime.Now;
    }

    public Task<ReturBeliUpdateDraftResponse> Handle(
        ReturBeliUpdateDraftCommand request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.ReturBeliId, nameof(request.ReturBeliId));
        Guard.Against.NullOrWhiteSpace(request.SupplierId, nameof(request.SupplierId));
        Guard.Against.NullOrWhiteSpace(request.GudangId, nameof(request.GudangId));
        Guard.Against.NullOrWhiteSpace(request.AlasanRetur, nameof(request.AlasanRetur));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        var items = request.Items?.ToList() ?? [];
        if (items.Count == 0)
            throw new ArgumentException("Daftar item draf retur beli tidak boleh kosong.", nameof(request.Items));

        var model = _returBeliRepo.LoadEntity(ReturBeliModel.Key(request.ReturBeliId))
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"Dokumen retur beli '{request.ReturBeliId}' tidak ditemukan.")
            );

        if (model.Status == ReturBeliStatusEnum.Confirmed)
            throw new InvalidOperationException("Dokumen sudah berstatus Confirmed.");
        if (model.Status == ReturBeliStatusEnum.Voided)
            throw new InvalidOperationException("Dokumen yang sudah dibatalkan tidak dapat diubah.");
        if (model.Status != ReturBeliStatusEnum.Draft)
            throw new InvalidOperationException($"Hanya dokumen berstatus Draft yang dapat diubah. Status saat ini: {model.Status}.");

        var supplier = ReturBeliMasterValidator.LoadActiveSupplier(_partnerRepo, request.SupplierId);
        ReturBeliMasterValidator.ValidateMandatoryDoReference(_returBeliQueryDal, request.DoReffId, supplier.PartnerId);
        var gudang = ReturBeliMasterValidator.LoadValidGudang(_layananRepo, request.GudangId);

        var validatedItems = items
            .Select(item => (Item: item, Master: ReturBeliMasterValidator.ValidateAndResolveItem(_brgRepo, item)))
            .ToList();

        model.ClearItems();
        if (request.ReturBeliDate.HasValue)
            model.UpdateReturBeliDate(request.ReturBeliDate.Value);
        model.UpdateSupplier(supplier.ToReff());
        model.UpdateGudang(gudang.ToReff());
        model.UpdateDoReffId(request.DoReffId);
        model.UpdateAlasanRetur(request.AlasanRetur);
        model.UpdateKompensasi(request.Kompensasi);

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
        model.SetModified(request.UserId, _tglJamProvider.Now);

        _returBeliRepo.SaveChanges(model);

        return Task.FromResult(new ReturBeliUpdateDraftResponse(model.ReturBeliId, model.Status.ToString()));
    }
}
