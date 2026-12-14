namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature;

public sealed record KmoPakaiBrgLineRequest(
    string MaterialLineId,
    string BrgId,
    decimal Qty,
    DateTime? TglEd,
    string KeteranganItem);

public sealed record KmoPakaiBrgPostResult(
    string PakaiBrgId,
    DateTime TglPakai,
    decimal TotalNilai,
    int JumlahItem);

public sealed record KmoDirectSaleLineRequest(
    string MaterialLineId,
    string BrgId,
    decimal Qty);

public interface IKmoMaterialPostingPort
{
    Task EnsureStockAvailableAsync(
        string brgId,
        string layananId,
        decimal qty,
        CancellationToken cancellationToken = default);

    Task<KmoPakaiBrgPostResult> PostPakaiBrgAsync(
        string layananId,
        string actorId,
        string keterangan,
        IReadOnlyList<KmoPakaiBrgLineRequest> items,
        CancellationToken cancellationToken = default);

    Task VoidPakaiBrgAsync(
        string pakaiBrgId,
        string actorId,
        string reason,
        CancellationToken cancellationToken = default);

    Task<string> PostDirectSaleAsync(
        string regId,
        string dokterId,
        string layananId,
        string actorId,
        DateTime transactionDate,
        IReadOnlyList<KmoDirectSaleLineRequest> items,
        CancellationToken cancellationToken = default);

    Task VoidDirectSaleAsync(
        string penjualanId,
        string actorId,
        string reason,
        DateTime voidAt,
        CancellationToken cancellationToken = default);
}
