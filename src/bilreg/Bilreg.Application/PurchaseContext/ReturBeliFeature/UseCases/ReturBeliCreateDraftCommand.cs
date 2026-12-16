using Ardalis.GuardClauses;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.PurchaseContext.PurchaseOrderFeature;
using Bilreg.Domain.PurchaseContext.ReturBeliFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.PurchaseContext.ReturBeliFeature.UseCases;

public record ReturBeliCreateDraftCommand(
    string SupplierId,
    string GudangId,
    string AlasanRetur,
    KompensasiReturEnum Kompensasi,
    string UserId,
    IEnumerable<ReturBeliItemCommand> Items,
    string? DoReffId = null,
    decimal Pembulatan = 0m,
    DateTime? ReturBeliDate = null
) : IRequest<ReturBeliCreateDraftResponse>;

public record ReturBeliCreateDraftResponse(string ReturBeliId);

public class ReturBeliCreateDraftHandler
    : IRequestHandler<ReturBeliCreateDraftCommand, ReturBeliCreateDraftResponse>
{
    private readonly IReturBeliRepo _returBeliRepo;
    private readonly IPartnerRepo _partnerRepo;
    private readonly ILayananRepo _layananRepo;
    private readonly IBrgRepo _brgRepo;
    private readonly IReturBeliQueryDal _returBeliQueryDal;
    private readonly ITglJamProvider _tglJamProvider;

    public ReturBeliCreateDraftHandler(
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

    public ReturBeliCreateDraftHandler(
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

    public Task<ReturBeliCreateDraftResponse> Handle(
        ReturBeliCreateDraftCommand request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.SupplierId, nameof(request.SupplierId));
        Guard.Against.NullOrWhiteSpace(request.GudangId, nameof(request.GudangId));
        Guard.Against.NullOrWhiteSpace(request.AlasanRetur, nameof(request.AlasanRetur));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        var items = request.Items?.ToList() ?? [];
        if (items.Count == 0)
            throw new ArgumentException("Daftar item draf retur beli tidak boleh kosong.", nameof(request.Items));

        var supplier = ReturBeliMasterValidator.LoadActiveSupplier(_partnerRepo, request.SupplierId);
        ReturBeliMasterValidator.ValidateMandatoryDoReference(_returBeliQueryDal, request.DoReffId, supplier.PartnerId);
        var gudang = ReturBeliMasterValidator.LoadValidGudang(_layananRepo, request.GudangId);

        var validatedItems = items
            .Select(item => (Item: item, Master: ReturBeliMasterValidator.ValidateAndResolveItem(_brgRepo, item)))
            .ToList();

        var now = _tglJamProvider.Now;
        var model = ReturBeliModel.Create(
            supplier,
            gudang.ToReff(),
            request.DoReffId,
            request.AlasanRetur,
            request.Kompensasi,
            0m,
            request.UserId,
            now,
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
        _returBeliRepo.SaveChanges(model);

        return Task.FromResult(new ReturBeliCreateDraftResponse(model.ReturBeliId));
    }
}
