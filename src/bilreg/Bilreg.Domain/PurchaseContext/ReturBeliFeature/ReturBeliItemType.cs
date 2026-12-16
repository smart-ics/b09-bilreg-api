using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext.StockLedgerFeature;

namespace Bilreg.Domain.PurchaseContext.ReturBeliFeature;

public record ReturBeliItemType
{
    public ReturBeliItemType(
        int noUrut,
        BrgReff brg,
        SatuanType satuan,
        int konversi,
        decimal qty,
        decimal qtyDasar,
        string noBatch,
        DateTime tglEd,
        decimal hargaRetur,
        decimal subTotal,
        decimal taxPercentage,
        decimal tax,
        decimal total)
    {
        NoUrut = noUrut;
        Brg = brg;
        Satuan = satuan;
        Konversi = konversi;
        Qty = qty;
        QtyDasar = qtyDasar;
        NoBatch = noBatch?.Trim() ?? string.Empty;
        TglEd = tglEd == default ? StockLedgerSentinel.EmptyDate : tglEd;
        HargaRetur = hargaRetur;
        SubTotal = subTotal;
        TaxPercentage = taxPercentage;
        Tax = tax;
        Total = total;
    }

    public static ReturBeliItemType Create(
        int noUrut,
        BrgReff brg,
        SatuanType satuan,
        int konversi,
        decimal qty,
        string? noBatch,
        DateTime? tglEd,
        decimal hargaRetur,
        decimal taxPercentage)
    {
        if (brg == null || string.IsNullOrWhiteSpace(brg.BrgId))
            throw new ArgumentException("Barang wajib ditentukan.", nameof(brg));
        if (satuan == null || string.IsNullOrWhiteSpace(satuan.SatuanId))
            throw new ArgumentException("Satuan kemasan wajib ditentukan.", nameof(satuan));
        if (satuan.SatuanId.Trim().Length > 3)
            throw new ArgumentException("Kode satuan maksimal 3 karakter.", nameof(satuan));
        if (konversi < 1)
            throw new ArgumentException("Faktor konversi satuan minimal 1.", nameof(konversi));
        if (qty <= 0)
            throw new ArgumentException("Qty retur harus lebih besar dari 0.", nameof(qty));
        if (hargaRetur < 0)
            throw new ArgumentException("Harga retur tidak boleh bernilai negatif.", nameof(hargaRetur));
        if (taxPercentage < 0)
            throw new ArgumentException("Persentase pajak tidak boleh bernilai negatif.", nameof(taxPercentage));

        var normalizedBatch = string.IsNullOrWhiteSpace(noBatch) ? string.Empty : noBatch.Trim();
        if (normalizedBatch.Length > 15)
            throw new ArgumentException("Nomor lot/batch maksimal 15 karakter.", nameof(noBatch));

        var normalizedTglEd = !tglEd.HasValue || tglEd.Value == DateTime.MinValue
            ? StockLedgerSentinel.EmptyDate
            : tglEd.Value;

        var qtyDasar = qty * konversi;
        var subTotal = qty * hargaRetur;
        var tax = subTotal * taxPercentage / 100m;
        var total = subTotal + tax;

        return new ReturBeliItemType(
            noUrut,
            brg,
            satuan,
            konversi,
            qty,
            qtyDasar,
            normalizedBatch,
            normalizedTglEd,
            hargaRetur,
            subTotal,
            taxPercentage,
            tax,
            total);
    }

    public static ReturBeliItemType Create(
        int noUrut,
        IBrg brg,
        SatuanType satuan,
        int konversi,
        decimal qty,
        string? noBatch,
        DateTime? tglEd,
        decimal hargaRetur,
        decimal taxPercentage)
        => Create(
            noUrut,
            brg?.ToReff() ?? throw new ArgumentNullException(nameof(brg)),
            satuan,
            konversi,
            qty,
            noBatch,
            tglEd,
            hargaRetur,
            taxPercentage);

    public int NoUrut { get; private set; }
    public BrgReff Brg { get; init; }
    public SatuanType Satuan { get; init; }
    public int Konversi { get; init; }
    public decimal Qty { get; init; }
    public decimal QtyDasar { get; init; }
    public string NoBatch { get; init; }
    public DateTime TglEd { get; init; }
    public decimal HargaRetur { get; init; }
    public decimal SubTotal { get; init; }
    public decimal TaxPercentage { get; init; }
    public decimal Tax { get; init; }
    public decimal Total { get; init; }

    public void SetNoUrut(int noUrut) => NoUrut = noUrut;
}
