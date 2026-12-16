namespace Bilreg.Infrastructure.PurchaseContext.ReturBeliFeature;

public class ReturBeliDto
{
    public string ReturBeliId { get; set; } = string.Empty;
    public DateTime ReturBeliDate { get; set; }
    public string SupplierId { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public string GudangId { get; set; } = string.Empty;
    public string GudangName { get; set; } = string.Empty;
    public string DoReffId { get; set; } = string.Empty;
    public string AlasanRetur { get; set; } = string.Empty;
    public string Kompensasi { get; set; } = string.Empty;
    public string Status { get; set; } = "Draft";

    public decimal SubTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal Pembulatan { get; set; }
    public decimal GrandTotal { get; set; }

    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = new DateTime(3000, 1, 1);
    public string CreatedUserName { get; set; } = string.Empty;

    public string ModifiedBy { get; set; } = string.Empty;
    public DateTime ModifiedAt { get; set; } = new DateTime(3000, 1, 1);
    public string ModifiedUserName { get; set; } = string.Empty;

    public string ConfirmedBy { get; set; } = string.Empty;
    public DateTime? ConfirmedAt { get; set; }
    public string ConfirmedUserName { get; set; } = string.Empty;

    public string VoidedBy { get; set; } = string.Empty;
    public DateTime? VoidedAt { get; set; }
    public string VoidedUserName { get; set; } = string.Empty;
    public string VoidReason { get; set; } = string.Empty;
}
