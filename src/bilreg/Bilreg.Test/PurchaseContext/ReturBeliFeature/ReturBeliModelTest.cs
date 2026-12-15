using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext.StockLedgerFeature;
using Bilreg.Domain.PurchaseContext.PurchaseOrderFeature;
using Bilreg.Domain.PurchaseContext.ReturBeliFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.PurchaseContext.ReturBeliFeature;

public class ReturBeliModelTest
{
    private readonly DateTime _baseDate = new(2026, 12, 11, 9, 0, 0);
    private readonly PartnerReff _supplier = new("SUP001", "PT Kimia Farma");
    private readonly LayananReff _gudang = new("GDFAR", "Gudang Farmasi");
    private readonly SatuanType _satuanBox = SatuanType.Create("BOX", "Box");
    private readonly SatuanType _satuanPcs = SatuanType.Create("PCS", "Pieces");
    private readonly BrgReff _brg1 = new("BRG001", "Amoxicillin 500mg");
    private readonly BrgReff _brg2 = new("BRG002", "Paracetamol 500mg");

    private ReturBeliModel CreateSut(
        string? doReffId = "DM2612001A",
        string alasanRetur = "Kemasan rusak saat inspeksi ulang gudang farmasi",
        KompensasiReturEnum kompensasi = KompensasiReturEnum.PotongHutang,
        decimal pembulatan = 0m)
        => ReturBeliModel.Create(
            _supplier,
            _gudang,
            doReffId,
            alasanRetur,
            kompensasi,
            pembulatan,
            "USR01",
            _baseDate);

    [Fact]
    public void Create_ValidParameters_ShouldInitializeLegacyIdAndDraftStatus()
    {
        var longAlasan = "Barang mendekati kadaluwarsa dan kemasan kardus penyok melebihi batas 40 karakter legacy";
        var sut = CreateSut("  DM2612001A ", longAlasan, KompensasiReturEnum.TukarBarang, 100m);

        sut.ReturBeliId.Should().StartWith("RB");
        sut.ReturBeliId.Should().EndWith("A");
        sut.ReturBeliId.Length.Should().Be(10);
        sut.DoReffId.Should().Be("DM2612001A");
        sut.AlasanRetur.Should().Be(longAlasan);
        sut.Kompensasi.Should().Be(KompensasiReturEnum.TukarBarang);
        sut.Status.Should().Be(ReturBeliStatusEnum.Draft);
        sut.Supplier.Should().Be(_supplier);
        sut.Gudang.Should().Be(_gudang);
        sut.SubTotal.Should().Be(0m);
        sut.TaxTotal.Should().Be(0m);
        sut.Pembulatan.Should().Be(100m);
        sut.GrandTotal.Should().Be(100m);
        sut.ListItem.Should().BeEmpty();
        sut.AuditTrail.Created.UserId.Should().Be("USR01");
        sut.AuditTrail.Created.Timestamp.Should().Be(_baseDate);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_NullOrEmptyDoReffId_ShouldThrowArgumentException(string? invalidDoReffId)
    {
        var act = () => CreateSut(doReffId: invalidDoReffId);
        act.Should().Throw<ArgumentException>().WithMessage("*Referensi DO wajib diisi*");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void UpdateDoReffId_NullOrEmpty_ShouldThrowArgumentException(string? invalidDoReffId)
    {
        var sut = CreateSut();
        var act = () => sut.UpdateDoReffId(invalidDoReffId);
        act.Should().Throw<ArgumentException>().WithMessage("*Referensi DO wajib diisi*");
        sut.DoReffId.Should().Be("DM2612001A");
    }

    [Fact]
    public void UpdateDoReffId_Exceeds10Chars_ShouldThrowArgumentException()
    {
        var sut = CreateSut();
        var act = () => sut.UpdateDoReffId("12345678901");
        act.Should().Throw<ArgumentException>().WithMessage("*10 karakter*");
        sut.DoReffId.Should().Be("DM2612001A");
    }

    [Fact]
    public void Rehydration_WithEmptyDoReffId_ShouldLoadAsDraft()
    {
        var sut = new ReturBeliModel(
            "RB2612001A",
            _baseDate,
            _supplier,
            _gudang,
            string.Empty,
            "Baris historis dengan referensi DO kosong",
            KompensasiReturEnum.PotongHutang,
            ReturBeliStatusEnum.Draft,
            0m, 0m, 0m, 0m,
            AuditInfoType.Default,
            AuditTrailType.Default,
            string.Empty,
            []);

        sut.DoReffId.Should().BeEmpty();
        sut.Status.Should().Be(ReturBeliStatusEnum.Draft);
    }

    [Fact]
    public void Create_DoReffIdExceeds10Chars_ShouldThrowArgumentException()
    {
        var act = () => CreateSut(doReffId: "12345678901");
        act.Should().Throw<ArgumentException>().WithMessage("*10 karakter*");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Create_EmptyAlasanRetur_ShouldThrowArgumentException(string? invalidAlasan)
    {
        var act = () => ReturBeliModel.Create(
            _supplier, _gudang, "DM2612001A", invalidAlasan!, KompensasiReturEnum.PotongHutang, 0m, "USR01", _baseDate);
        act.Should().Throw<ArgumentException>().WithMessage("*Alasan retur*");
    }

    [Fact]
    public void Create_NegativePembulatanResultingNegativeGrandTotal_ShouldThrowArgumentException()
    {
        var act = () => CreateSut(pembulatan: -10m);
        act.Should().Throw<ArgumentException>().WithMessage("*Grand total*");
    }

    [Fact]
    public void ItemCreate_OptionalBatchAndTglEd_ShouldNormalizeToEmptyAndSentinel()
    {
        var item = ReturBeliItemType.Create(
            1, _brg1, _satuanBox, 10, 2m, "   ", null, 50000m, 11m);

        item.NoBatch.Should().BeEmpty();
        item.TglEd.Should().Be(StockLedgerSentinel.EmptyDate);
        item.QtyDasar.Should().Be(20m);
        item.SubTotal.Should().Be(100000m);
        item.Tax.Should().Be(11000m);
        item.Total.Should().Be(111000m);
    }

    [Fact]
    public void ItemCreate_InvalidFields_ShouldThrowArgumentException()
    {
        var invalidSatuan = SatuanType.Create("BOXES", "Boxes");
        var actSatuan = () => ReturBeliItemType.Create(1, _brg1, invalidSatuan, 1, 1m, null, null, 1000m, 0m);
        actSatuan.Should().Throw<ArgumentException>().WithMessage("*3 karakter*");

        var actKonversi = () => ReturBeliItemType.Create(1, _brg1, _satuanPcs, 0, 1m, null, null, 1000m, 0m);
        actKonversi.Should().Throw<ArgumentException>().WithMessage("*konversi*");

        var actQty = () => ReturBeliItemType.Create(1, _brg1, _satuanPcs, 1, 0m, null, null, 1000m, 0m);
        actQty.Should().Throw<ArgumentException>().WithMessage("*Qty*");

        var actHarga = () => ReturBeliItemType.Create(1, _brg1, _satuanPcs, 1, 1m, null, null, -1m, 0m);
        actHarga.Should().Throw<ArgumentException>().WithMessage("*Harga*");

        var actTax = () => ReturBeliItemType.Create(1, _brg1, _satuanPcs, 1, 1m, null, null, 1000m, -1m);
        actTax.Should().Throw<ArgumentException>().WithMessage("*pajak*");

        var actBatch = () => ReturBeliItemType.Create(1, _brg1, _satuanPcs, 1, 1m, "1234567890123456", null, 1000m, 0m);
        actBatch.Should().Throw<ArgumentException>().WithMessage("*15 karakter*");
    }

    [Fact]
    public void AddItemAndSignedPembulatan_ShouldCalculateTotalsCorrectly()
    {
        var sut = CreateSut();
        var ed1 = new DateTime(2027, 6, 30);

        sut.AddItem(_brg1, _satuanBox, 10, 2m, "B001", ed1, 10000m, 11m);
        sut.AddItem(_brg2, _satuanPcs, 1, 5m, null, null, 2000m, 0m);
        sut.SetPembulatan(-200m);

        sut.ListItem.Should().HaveCount(2);
        sut.ListItem.Select(x => x.NoUrut).Should().ContainInOrder(1, 2);
        sut.SubTotal.Should().Be(30000m);
        sut.TaxTotal.Should().Be(2200m);
        sut.Pembulatan.Should().Be(-200m);
        sut.GrandTotal.Should().Be(32000m);

        sut.SetPembulatan(300m);
        sut.GrandTotal.Should().Be(32500m);
    }

    [Fact]
    public void SetPembulatan_CausingNegativeGrandTotal_ShouldThrowAndPreserveState()
    {
        var sut = CreateSut();
        sut.AddItem(_brg1, _satuanPcs, 1, 1m, null, null, 1000m, 0m);

        var act = () => sut.SetPembulatan(-1500m);

        act.Should().Throw<ArgumentException>().WithMessage("*Grand total*");
        sut.GrandTotal.Should().Be(1000m);
    }

    [Fact]
    public void UpdateDraftMethods_WhenDraft_ShouldUpdateHeaderAndClearItems()
    {
        var sut = CreateSut();
        sut.AddItem(_brg1, _satuanPcs, 1, 2m, "B1", null, 5000m, 10m);
        sut.SetPembulatan(-500m);

        var newDate = _baseDate.AddDays(1);
        var newSupplier = new PartnerReff("SUP002", "PT Enseval");
        var newGudang = new LayananReff("GDLOG", "Gudang Logistik");

        sut.UpdateReturBeliDate(newDate);
        sut.UpdateSupplier(newSupplier);
        sut.UpdateGudang(newGudang);
        sut.UpdateDoReffId("DM2612099A");
        sut.UpdateAlasanRetur("Perubahan alasan retur");
        sut.UpdateKompensasi(KompensasiReturEnum.PengembalianTunai);
        sut.SetModified("USR02", newDate);
        sut.ClearItems();

        sut.ReturBeliDate.Should().Be(newDate);
        sut.Supplier.Should().Be(newSupplier);
        sut.Gudang.Should().Be(newGudang);
        sut.DoReffId.Should().Be("DM2612099A");
        sut.AlasanRetur.Should().Be("Perubahan alasan retur");
        sut.Kompensasi.Should().Be(KompensasiReturEnum.PengembalianTunai);
        sut.AuditTrail.Modified.UserId.Should().Be("USR02");
        sut.ListItem.Should().BeEmpty();
        sut.GrandTotal.Should().Be(0m);
    }

    [Fact]
    public void Confirm_WithoutItems_ShouldThrowInvalidOperationException()
    {
        var sut = CreateSut();
        var act = () => sut.Confirm("SPV01", _baseDate.AddHours(1));
        act.Should().Throw<InvalidOperationException>().WithMessage("*tidak memiliki item*");
    }

    [Fact]
    public void Confirm_WithItems_ShouldLockDocumentFromDraftMutations()
    {
        var sut = CreateSut();
        sut.AddItem(_brg1, _satuanPcs, 1, 2m, "B01", null, 5000m, 0m);
        var confirmedAt = _baseDate.AddHours(2);

        sut.Confirm("SPV01", confirmedAt);

        sut.Status.Should().Be(ReturBeliStatusEnum.Confirmed);
        sut.Confirmed.UserId.Should().Be("SPV01");
        sut.Confirmed.Timestamp.Should().Be(confirmedAt);

        var acts = new Action[]
        {
            () => sut.AddItem(_brg2, _satuanPcs, 1, 1m, null, null, 1000m, 0m),
            () => sut.ClearItems(),
            () => sut.UpdateAlasanRetur("Ubah"),
            () => sut.UpdateSupplier(_supplier),
            () => sut.UpdateGudang(_gudang),
            () => sut.UpdateDoReffId("DM1"),
            () => sut.UpdateKompensasi(KompensasiReturEnum.TukarBarang),
            () => sut.UpdateReturBeliDate(_baseDate),
            () => sut.SetPembulatan(10m),
            () => sut.SetModified("USR01", _baseDate),
            () => sut.Confirm("SPV01", confirmedAt),
            () => sut.VoidDraft("USR01", confirmedAt)
        };

        foreach (var act in acts)
            act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void VoidDraft_FromDraft_ShouldTransitionToVoided()
    {
        var sut = CreateSut();
        var voidedAt = _baseDate.AddHours(1);

        sut.VoidDraft("USR01", voidedAt, "Salah input");

        sut.Status.Should().Be(ReturBeliStatusEnum.Voided);
        sut.VoidReason.Should().Be("Salah input");
        sut.AuditTrail.IsVoided.Should().BeTrue();
        sut.AuditTrail.Voided.UserId.Should().Be("USR01");
    }

    [Fact]
    public void VoidConfirmed_FromConfirmed_ShouldRequireReasonAndTransitionToVoided()
    {
        var sut = CreateSut();
        sut.AddItem(_brg1, _satuanPcs, 1, 2m, "B01", null, 5000m, 0m);
        sut.Confirm("SPV01", _baseDate.AddHours(1));

        var actEmptyReason = () => sut.VoidConfirmed("SPV01", _baseDate.AddHours(2), "  ");
        actEmptyReason.Should().Throw<ArgumentException>().WithMessage("*VoidReason*");

        var voidedAt = _baseDate.AddHours(3);
        sut.VoidConfirmed("SPV02", voidedAt, "Batal kirim ke supplier");

        sut.Status.Should().Be(ReturBeliStatusEnum.Voided);
        sut.VoidReason.Should().Be("Batal kirim ke supplier");
        sut.AuditTrail.IsVoided.Should().BeTrue();
        sut.AuditTrail.Voided.UserId.Should().Be("SPV02");

        var actReVoid = () => sut.VoidConfirmed("SPV02", voidedAt.AddMinutes(5), "Ulang");
        actReVoid.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void VoidConfirmed_FromDraft_ShouldThrowInvalidOperationException()
    {
        var sut = CreateSut();
        var act = () => sut.VoidConfirmed("SPV01", _baseDate.AddHours(1), "Alasan");
        act.Should().Throw<InvalidOperationException>();
    }
}
