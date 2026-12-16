namespace Bilreg.Infrastructure.PurchaseContext.ReturBeliFeature;

public class ReturBeliItemDto
{
    public string ReturBeliId { get; set; } = string.Empty;
    public int NoUrut { get; set; }
    public string BrgId { get; set; } = string.Empty;
    public string BrgName { get; set; } = string.Empty;
    public string SatuanId { get; set; } = string.Empty;
    public string SatuanName { get; set; } = string.Empty;
    public int Konversi { get; set; } = 1;
    public decimal Qty { get; set; }
    public decimal QtyDasar { get; set; }
    public string NoBatch { get; set; } = string.Empty;
    public DateTime TglEd { get; set; } = new DateTime(3000, 1, 1);
    public decimal HargaRetur { get; set; }
    public decimal SubTotal { get; set; }
    public decimal TaxPercentage { get; set; }
    public decimal Tax { get; set; }
    public decimal Total { get; set; }
}
