using Ardalis.GuardClauses;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BedUsageContext.RoomRateFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Nuna.Lib.AutoNumberHelper;

namespace Bilreg.Domain.BedUsageContext.PakaiBedFeature;

public record PakaiBedKomponenType(
    string KomponenId,
    string KomponenName,
    decimal Tarif,
    int HariKe = 1);

public class PakaiBedModel : IPakaiBed
{
    public PakaiBedModel(string pakaiBedId, PeriodePakaiBedType periode,
        RegReff reg, LayananReff layanan, BedReff bed, TipeKamarReff tipeKamar,
        KelasReff kelas, decimal tarif, AuditTrailType auditTrail,
        IEnumerable<PakaiBedKomponenType>? listKomponen = null,
        string kelasTindakanId = "",
        string layananDkId = "")
    {
        PakaiBedId = pakaiBedId;
        Periode = periode;
        Reg = reg;
        Layanan = layanan;
        Bed = bed;
        TipeKamar = tipeKamar;
        Kelas = kelas;
        Tarif = tarif;
        AuditTrail = auditTrail;
        ListKomponen = listKomponen?.ToList() ?? new List<PakaiBedKomponenType>();
        KelasTindakanId = string.IsNullOrWhiteSpace(kelasTindakanId) ? kelas.KelasId : kelasTindakanId;
        LayananDkId = layananDkId ?? string.Empty;
    }

    public static IPakaiBed Key(string id) => new PakaiBedModel(id, PeriodePakaiBedType.Default,
        RegModel.Default.ToReff(), LayananType.Default.ToReff(),
        BedType.Default.ToReff(), TipeKamarType.Default.ToReff(),
        KelasType.Default.ToReff(), 0, AuditTrailType.Default);

    public static PakaiBedModel Create(RegModel reg, AuditInfoType masuk,
        LayananType layanan, BedType bed, TipeKamarType tipeKamar,
        KelasType kelas, decimal tarif,
        IEnumerable<PakaiBedKomponenType>? listKomponen = null,
        string kelasTindakanId = "",
        string layananDkId = "")
    {
        var newId = NunaId.NewLegacy("BE", 'A');
        var auditTrail = new AuditTrailType(masuk, AuditInfoType.Default, AuditInfoType.Default);
        return new PakaiBedModel(newId, 
            new PeriodePakaiBedType(masuk, AuditInfoType.Default),
            reg.ToReff(), layanan.ToReff(), bed.ToReff(), tipeKamar.ToReff(),
            kelas.ToReff(), tarif, auditTrail,
            listKomponen, kelasTindakanId, layananDkId);
    }

    public void Void(string userId, DateTime voidDateTime)
    {
        AuditTrail.Batal(userId, voidDateTime);
    }

    public void Release(string userId, DateTime keluarDateTime)
    {
        Guard.Against.NullOrWhiteSpace(userId, nameof(userId));
        if (keluarDateTime == default)
            throw new ArgumentException("Checkout time must be valid.", nameof(keluarDateTime));

        Periode = new PeriodePakaiBedType(
            Periode.Masuk,
            new AuditInfoType(userId, keluarDateTime));
        AuditTrail.Modif(userId, keluarDateTime);
    }

    public void RestoreActive(string userId, DateTime restoredDateTime)
    {
        Guard.Against.NullOrWhiteSpace(userId, nameof(userId));
        if (restoredDateTime == default)
            throw new ArgumentException("Restore time must be valid.", nameof(restoredDateTime));

        Periode = new PeriodePakaiBedType(
            Periode.Masuk,
            AuditInfoType.Default);
        AuditTrail.Modif(userId, restoredDateTime);
    }

    public string PakaiBedId { get; init; }
    public PeriodePakaiBedType Periode { get; private set; }
    public RegReff Reg { get; init; }
    public LayananReff Layanan { get; private set; }
    public BedReff Bed { get; private set; }
    public TipeKamarReff TipeKamar { get; private set; }
    public KelasReff Kelas { get; private set; }
    public decimal Tarif { get; private set; }
    public AuditTrailType AuditTrail { get; init; }
    public IReadOnlyList<PakaiBedKomponenType> ListKomponen { get; private set; }
    public string KelasTindakanId { get; private set; }
    public string LayananDkId { get; private set; }
}

public record PeriodePakaiBedType
{
    public PeriodePakaiBedType(AuditInfoType masuk, AuditInfoType keluar)
    {
        Masuk = masuk;
        Keluar = keluar;
    }
    public static PeriodePakaiBedType Default => new PeriodePakaiBedType(AuditInfoType.Default, AuditInfoType.Default);
    public AuditInfoType Masuk { get; init; }
    public AuditInfoType Keluar { get; init; }
}

public interface IPakaiBed
{
    string PakaiBedId { get; }
}
