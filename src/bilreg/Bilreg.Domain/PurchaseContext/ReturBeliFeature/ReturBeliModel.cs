using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.PurchaseContext.PurchaseOrderFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Nuna.Lib.AutoNumberHelper;

namespace Bilreg.Domain.PurchaseContext.ReturBeliFeature;

public class ReturBeliModel : IReturBeliKey
{
    private readonly List<ReturBeliItemType> _listItem;

    public ReturBeliModel(
        string returBeliId,
        DateTime returBeliDate,
        PartnerReff supplier,
        LayananReff gudang,
        string doReffId,
        string alasanRetur,
        KompensasiReturEnum kompensasi,
        ReturBeliStatusEnum status,
        decimal subTotal,
        decimal taxTotal,
        decimal pembulatan,
        decimal grandTotal,
        AuditInfoType confirmed,
        AuditTrailType auditTrail,
        string voidReason,
        IEnumerable<ReturBeliItemType> items,
        string createdUserName = "",
        string modifiedUserName = "",
        string confirmedUserName = "",
        string voidedUserName = "")
    {
        ReturBeliId = returBeliId;
        ReturBeliDate = returBeliDate;
        Supplier = supplier;
        Gudang = gudang;
        DoReffId = doReffId?.Trim() ?? string.Empty;
        AlasanRetur = alasanRetur?.Trim() ?? string.Empty;
        Kompensasi = kompensasi;
        Status = status;
        SubTotal = subTotal;
        TaxTotal = taxTotal;
        Pembulatan = pembulatan;
        GrandTotal = grandTotal;
        Confirmed = confirmed;
        AuditTrail = auditTrail;
        VoidReason = voidReason?.Trim() ?? string.Empty;
        _listItem = [.. items];
        CreatedUserName = createdUserName ?? string.Empty;
        ModifiedUserName = modifiedUserName ?? string.Empty;
        ConfirmedUserName = confirmedUserName ?? string.Empty;
        VoidedUserName = voidedUserName ?? string.Empty;
    }

    public static IReturBeliKey Key(string id) => new ReturBeliModel(
        id,
        DateTime.MinValue,
        new PartnerReff(AppConst.DASH, AppConst.DASH),
        new LayananReff(AppConst.DASH, AppConst.DASH),
        string.Empty,
        AppConst.DASH,
        KompensasiReturEnum.PotongHutang,
        ReturBeliStatusEnum.Draft,
        0m,
        0m,
        0m,
        0m,
        AuditInfoType.Default,
        AuditTrailType.Default,
        string.Empty,
        []);

    public static ReturBeliModel Create(
        PartnerReff supplier,
        LayananReff gudang,
        string? doReffId,
        string alasanRetur,
        KompensasiReturEnum kompensasi,
        decimal pembulatan,
        string userId,
        DateTime occuredAt,
        DateTime? returBeliDate = null)
    {
        if (supplier == null || string.IsNullOrWhiteSpace(supplier.PartnerId))
            throw new ArgumentException("Supplier wajib ditentukan.", nameof(supplier));
        if (gudang == null || string.IsNullOrWhiteSpace(gudang.LayananId))
            throw new ArgumentException("Gudang asal wajib ditentukan.", nameof(gudang));
        if (string.IsNullOrWhiteSpace(alasanRetur))
            throw new ArgumentException("Alasan retur wajib diisi.", nameof(alasanRetur));
        if (string.IsNullOrWhiteSpace(doReffId))
            throw new ArgumentException("Referensi DO wajib diisi.", nameof(doReffId));

        var normalizedDoReffId = doReffId.Trim();
        if (normalizedDoReffId.Length > 10)
            throw new ArgumentException("Referensi DO maksimal 10 karakter.", nameof(doReffId));

        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("User ID tidak boleh kosong.", nameof(userId));

        if (pembulatan < 0m)
            throw new ArgumentException("Grand total tidak boleh bernilai negatif.", nameof(pembulatan));

        var newId = NunaId.NewLegacy("RB", 'A');
        var trimmedUserId = userId.Trim();
        var auditTrail = AuditTrailType.Create(trimmedUserId, occuredAt);

        return new ReturBeliModel(
            newId,
            returBeliDate ?? occuredAt,
            supplier,
            gudang,
            normalizedDoReffId,
            alasanRetur.Trim(),
            kompensasi,
            ReturBeliStatusEnum.Draft,
            0m,
            0m,
            pembulatan,
            pembulatan,
            AuditInfoType.Default,
            auditTrail,
            string.Empty,
            []);
    }

    public static ReturBeliModel Create(
        PartnerType supplier,
        LayananReff gudang,
        string? doReffId,
        string alasanRetur,
        KompensasiReturEnum kompensasi,
        decimal pembulatan,
        string userId,
        DateTime occuredAt,
        DateTime? returBeliDate = null)
        => Create(
            supplier?.ToReff() ?? throw new ArgumentNullException(nameof(supplier)),
            gudang,
            doReffId,
            alasanRetur,
            kompensasi,
            pembulatan,
            userId,
            occuredAt,
            returBeliDate);

    public string ReturBeliId { get; private set; }
    public DateTime ReturBeliDate { get; private set; }
    public PartnerReff Supplier { get; private set; }
    public LayananReff Gudang { get; private set; }
    public string DoReffId { get; private set; }
    public string AlasanRetur { get; private set; }
    public KompensasiReturEnum Kompensasi { get; private set; }
    public ReturBeliStatusEnum Status { get; private set; }

    public decimal SubTotal { get; private set; }
    public decimal TaxTotal { get; private set; }
    public decimal Pembulatan { get; private set; }
    public decimal GrandTotal { get; private set; }

    public AuditInfoType Confirmed { get; private set; }
    public AuditTrailType AuditTrail { get; private set; }
    public string VoidReason { get; private set; }

    public string CreatedUserName { get; private set; }
    public string ModifiedUserName { get; private set; }
    public string ConfirmedUserName { get; private set; }
    public string VoidedUserName { get; private set; }

    public IEnumerable<ReturBeliItemType> ListItem => _listItem;

    private void EnsureDraft(string action)
    {
        if (Status != ReturBeliStatusEnum.Draft)
            throw new InvalidOperationException($"Tidak dapat {action} pada dokumen berstatus {Status}.");
    }

    private void Recalculate()
    {
        SubTotal = _listItem.Sum(item => item.SubTotal);
        TaxTotal = _listItem.Sum(item => item.Tax);
        var grandTotal = SubTotal + TaxTotal + Pembulatan;
        if (grandTotal < 0m)
            throw new InvalidOperationException("Grand total retur beli tidak boleh bernilai negatif.");
        GrandTotal = grandTotal;
    }

    public void AddItem(ReturBeliItemType item)
    {
        EnsureDraft("menambah item");
        ArgumentNullException.ThrowIfNull(item);

        if (item.NoBatch.Length > 15)
            throw new ArgumentException("Nomor lot/batch maksimal 15 karakter.", nameof(item));

        var noUrut = _listItem.Select(x => x.NoUrut).DefaultIfEmpty(0).Max() + 1;
        item.SetNoUrut(noUrut);

        _listItem.Add(item);
        Recalculate();
    }

    public void AddItem(
        BrgReff brg,
        SatuanType satuan,
        int konversi,
        decimal qty,
        string? noBatch,
        DateTime? tglEd,
        decimal hargaRetur,
        decimal taxPercentage)
    {
        var nextNoUrut = _listItem.Select(x => x.NoUrut).DefaultIfEmpty(0).Max() + 1;
        var item = ReturBeliItemType.Create(
            nextNoUrut, brg, satuan, konversi, qty, noBatch, tglEd, hargaRetur, taxPercentage);
        AddItem(item);
    }

    public void AddItem(
        IBrg brg,
        SatuanType satuan,
        int konversi,
        decimal qty,
        string? noBatch,
        DateTime? tglEd,
        decimal hargaRetur,
        decimal taxPercentage)
        => AddItem(
            brg?.ToReff() ?? throw new ArgumentNullException(nameof(brg)),
            satuan,
            konversi,
            qty,
            noBatch,
            tglEd,
            hargaRetur,
            taxPercentage);

    public void ClearItems()
    {
        EnsureDraft("mengosongkan item");
        _listItem.Clear();
        if (Pembulatan < 0m)
            Pembulatan = 0m;
        Recalculate();
    }

    public void UpdateReturBeliDate(DateTime returBeliDate)
    {
        EnsureDraft("mengubah tanggal dokumen");
        ReturBeliDate = returBeliDate;
    }

    public void UpdateSupplier(PartnerReff supplier)
    {
        EnsureDraft("mengubah pemasok");
        if (supplier == null || string.IsNullOrWhiteSpace(supplier.PartnerId))
            throw new ArgumentException("Supplier wajib ditentukan.", nameof(supplier));
        Supplier = supplier;
    }

    public void UpdateGudang(LayananReff gudang)
    {
        EnsureDraft("mengubah gudang");
        if (gudang == null || string.IsNullOrWhiteSpace(gudang.LayananId))
            throw new ArgumentException("Gudang asal wajib ditentukan.", nameof(gudang));
        Gudang = gudang;
    }

    public void UpdateDoReffId(string? doReffId)
    {
        EnsureDraft("mengubah referensi DO");
        if (string.IsNullOrWhiteSpace(doReffId))
            throw new ArgumentException("Referensi DO wajib diisi.", nameof(doReffId));
        var normalized = doReffId.Trim();
        if (normalized.Length > 10)
            throw new ArgumentException("Referensi DO maksimal 10 karakter.", nameof(doReffId));
        DoReffId = normalized;
    }

    public void UpdateAlasanRetur(string alasanRetur)
    {
        EnsureDraft("mengubah alasan retur");
        if (string.IsNullOrWhiteSpace(alasanRetur))
            throw new ArgumentException("Alasan retur wajib diisi.", nameof(alasanRetur));
        AlasanRetur = alasanRetur.Trim();
    }

    public void UpdateKompensasi(KompensasiReturEnum kompensasi)
    {
        EnsureDraft("mengubah kompensasi");
        Kompensasi = kompensasi;
    }

    public void SetPembulatan(decimal pembulatan)
    {
        EnsureDraft("mengubah pembulatan");
        var subTotal = _listItem.Sum(item => item.SubTotal);
        var taxTotal = _listItem.Sum(item => item.Tax);
        if (subTotal + taxTotal + pembulatan < 0m)
            throw new ArgumentException("Grand total retur beli tidak boleh bernilai negatif.", nameof(pembulatan));

        Pembulatan = pembulatan;
        Recalculate();
    }

    public void SetModified(string userId, DateTime modifiedAt)
    {
        EnsureDraft("memodifikasi dokumen");
        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("User ID tidak boleh kosong.", nameof(userId));
        AuditTrail.Modif(userId.Trim(), modifiedAt);
    }

    public void SetCreatedUserName(string createdUserName) => CreatedUserName = createdUserName ?? string.Empty;
    public void SetModifiedUserName(string modifiedUserName) => ModifiedUserName = modifiedUserName ?? string.Empty;
    public void SetConfirmedUserName(string confirmedUserName) => ConfirmedUserName = confirmedUserName ?? string.Empty;
    public void SetVoidedUserName(string voidedUserName) => VoidedUserName = voidedUserName ?? string.Empty;

    public void Confirm(string userId, DateTime confirmedAt)
    {
        if (Status == ReturBeliStatusEnum.Confirmed)
            throw new InvalidOperationException("Dokumen sudah berstatus Confirmed.");
        if (Status == ReturBeliStatusEnum.Voided)
            throw new InvalidOperationException("Dokumen yang sudah dibatalkan tidak dapat dikonfirmasi.");
        if (Status != ReturBeliStatusEnum.Draft)
            throw new InvalidOperationException($"Hanya dokumen berstatus Draft yang dapat dikonfirmasi. Status saat ini: {Status}.");

        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("User ID konfirmasi tidak boleh kosong.", nameof(userId));
        if (_listItem.Count == 0)
            throw new InvalidOperationException("Tidak dapat mengonfirmasi dokumen yang tidak memiliki item.");
        if (GrandTotal < 0m)
            throw new InvalidOperationException("Grand total retur beli tidak boleh bernilai negatif.");

        var trimmedUserId = userId.Trim();
        Status = ReturBeliStatusEnum.Confirmed;
        Confirmed = new AuditInfoType(trimmedUserId, confirmedAt);
        AuditTrail.Modif(trimmedUserId, confirmedAt);
    }

    public void VoidDraft(string userId, DateTime voidedAt, string? voidReason = null)
    {
        if (Status == ReturBeliStatusEnum.Confirmed)
            throw new InvalidOperationException("Dokumen yang sudah dikonfirmasi tidak dapat dibatalkan dengan VoidDraft. Gunakan VoidConfirmed.");
        if (Status == ReturBeliStatusEnum.Voided)
            throw new InvalidOperationException("Dokumen sudah dibatalkan sebelumnya.");
        if (Status != ReturBeliStatusEnum.Draft)
            throw new InvalidOperationException($"Hanya dokumen berstatus Draft yang dapat dibatalkan. Status saat ini: {Status}.");

        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("User ID pembatalan tidak boleh kosong.", nameof(userId));

        Status = ReturBeliStatusEnum.Voided;
        VoidReason = voidReason?.Trim() ?? string.Empty;
        AuditTrail.Batal(userId.Trim(), voidedAt);
    }

    public void VoidConfirmed(string userId, DateTime voidedAt, string voidReason)
    {
        if (Status == ReturBeliStatusEnum.Voided)
            throw new InvalidOperationException("Dokumen sudah dibatalkan sebelumnya.");
        if (Status != ReturBeliStatusEnum.Confirmed)
            throw new InvalidOperationException("Hanya dokumen berstatus Confirmed yang dapat dibatalkan melalui VoidConfirmed.");

        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("User ID pembatalan tidak boleh kosong.", nameof(userId));
        if (string.IsNullOrWhiteSpace(voidReason))
            throw new ArgumentException("Alasan pembatalan (VoidReason) wajib diisi untuk dokumen yang sudah dikonfirmasi.", nameof(voidReason));

        Status = ReturBeliStatusEnum.Voided;
        VoidReason = voidReason.Trim();
        AuditTrail.Batal(userId.Trim(), voidedAt);
    }
}
