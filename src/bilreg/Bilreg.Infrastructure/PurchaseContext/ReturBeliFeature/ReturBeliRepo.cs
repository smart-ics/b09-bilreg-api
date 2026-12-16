using Bilreg.Application.PurchaseContext.ReturBeliFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.PurchaseContext.PurchaseOrderFeature;
using Bilreg.Domain.PurchaseContext.ReturBeliFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Infrastructure.PurchaseContext.ReturBeliFeature;

public class ReturBeliRepo : IReturBeliRepo
{
    private static readonly DateTime SentinelDate = new(3000, 1, 1);
    private readonly IReturBeliDal _returBeliDal;
    private readonly IReturBeliItemDal _returBeliItemDal;

    public ReturBeliRepo(
        IReturBeliDal returBeliDal,
        IReturBeliItemDal returBeliItemDal)
    {
        _returBeliDal = returBeliDal;
        _returBeliItemDal = returBeliItemDal;
    }

    public void SaveChanges(ReturBeliModel model)
    {
        var headerDto = MapToHeaderDto(model);
        LoadEntity(model)
            .Match(
                onSome: _ => _returBeliDal.Update(headerDto),
                onNone: () => _returBeliDal.Insert(headerDto)
            );

        var listItemDtos = model.ListItem
            .Select(item => MapToItemDto(model.ReturBeliId, item))
            .ToList();
        _returBeliItemDal.Delete(model);
        _returBeliItemDal.Insert(listItemDtos);
    }

    public MayBe<ReturBeliModel> LoadEntity(IReturBeliKey key)
    {
        var dto = _returBeliDal.GetData(key);
        if (dto is null)
            return MayBe<ReturBeliModel>.None;

        var listItemDtos = _returBeliItemDal.ListData(key)?.ToList() ?? [];
        var items = listItemDtos.Select(MapToItemModel).ToList();

        var kompensasi = Enum.TryParse<KompensasiReturEnum>(dto.Kompensasi, true, out var parsedKompensasi)
            ? parsedKompensasi
            : KompensasiReturEnum.PotongHutang;

        var status = Enum.TryParse<ReturBeliStatusEnum>(dto.Status, true, out var parsedStatus)
            ? parsedStatus
            : ReturBeliStatusEnum.Draft;

        var createdDate = dto.CreatedAt != default && dto.CreatedAt.Year < 3000
            ? dto.CreatedAt
            : dto.ReturBeliDate;
        var createdAudit = new AuditInfoType(dto.CreatedBy ?? string.Empty, createdDate);
        var auditTrail = new AuditTrailType(createdAudit, AuditInfoType.Default, AuditInfoType.Default);

        if (!string.IsNullOrWhiteSpace(dto.ModifiedBy) && dto.ModifiedAt != default && dto.ModifiedAt.Year < 3000)
            auditTrail.Modif(dto.ModifiedBy, dto.ModifiedAt);

        if (!string.IsNullOrWhiteSpace(dto.VoidedBy) && dto.VoidedAt.HasValue && dto.VoidedAt.Value != default && dto.VoidedAt.Value.Year < 3000)
            auditTrail.Batal(dto.VoidedBy, dto.VoidedAt.Value);

        var confirmedAudit = !string.IsNullOrWhiteSpace(dto.ConfirmedBy) && dto.ConfirmedAt.HasValue && dto.ConfirmedAt.Value != default && dto.ConfirmedAt.Value.Year < 3000
            ? new AuditInfoType(dto.ConfirmedBy, dto.ConfirmedAt.Value)
            : AuditInfoType.Default;

        var model = new ReturBeliModel(
            dto.ReturBeliId,
            dto.ReturBeliDate,
            new PartnerReff(dto.SupplierId, dto.SupplierName),
            new LayananReff(dto.GudangId, dto.GudangName),
            dto.DoReffId,
            dto.AlasanRetur,
            kompensasi,
            status,
            dto.SubTotal,
            dto.TaxTotal,
            dto.Pembulatan,
            dto.GrandTotal,
            confirmedAudit,
            auditTrail,
            dto.VoidReason,
            items,
            dto.CreatedUserName,
            dto.ModifiedUserName,
            dto.ConfirmedUserName,
            dto.VoidedUserName);

        return MayBe.From(model);
    }

    public MayBe<IEnumerable<ReturBeliView>> ListData(Periode filter)
    {
        var listDto = _returBeliDal.ListData(filter)?.ToList() ?? [];
        var result = listDto.Select(dto =>
        {
            var kompensasi = Enum.TryParse<KompensasiReturEnum>(dto.Kompensasi, true, out var parsedKompensasi)
                ? parsedKompensasi
                : KompensasiReturEnum.PotongHutang;

            var status = Enum.TryParse<ReturBeliStatusEnum>(dto.Status, true, out var parsedStatus)
                ? parsedStatus
                : ReturBeliStatusEnum.Draft;

            return new ReturBeliView(
                dto.ReturBeliId,
                dto.ReturBeliDate,
                new PartnerReff(dto.SupplierId, dto.SupplierName),
                new LayananReff(dto.GudangId, dto.GudangName),
                dto.DoReffId,
                dto.AlasanRetur,
                kompensasi,
                status,
                dto.SubTotal,
                dto.TaxTotal,
                dto.Pembulatan,
                dto.GrandTotal);
        });

        return MayBe.From(result);
    }

    private static ReturBeliDto MapToHeaderDto(ReturBeliModel model)
    {
        var isModified = model.AuditTrail.Modified != null &&
                         !model.AuditTrail.Modified.IsEmpty &&
                         model.AuditTrail.Modified.Timestamp != default &&
                         model.AuditTrail.Modified.Timestamp.Year < 3000;

        var isConfirmed = !model.Confirmed.IsEmpty &&
                          model.Confirmed.Timestamp != default &&
                          model.Confirmed.Timestamp.Year < 3000;

        var isVoided = model.Status == ReturBeliStatusEnum.Voided &&
                       model.AuditTrail.Voided != null &&
                       !model.AuditTrail.Voided.IsEmpty &&
                       model.AuditTrail.Voided.Timestamp != default &&
                       model.AuditTrail.Voided.Timestamp.Year < 3000;

        return new ReturBeliDto
        {
            ReturBeliId = model.ReturBeliId,
            ReturBeliDate = model.ReturBeliDate,
            SupplierId = model.Supplier.PartnerId,
            SupplierName = model.Supplier.PartnerName,
            GudangId = model.Gudang.LayananId,
            GudangName = model.Gudang.LayananName,
            DoReffId = model.DoReffId,
            AlasanRetur = model.AlasanRetur,
            Kompensasi = model.Kompensasi.ToString(),
            Status = model.Status.ToString(),
            SubTotal = model.SubTotal,
            TaxTotal = model.TaxTotal,
            Pembulatan = model.Pembulatan,
            GrandTotal = model.GrandTotal,
            CreatedBy = model.AuditTrail.Created.UserId,
            CreatedAt = model.AuditTrail.Created.Timestamp != default ? model.AuditTrail.Created.Timestamp : DateTime.Now,
            ModifiedBy = isModified ? model.AuditTrail.Modified!.UserId : string.Empty,
            ModifiedAt = isModified ? model.AuditTrail.Modified!.Timestamp : SentinelDate,
            ConfirmedBy = isConfirmed ? model.Confirmed.UserId : string.Empty,
            ConfirmedAt = isConfirmed ? model.Confirmed.Timestamp : null,
            VoidedBy = isVoided ? model.AuditTrail.Voided!.UserId : string.Empty,
            VoidedAt = isVoided ? model.AuditTrail.Voided!.Timestamp : null,
            VoidReason = model.VoidReason
        };
    }

    private static ReturBeliItemDto MapToItemDto(string returBeliId, ReturBeliItemType item)
    {
        return new ReturBeliItemDto
        {
            ReturBeliId = returBeliId,
            NoUrut = item.NoUrut,
            BrgId = item.Brg.BrgId,
            BrgName = item.Brg.BrgName,
            SatuanId = item.Satuan.SatuanId,
            SatuanName = item.Satuan.SatuanName,
            Konversi = item.Konversi,
            Qty = item.Qty,
            QtyDasar = item.QtyDasar,
            NoBatch = item.NoBatch,
            TglEd = item.TglEd,
            HargaRetur = item.HargaRetur,
            SubTotal = item.SubTotal,
            TaxPercentage = item.TaxPercentage,
            Tax = item.Tax,
            Total = item.Total
        };
    }

    private static ReturBeliItemType MapToItemModel(ReturBeliItemDto dto)
    {
        return new ReturBeliItemType(
            dto.NoUrut,
            new BrgReff(dto.BrgId, dto.BrgName),
            new SatuanType(dto.SatuanId, dto.SatuanName),
            dto.Konversi > 0 ? dto.Konversi : 1,
            dto.Qty,
            dto.QtyDasar,
            dto.NoBatch,
            dto.TglEd,
            dto.HargaRetur,
            dto.SubTotal,
            dto.TaxPercentage,
            dto.Tax,
            dto.Total);
    }
}
