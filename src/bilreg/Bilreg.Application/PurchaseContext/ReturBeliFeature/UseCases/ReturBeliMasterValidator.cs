using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.PurchaseContext.PurchaseOrderFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.PurchaseContext.PurchaseOrderFeature;
using Bilreg.Domain.PurchaseContext.ReturBeliFeature;

namespace Bilreg.Application.PurchaseContext.ReturBeliFeature.UseCases;

public record ReturBeliItemCommand(
    string BrgId,
    string SatuanId,
    decimal Qty,
    decimal HargaRetur,
    decimal TaxPercentage = 0m,
    string? NoBatch = null,
    DateTime? TglEd = null,
    int? Konversi = null
);

internal static class ReturBeliMasterValidator
{
    public static ReturBeliConfirmedDoReferenceDto ValidateMandatoryDoReference(
        IReturBeliQueryDal queryDal,
        string? doReffId,
        string supplierId)
    {
        if (string.IsNullOrWhiteSpace(doReffId))
            throw new ArgumentException("Referensi DO wajib diisi.", nameof(doReffId));

        var trimmedDoReffId = doReffId.Trim();
        if (trimmedDoReffId.Length > 10)
            throw new ArgumentException("Referensi DO maksimal 10 karakter.", nameof(doReffId));

        var doReference = queryDal.GetConfirmedDoReference(trimmedDoReffId)
            ?? throw new InvalidOperationException(
                $"Referensi DO '{trimmedDoReffId}' tidak ditemukan, belum berstatus Confirmed, atau sudah dibatalkan (Void).");

        var expectedSupplierId = supplierId.Trim();
        var actualSupplierId = doReference.SupplierId?.Trim() ?? string.Empty;
        if (!string.Equals(actualSupplierId, expectedSupplierId, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Referensi DO '{trimmedDoReffId}' milik pemasok '{actualSupplierId}', bukan pemasok '{expectedSupplierId}'.");
        }

        return doReference;
    }

    public static PartnerType LoadActiveSupplier(IPartnerRepo partnerRepo, string supplierId)
    {
        return partnerRepo.LoadEntity(new PartnerType(supplierId.Trim(), "-"))
            .Match(
                onSome: x => x,
                onNone: () => throw new InvalidOperationException(
                    $"Pemasok '{supplierId}' tidak ditemukan atau berstatus non-aktif.")
            );
    }

    public static LayananType LoadValidGudang(ILayananRepo layananRepo, string gudangId)
    {
        return layananRepo.LoadEntity(LayananType.Key(gudangId.Trim()))
            .Match(
                onSome: x => x,
                onNone: () => throw new InvalidOperationException(
                    $"Gudang / layanan '{gudangId}' tidak ditemukan.")
            );
    }

    public static ValidatedReturBeliItem ValidateAndResolveItem(
        IBrgRepo brgRepo,
        ReturBeliItemCommand item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (string.IsNullOrWhiteSpace(item.BrgId))
            throw new ArgumentException("Kode barang wajib diisi.", nameof(item.BrgId));
        if (string.IsNullOrWhiteSpace(item.SatuanId))
            throw new ArgumentException("Satuan barang wajib diisi.", nameof(item.SatuanId));

        var trimmedSatuanId = item.SatuanId.Trim();
        if (trimmedSatuanId.Length > 3)
            throw new ArgumentException("Kode satuan maksimal 3 karakter.", nameof(item.SatuanId));

        var trimmedBatch = string.IsNullOrWhiteSpace(item.NoBatch) ? string.Empty : item.NoBatch.Trim();
        if (trimmedBatch.Length > 15)
            throw new ArgumentException("Nomor lot/batch maksimal 15 karakter.", nameof(item.NoBatch));

        var brg = LoadActiveBrg(brgRepo, item.BrgId);
        var (satuan, expectedKonversi) = ResolveSatuan(brg, trimmedSatuanId);

        if (item.Konversi.HasValue && item.Konversi.Value != expectedKonversi)
        {
            throw new InvalidOperationException(
                $"Faktor konversi '{item.Konversi.Value}' untuk barang '{brg.BrgId}' satuan '{satuan.SatuanId}' tidak sesuai master ({expectedKonversi}).");
        }

        return new ValidatedReturBeliItem(brg, satuan, expectedKonversi, trimmedBatch);
    }

    public static void ValidateExistingItem(IBrgRepo brgRepo, ReturBeliItemType item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (string.IsNullOrWhiteSpace(item.Satuan.SatuanId) || item.Satuan.SatuanId.Trim().Length > 3)
            throw new InvalidOperationException($"Kode satuan '{item.Satuan.SatuanId}' pada barang '{item.Brg.BrgId}' tidak valid.");

        if (item.NoBatch.Trim().Length > 15)
            throw new InvalidOperationException($"Nomor lot/batch '{item.NoBatch}' pada barang '{item.Brg.BrgId}' melebihi 15 karakter.");

        var brg = LoadActiveBrg(brgRepo, item.Brg.BrgId);
        var (satuan, expectedKonversi) = ResolveSatuan(brg, item.Satuan.SatuanId.Trim());

        if (item.Konversi != expectedKonversi)
        {
            throw new InvalidOperationException(
                $"Faktor konversi '{item.Konversi}' untuk barang '{brg.BrgId}' satuan '{satuan.SatuanId}' tidak sesuai master ({expectedKonversi}).");
        }
    }

    private static IBrg LoadActiveBrg(IBrgRepo brgRepo, string brgId)
    {
        var brg = brgRepo.LoadEntity(new BrgKey(brgId.Trim()))
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"Barang '{brgId}' tidak ditemukan.")
            );

        if (!brg.IsAktif)
            throw new InvalidOperationException($"Barang '{brg.BrgName}' ({brg.BrgId}) berstatus non-aktif dan tidak dapat diretur.");

        return brg;
    }

    private static (SatuanType Satuan, int Konversi) ResolveSatuan(IBrg brg, string satuanId)
    {
        if (string.Equals(brg.SatuanKecil.SatuanId, satuanId, StringComparison.OrdinalIgnoreCase))
            return (brg.SatuanKecil, 1);

        if (!string.Equals(brg.SatuanBesar.SatuanId, brg.SatuanKecil.SatuanId, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(brg.SatuanBesar.SatuanId, satuanId, StringComparison.OrdinalIgnoreCase))
        {
            return (brg.SatuanBesar, brg.Konversi);
        }

        throw new InvalidOperationException(
            $"Satuan '{satuanId}' tidak terdaftar pada master barang '{brg.BrgName}' ({brg.BrgId}).");
    }
}

internal readonly record struct ValidatedReturBeliItem(
    IBrg Brg,
    SatuanType Satuan,
    int Konversi,
    string NoBatch);
