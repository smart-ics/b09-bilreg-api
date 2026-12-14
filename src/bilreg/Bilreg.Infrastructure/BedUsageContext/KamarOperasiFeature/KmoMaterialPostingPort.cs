using Bilreg.Application.ApotekContext.PenjualanFeature.UseCases;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.InventoryContext.PakaiBrgFeature.UseCases;
using Bilreg.Application.InventoryContext.StockLedgerFeature.UseCases;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using MediatR;

namespace Bilreg.Infrastructure.BedUsageContext.KamarOperasiFeature;

public sealed class KmoMaterialPostingPort : IKmoMaterialPostingPort
{
    private readonly IMediator _mediator;
    private readonly IBrgRepo _brgRepo;

    public KmoMaterialPostingPort(IMediator mediator, IBrgRepo brgRepo)
    {
        _mediator = mediator;
        _brgRepo = brgRepo;
    }

    public async Task EnsureStockAvailableAsync(
        string brgId,
        string layananId,
        decimal qty,
        CancellationToken cancellationToken = default)
    {
        var availability = await _mediator.Send(
            new GetAvailabilityAtLocationQuery(brgId, layananId),
            cancellationToken);

        var totalAvailable = availability.Candidates.Sum(x => x.QtySisa);
        if (totalAvailable < qty)
        {
            throw new KmoBusinessException(
                KmoErrorCodes.MaterialInsufficientStock,
                $"Stok barang '{brgId}' di layanan '{layananId}' tidak mencukupi. Tersedia: {totalAvailable}, dibutuhkan: {qty}.",
                422,
                new { brgId, layananId, available = totalAvailable, requested = qty });
        }
    }

    public async Task<KmoPakaiBrgPostResult> PostPakaiBrgAsync(
        string layananId,
        string actorId,
        string keterangan,
        IReadOnlyList<KmoPakaiBrgLineRequest> items,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var cmd = new PakaiBrgCreateCommand(
                LayananId: layananId,
                UserId: actorId,
                Keterangan: keterangan,
                ListItem: items.Select(x => new PakaiBrgCreateItemRequest(
                    BrgId: x.BrgId,
                    Qty: x.Qty,
                    TglEd: x.TglEd,
                    KeteranganItem: x.KeteranganItem)));

            var result = await _mediator.Send(cmd, cancellationToken);
            return new KmoPakaiBrgPostResult(
                result.PakaiBrgId,
                result.TglPakai,
                result.TotalNilai,
                result.JumlahItem);
        }
        catch (InvalidOperationException ex) when (
            ex.Message.Contains("tidak mencukupi", StringComparison.OrdinalIgnoreCase) ||
            ex.Message.Contains("Insufficient", StringComparison.OrdinalIgnoreCase))
        {
            throw new KmoBusinessException(
                KmoErrorCodes.MaterialInsufficientStock,
                ex.Message,
                422);
        }
    }

    public async Task VoidPakaiBrgAsync(
        string pakaiBrgId,
        string actorId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        await _mediator.Send(new PakaiBrgVoidCommand(pakaiBrgId, actorId, reason), cancellationToken);
    }

    public async Task<string> PostDirectSaleAsync(
        string regId,
        string dokterId,
        string layananId,
        string actorId,
        DateTime transactionDate,
        IReadOnlyList<KmoDirectSaleLineRequest> items,
        CancellationToken cancellationToken = default)
    {
        var saleItems = new List<PenjualanDirectItemInput>(items.Count);
        foreach (var item in items)
        {
            var brg = _brgRepo.LoadEntity(new BrgKey(item.BrgId))
                .Match(
                    onSome: x => x,
                    onNone: () => throw new KmoBusinessException(
                        "KMO_MATERIAL_NOT_FOUND",
                        $"Barang '{item.BrgId}' tidak ditemukan.",
                        404));

            var satuanId = brg.SatuanKecil?.SatuanId ?? "-";
            var satuanName = brg.SatuanKecil?.SatuanName ?? "-";

            saleItems.Add(new PenjualanDirectItemInput(
                BrgId: brg.BrgId,
                BrgName: brg.BrgName,
                SatuanId: satuanId,
                SatuanName: satuanName,
                Qty: item.Qty));
        }

        var cmd = new PenjualanCreateDirectCmd(
            UserId: actorId,
            RegId: regId,
            DokterId: dokterId,
            LayananId: layananId,
            Items: saleItems,
            TransactionDate: transactionDate);

        try
        {
            return await _mediator.Send(cmd, cancellationToken);
        }
        catch (InvalidOperationException ex) when (
            ex.Message.Contains("tidak mencukupi", StringComparison.OrdinalIgnoreCase) ||
            ex.Message.Contains("Insufficient", StringComparison.OrdinalIgnoreCase))
        {
            throw new KmoBusinessException(
                KmoErrorCodes.MaterialInsufficientStock,
                ex.Message,
                422);
        }
    }

    public async Task VoidDirectSaleAsync(
        string penjualanId,
        string actorId,
        string reason,
        DateTime voidAt,
        CancellationToken cancellationToken = default)
    {
        await _mediator.Send(new PenjualanVoidCmd(actorId, penjualanId, reason, voidAt), cancellationToken);
    }
}
