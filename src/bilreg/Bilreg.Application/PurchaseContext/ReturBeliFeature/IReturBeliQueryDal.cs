namespace Bilreg.Application.PurchaseContext.ReturBeliFeature;

public interface IReturBeliQueryDal
{
    IEnumerable<ReturBeliStokKandidatDto> ListStokKandidat(
        string layananId,
        string? search = null,
        int limit = 100);

    IEnumerable<ReturBeliConfirmedDoItemDto> ListConfirmedDo(
        string? supplierId = null,
        string? layananId = null,
        string? search = null,
        string? tglAwal = null,
        string? tglAkhir = null,
        int limit = 50);

    ReturBeliConfirmedDoReferenceDto? GetConfirmedDoReference(string doReffId);
}

public class ReturBeliConfirmedDoReferenceDto
{
    public string DoId { get; set; } = string.Empty;
    public string SupplierId { get; set; } = string.Empty;
}

public class ReturBeliStokKandidatDto
{
    public string BrgId { get; set; } = string.Empty;
    public string BrgName { get; set; } = string.Empty;
    public string SatuanKecilId { get; set; } = string.Empty;
    public string SatuanKecilName { get; set; } = string.Empty;
    public string SatuanBesarId { get; set; } = string.Empty;
    public string SatuanBesarName { get; set; } = string.Empty;
    public int Konversi { get; set; } = 1;
    public string DoReffId { get; set; } = string.Empty;
    public string SuratJalanNo { get; set; } = string.Empty;
    public string NoBatch { get; set; } = string.Empty;
    public DateTime TglEd { get; set; }
    public decimal QtySisa { get; set; }
    public decimal Hpp { get; set; }
}

public class ReturBeliConfirmedDoItemDto
{
    public string DoId { get; set; } = string.Empty;
    public DateTime DoDate { get; set; }
    public string SuratJalanNo { get; set; } = string.Empty;
    public string PoId { get; set; } = string.Empty;
    public string SupplierId { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public string LayananId { get; set; } = string.Empty;
    public string LayananName { get; set; } = string.Empty;
    public string Keterangan { get; set; } = string.Empty;

    public int NoUrut { get; set; }
    public string BrgId { get; set; } = string.Empty;
    public string BrgName { get; set; } = string.Empty;
    public string SatuanId { get; set; } = string.Empty;
    public string SatuanName { get; set; } = string.Empty;
    public string SatuanKecilId { get; set; } = string.Empty;
    public string SatuanBesarId { get; set; } = string.Empty;
    public int Konversi { get; set; } = 1;
    public decimal QtyDiterima { get; set; }
    public string NoBatch { get; set; } = string.Empty;
    public DateTime TglEd { get; set; }
    public decimal Harga { get; set; }
    public decimal Diskon { get; set; }
    public decimal HargaNetto { get; set; }
    public decimal TaxPercentage { get; set; }
}
