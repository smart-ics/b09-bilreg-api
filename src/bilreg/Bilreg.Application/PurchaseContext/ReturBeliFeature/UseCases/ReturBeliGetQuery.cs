using Ardalis.GuardClauses;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.PurchaseContext.PurchaseOrderFeature;
using Bilreg.Domain.PurchaseContext.ReturBeliFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using MediatR;

namespace Bilreg.Application.PurchaseContext.ReturBeliFeature.UseCases;

public record ReturBeliGetQuery(string ReturBeliId) : IRequest<ReturBeliGetResponse>, IReturBeliKey;

public record ReturBeliGetResponse(
    string ReturBeliId,
    string ReturBeliDate,
    PartnerReff Supplier,
    LayananReff Gudang,
    string DoReffId,
    string AlasanRetur,
    string Kompensasi,
    string Status,
    decimal SubTotal,
    decimal TaxTotal,
    decimal Pembulatan,
    decimal GrandTotal,
    ReturBeliGetAuditResponse Created,
    ReturBeliGetAuditResponse Modified,
    ReturBeliGetAuditResponse Confirmed,
    ReturBeliGetAuditResponse Voided,
    string VoidReason,
    IReadOnlyList<ReturBeliGetItemResponse> ListItem
);

public record ReturBeliGetAuditResponse(
    string UserId,
    string Timestamp,
    string UserName = ""
);

public record ReturBeliGetItemResponse(
    int NoUrut,
    string BrgId,
    string BrgName,
    string SatuanId,
    string SatuanName,
    int Konversi,
    decimal Qty,
    decimal QtyDasar,
    string NoBatch,
    string TglEd,
    decimal HargaRetur,
    decimal SubTotal,
    decimal TaxPercentage,
    decimal Tax,
    decimal Total
);

public class ReturBeliGetHandler : IRequestHandler<ReturBeliGetQuery, ReturBeliGetResponse>
{
    private readonly IReturBeliRepo _returBeliRepo;

    public ReturBeliGetHandler(IReturBeliRepo returBeliRepo)
    {
        _returBeliRepo = returBeliRepo;
    }

    public Task<ReturBeliGetResponse> Handle(ReturBeliGetQuery request, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.ReturBeliId);

        var model = _returBeliRepo.LoadEntity(request)
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"Retur Beli with ID '{request.ReturBeliId}' not found.")
            );

        return Task.FromResult(BuildResponse(model));
    }

    private static ReturBeliGetResponse BuildResponse(ReturBeliModel model)
    {
        var listItem = model.ListItem.Select(item => new ReturBeliGetItemResponse(
            item.NoUrut,
            item.Brg.BrgId,
            item.Brg.BrgName,
            item.Satuan.SatuanId,
            item.Satuan.SatuanName,
            item.Konversi,
            item.Qty,
            item.QtyDasar,
            item.NoBatch,
            item.TglEd != default && item.TglEd.Year < 3000
                ? item.TglEd.ToString("yyyy-MM-dd")
                : string.Empty,
            item.HargaRetur,
            item.SubTotal,
            item.TaxPercentage,
            item.Tax,
            item.Total
        )).ToList();

        return new ReturBeliGetResponse(
            model.ReturBeliId,
            model.ReturBeliDate.ToString("yyyy-MM-dd HH:mm:ss"),
            model.Supplier,
            model.Gudang,
            model.DoReffId,
            model.AlasanRetur,
            model.Kompensasi.ToString(),
            model.Status.ToString(),
            model.SubTotal,
            model.TaxTotal,
            model.Pembulatan,
            model.GrandTotal,
            BuildAudit(model.AuditTrail?.Created, model.CreatedUserName),
            BuildAudit(model.AuditTrail?.Modified, model.ModifiedUserName),
            BuildAudit(model.Confirmed, model.ConfirmedUserName),
            BuildAudit(model.AuditTrail?.Voided, model.VoidedUserName),
            model.VoidReason,
            listItem
        );
    }

    private static ReturBeliGetAuditResponse BuildAudit(AuditInfoType? info, string userName)
    {
        if (info is null)
            return new ReturBeliGetAuditResponse(string.Empty, string.Empty, userName);

        var timestamp = info.Timestamp != default && info.Timestamp.Year < 3000
            ? info.Timestamp.ToString("yyyy-MM-dd HH:mm:ss")
            : string.Empty;

        return new ReturBeliGetAuditResponse(info.UserId, timestamp, userName);
    }
}
