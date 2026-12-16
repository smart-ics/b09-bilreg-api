using Bilreg.Domain.ApotekContext.PenjualanFeature;
using Bilreg.Domain.ApotekContext.Shared;
using FluentAssertions;

namespace Bilreg.Test.ApotekContext.PenjualanFeature;

public class PenjualanModelTest
{
    private static List<PenjualanItemModel> CreateSampleItems()
    {
        return new List<PenjualanItemModel>
        {
            PenjualanItemModel.Create(
                noUrut: 1,
                penjualanItemId: "DU2730748A001",
                brgId: "BRG001",
                brgName: "Amoxicillin 500mg",
                satuanId: "KAP",
                satuanName: "Kaplet",
                qty: 10,
                hargaSatuan: 2000m,
                diskon: 1000m,
                biaya: 1500m,
                taxProsen: 11m,
                taxRupiah: 2090m, // (20000 - 1000) * 11%
                fee: 500m,
                etiket: "3x1 sehari",
                etiketQty: 3,
                etiketHari: 3,
                etiketKdPakai: "SES",
                etiketCatatan: "Habiskan",
                isRacik: false,
                isKomponen: false,
                racikId: "",
                isBeliBebas: false,
                nilaiKlaim: 0)
        };
    }

    [Fact]
    public void PenjualanKey_enforces_DU_prefix_and_10_character_length()
    {
        var validKey = new PenjualanKey("DU2730748A");
        validKey.PenjualanId.Should().Be("DU2730748A");

        var actWrongPrefix = () => new PenjualanKey("ASI2730748");
        actWrongPrefix.Should().Throw<ApotekDomainException>()
            .WithMessage("*Harus memiliki panjang 10 karakter dengan prefix 'DU'*");

        var actTooShort = () => new PenjualanKey("DU123");
        actTooShort.Should().Throw<ApotekDomainException>();

        var actNull = () => new PenjualanKey(null!);
        actNull.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CreateFromTelaah_creates_prescription_based_sale_with_correct_invariants()
    {
        // Arrange
        var items = CreateSampleItems();
        var now = new DateTime(2026, 10, 18, 10, 30, 0);

        // Act
        var model = PenjualanModel.CreateFromTelaah(
            resepId: "ARX0001",
            regId: "REG12345",
            pasienName: "Budi Santoso",
            dokterId: "DOK001",
            layananId: "APT01",
            layananResepId: "POLI01",
            tipeJaminanId: "JKN00",
            kelasId: "3",
            petugasId: "PETUGAS1",
            penjualanDate: now,
            items: items,
            pasienAlamat: "Jl. Merdeka No. 1",
            sex: "L",
            diskonLain: 0,
            biayaLain: 1000,
            pembulatan: 0,
            bulat: 0);

        // Assert
        model.PenjualanId.Should().StartWith("DU").And.HaveLength(10);
        model.JenisPenjualan.Should().Be(JenisPenjualanEnum.PrescriptionBased);
        model.Status.Should().Be(PenjualanStatusEnum.Issued);
        model.ResepId.Should().Be("ARX0001");
        model.RegId.Should().Be("REG12345");
        model.PasienName.Should().Be("Budi Santoso");
        model.DokterId.Should().Be("DOK001");
        model.LayananId.Should().Be("APT01");
        model.LayananResepId.Should().Be("POLI01");
        model.TipeJaminanId.Should().Be("JKN00");
        model.Sex.Should().Be("L");

        // Physical handover decoupled invariants
        model.TrsMutasiId.Should().BeEmpty();
        ApotekDate.IsEmpty(model.TglSerah).Should().BeTrue();
        model.JamSerah.Should().Be("00:00:00");
        model.PetugasSerah.Should().BeEmpty();

        // Not voided
        model.IsVoid.Should().BeFalse();
        ApotekDate.IsEmpty(model.TglVoid).Should().BeTrue();

        // Financial totals:
        // Item SubTotal = 19,000; Biaya = 1,500; TaxRupiah = 2,090; Fee = 500
        // Total Item = 23,090
        // Header: SubTotal = 23,090; BiayaLain = 1,000; GrandTotal = 24,090
        model.SumSubTotal.Should().Be(19000m);
        model.SumBiaya.Should().Be(1500m);
        model.SumTaxRupiah.Should().Be(2090m);
        model.SubTotal.Should().Be(23090m);
        model.GrandTotal.Should().Be(24090m);
        model.Sisa.Should().Be(24090m);
    }

    [Fact]
    public void CreateDirect_creates_registered_direct_sale_without_resep_id()
    {
        // Arrange
        var items = CreateSampleItems();
        var now = new DateTime(2026, 10, 18, 11, 0, 0);

        // Act
        var model = PenjualanModel.CreateDirect(
            regId: "REG67890",
            pasienName: "Siti Rahma",
            dokterId: "DOK002",
            layananId: "APT01",
            tipeJaminanId: "00000",
            kelasId: "1",
            petugasId: "PETUGAS2",
            penjualanDate: now,
            items: items,
            pasienAlamat: "Jl. Sudirman No. 5",
            sex: "P");

        // Assert
        model.PenjualanId.Should().StartWith("DU").And.HaveLength(10);
        model.JenisPenjualan.Should().Be(JenisPenjualanEnum.RegisteredDirect);
        model.Status.Should().Be(PenjualanStatusEnum.Issued);
        model.ResepId.Should().BeEmpty();
        model.RegId.Should().Be("REG67890");
        model.PasienName.Should().Be("Siti Rahma");
        model.DokterId.Should().Be("DOK002");
        model.TipeJaminanId.Should().Be("00000");

        model.TrsMutasiId.Should().BeEmpty();
        ApotekDate.IsEmpty(model.TglSerah).Should().BeTrue();
        model.IsVoid.Should().BeFalse();
    }

    [Fact]
    public void CreateWalkIn_creates_otc_sale_with_empty_reg_and_resep_and_marks_items_belibebas()
    {
        // Arrange
        var item = PenjualanItemModel.Create(
            noUrut: 1,
            penjualanItemId: "DU2730748A001",
            brgId: "BRG005",
            brgName: "Minyak Kayu Putih 60ml",
            satuanId: "BTL",
            satuanName: "Botol",
            qty: 2,
            hargaSatuan: 25000m,
            isBeliBebas: false); // initially false

        var now = new DateTime(2026, 10, 18, 12, 0, 0);

        // Act
        var model = PenjualanModel.CreateWalkIn(
            pembeliName: "Pembeli Umum Non-Pasien",
            pembeliAlamat: "Pekalongan",
            layananId: "APT01",
            petugasId: "KASIR1",
            penjualanDate: now,
            items: new[] { item },
            pembeliKota: "Pekalongan");

        // Assert
        model.PenjualanId.Should().StartWith("DU").And.HaveLength(10);
        model.JenisPenjualan.Should().Be(JenisPenjualanEnum.WalkInOTC);
        model.Status.Should().Be(PenjualanStatusEnum.Issued);
        model.RegId.Should().BeEmpty();
        model.ResepId.Should().BeEmpty();
        model.DokterId.Should().BeEmpty();
        model.PasienName.Should().Be("Pembeli Umum Non-Pasien");
        model.PasienAlamat.Should().Be("Pekalongan");
        model.PasienKota.Should().Be("Pekalongan");
        model.TipeJaminanId.Should().Be("00000");

        // Items must be marked IsBeliBebas = true
        model.Items.Should().ContainSingle();
        model.Items[0].IsBeliBebas.Should().BeTrue();

        model.TrsMutasiId.Should().BeEmpty();
        ApotekDate.IsEmpty(model.TglSerah).Should().BeTrue();
    }

    [Fact]
    public void UpdateHandoverInfo_updates_dispensing_and_stock_mutation_columns()
    {
        var model = PenjualanModel.CreateFromTelaah(
            "ARX1", "REG1", "Pasien", "DOK1", "APT1", "POLI1", "00000", "3", "USR1",
            DateTime.Now, CreateSampleItems());

        var handoverTime = new DateTime(2026, 10, 18, 14, 15, 0);
        model.UpdateHandoverInfo(handoverTime, "14:15:00", "PETUGAS_SERAH", "DI2730001A");

        model.TglSerah.Should().Be(handoverTime);
        model.JamSerah.Should().Be("14:15:00");
        model.PetugasSerah.Should().Be("PETUGAS_SERAH");
        model.TrsMutasiId.Should().Be("DI2730001A");
    }

    [Fact]
    public void Void_with_tata_rekening_permission_succeeds_and_soft_voids_items()
    {
        var model = PenjualanModel.CreateFromTelaah(
            "ARX1", "REG1", "Pasien", "DOK1", "APT1", "POLI1", "00000", "3", "USR1",
            DateTime.Now, CreateSampleItems());

        var voidTime = new DateTime(2026, 10, 18, 15, 0, 0);

        // Act - tataRekeningAllows = true
        model.Void("SUPERVISOR1", voidTime, "Salah entri resep dokter", tataRekeningAllows: true);

        // Assert
        model.IsVoid.Should().BeTrue();
        model.Status.Should().Be(PenjualanStatusEnum.Cancelled);
        model.TglVoid.Should().Be(voidTime);
        model.JamVoid.Should().Be("15:00:00");
        model.PetugasVoid.Should().Be("SUPERVISOR1");
        model.VoidReason.Should().Be("Salah entri resep dokter");

        // Items should be soft-voided
        model.Items.Should().OnlyContain(x => x.IsVoid);

        // Totals drop to 0
        model.SubTotal.Should().Be(0m);
        model.GrandTotal.Should().Be(0m);
        model.Sisa.Should().Be(0m);
    }

    [Fact]
    public void Void_rejected_by_ADR_APT_003_when_tata_rekening_does_not_allow()
    {
        var model = PenjualanModel.CreateFromTelaah(
            "ARX1", "REG1", "Pasien", "DOK1", "APT1", "POLI1", "00000", "3", "USR1",
            DateTime.Now, CreateSampleItems());

        var voidTime = new DateTime(2026, 10, 18, 15, 0, 0);

        // Act - tataRekeningAllows = false (Billing closed/finalized)
        var act = () => model.Void("KASIR1", voidTime, "Batal transaksi", tataRekeningAllows: false);

        act.Should().Throw<ApotekDomainException>()
            .WithMessage("*ditolak oleh Tata Rekening sesuai aturan ADR-APT-003*");

        model.IsVoid.Should().BeFalse();
        model.Status.Should().Be(PenjualanStatusEnum.Issued);
    }

    [Fact]
    public void Double_void_throws_exception()
    {
        var model = PenjualanModel.CreateFromTelaah(
            "ARX1", "REG1", "Pasien", "DOK1", "APT1", "POLI1", "00000", "3", "USR1",
            DateTime.Now, CreateSampleItems());

        model.Void("ADMIN", DateTime.Now, "Alasan 1", tataRekeningAllows: true);

        var act = () => model.Void("ADMIN", DateTime.Now, "Alasan 2", tataRekeningAllows: true);
        act.Should().Throw<ApotekDomainException>()
            .WithMessage("*sudah dibatalkan sebelumnya*");
    }

    [Fact]
    public void Voided_sale_rejects_handover_update()
    {
        var model = PenjualanModel.CreateFromTelaah(
            "ARX1", "REG1", "Pasien", "DOK1", "APT1", "POLI1", "00000", "3", "USR1",
            DateTime.Now, CreateSampleItems());

        model.Void("ADMIN", DateTime.Now, "Alasan", tataRekeningAllows: true);

        var act = () => model.UpdateHandoverInfo(DateTime.Now, "10:00:00", "PETUGAS", "DI001");
        act.Should().Throw<ApotekDomainException>()
            .WithMessage("*Tidak dapat melakukan penyerahan obat*");
    }

    [Fact]
    public void PaymentClearance_updates_kas_and_status()
    {
        var model = PenjualanModel.CreateDirect(
            "REG1", "Pasien", "DOK1", "APT1", "00000", "3", "USR1",
            DateTime.Now, CreateSampleItems());

        var grandTotal = model.GrandTotal;
        model.SetPaymentClearance("KW2730001", kas: grandTotal, bank: 0, kartuKredit: 0);

        model.Status.Should().Be(PenjualanStatusEnum.FinanciallyCleared);
        model.TrsKwitansiId.Should().Be("KW2730001");
        model.Kas.Should().Be(grandTotal);
        model.Sisa.Should().Be(0m);
    }

    [Fact]
    public void SetChargeId_records_tata_rekening_charge_id()
    {
        var model = PenjualanModel.CreateFromTelaah(
            "ARX1", "REG1", "Pasien", "DOK1", "APT1", "POLI1", "JKN00", "3", "USR1",
            DateTime.Now, CreateSampleItems());

        model.SetChargeId("CHG273001");
        model.TrsChargeId.Should().Be("CHG273001");
    }

    [Fact]
    public void Create_with_empty_items_throws_exception()
    {
        var actTelaah = () => PenjualanModel.CreateFromTelaah(
            "ARX1", "REG1", "Pasien", "DOK1", "APT1", "POLI1", "00000", "3", "USR1",
            DateTime.Now, []);
        actTelaah.Should().Throw<ApotekDomainException>();

        var actDirect = () => PenjualanModel.CreateDirect(
            "REG1", "Pasien", "DOK1", "APT1", "00000", "3", "USR1",
            DateTime.Now, []);
        actDirect.Should().Throw<ApotekDomainException>();

        var actWalkIn = () => PenjualanModel.CreateWalkIn(
            "Pembeli", "Alamat", "APT1", "USR1",
            DateTime.Now, []);
        actWalkIn.Should().Throw<ApotekDomainException>();
    }

    [Fact]
    public void CanBeModified_returns_true_when_all_guards_pass()
    {
        var model = PenjualanModel.CreateDirect(
            "REG1", "Pasien", "DOK1", "APT1", "00000", "3", "USR1",
            DateTime.Now, CreateSampleItems());

        model.CanBeModified(tataRekeningAllows: true).Should().BeTrue();
        model.CanBeModified(tataRekeningAllows: false).Should().BeTrue("no TrsChargeId is linked");

        model.SetChargeId("CHG001");
        model.CanBeModified(tataRekeningAllows: true).Should().BeTrue();
    }

    [Fact]
    public void CanBeModified_and_Update_reject_voided_transaction()
    {
        var model = PenjualanModel.CreateDirect(
            "REG1", "Pasien", "DOK1", "APT1", "00000", "3", "USR1",
            DateTime.Now, CreateSampleItems());
        model.Void("ADMIN", DateTime.Now, "Batal", tataRekeningAllows: true);

        model.CanBeModified(tataRekeningAllows: true).Should().BeFalse();

        var act = () => model.Update(CreateSampleItems(), tataRekeningAllows: true);
        act.Should().Throw<ApotekDomainException>()
            .WithMessage("*void*");
    }

    [Fact]
    public void CanBeModified_and_Update_reject_financially_cleared_transaction()
    {
        var model = PenjualanModel.CreateDirect(
            "REG1", "Pasien", "DOK1", "APT1", "00000", "3", "USR1",
            DateTime.Now, CreateSampleItems());
        model.SetPaymentClearance("KW001", kas: model.GrandTotal, bank: 0, kartuKredit: 0);

        model.CanBeModified(tataRekeningAllows: true).Should().BeFalse();

        var act = () => model.Update(CreateSampleItems(), tataRekeningAllows: true);
        act.Should().Throw<ApotekDomainException>()
            .WithMessage("*kwitansi*");
    }

    [Fact]
    public void CanBeModified_and_Update_reject_handed_over_transaction()
    {
        var model = PenjualanModel.CreateDirect(
            "REG1", "Pasien", "DOK1", "APT1", "00000", "3", "USR1",
            DateTime.Now, CreateSampleItems());
        model.UpdateHandoverInfo(new DateTime(2026, 10, 19, 9, 0, 0), "09:00:00", "PETUGAS", "DI001");

        model.CanBeModified(tataRekeningAllows: true).Should().BeFalse();

        var act = () => model.Update(CreateSampleItems(), tataRekeningAllows: true);
        act.Should().Throw<ApotekDomainException>()
            .WithMessage("*diserahkan*");
    }

    [Fact]
    public void CanBeModified_and_Update_reject_when_tata_rekening_blocks_with_charge_id()
    {
        var model = PenjualanModel.CreateDirect(
            "REG1", "Pasien", "DOK1", "APT1", "00000", "3", "USR1",
            DateTime.Now, CreateSampleItems());
        model.SetChargeId("CHG001");

        model.CanBeModified(tataRekeningAllows: false).Should().BeFalse();

        var act = () => model.Update(CreateSampleItems(), tataRekeningAllows: false);
        act.Should().Throw<ApotekDomainException>()
            .WithMessage("*Tata Rekening*");
    }

    [Fact]
    public void Update_Jenis1_updates_dokter_items_and_totals_while_preserving_identity()
    {
        var model = PenjualanModel.CreateFromTelaah(
            "ARX001", "REG001", "Budi", "DOK1", "APT1", "POLI1", "JKN00", "3", "USR1",
            new DateTime(2026, 10, 18, 10, 0, 0), CreateSampleItems(),
            pasienAlamat: "Jl. Awal", pasienKota: "Kota Awal", sex: "L");
        var originalId = model.PenjualanId;
        var originalDate = model.PenjualanDate;
        var originalTime = model.PenjualanTime;

        var newItem = PenjualanItemModel.Create(
            noUrut: 1,
            penjualanItemId: $"{originalId}001",
            brgId: "BRG002",
            brgName: "Paracetamol 500mg",
            satuanId: "TAB",
            satuanName: "Tablet",
            qty: 5,
            hargaSatuan: 1000m,
            diskon: 500m,
            biaya: 200m,
            taxProsen: 10m,
            taxRupiah: 450m,
            fee: 100m);

        model.Update(
            items: new[] { newItem },
            tataRekeningAllows: true,
            dokterId: "DOK2",
            pasienName: "IGNORED",
            pasienAlamat: "IGNORED",
            diskonLain: 150m,
            biayaLain: 300m,
            pembulatan: 50m);

        model.PenjualanId.Should().Be(originalId);
        model.JenisPenjualan.Should().Be(JenisPenjualanEnum.PrescriptionBased);
        model.RegId.Should().Be("REG001");
        model.ResepId.Should().Be("ARX001");
        model.LayananResepId.Should().Be("POLI1");
        model.LayananId.Should().Be("APT1");
        model.PenjualanDate.Should().Be(originalDate);
        model.PenjualanTime.Should().Be(originalTime);
        model.TipeJaminanId.Should().Be("JKN00");
        model.KelasId.Should().Be("3");

        model.DokterId.Should().Be("DOK2");
        model.PasienName.Should().Be("Budi");
        model.PasienAlamat.Should().Be("Jl. Awal");
        model.DiskonLain.Should().Be(150m);
        model.BiayaLain.Should().Be(300m);
        model.Pembulatan.Should().Be(50m);
        model.Items.Should().ContainSingle().Which.BrgId.Should().Be("BRG002");

        // Item: SubTotal = 5*1000 - 500 = 4500, Biaya = 200, Tax = 450, Fee = 100 => 5250
        // GrandTotal = 5250 - 150 + 300 + 50 = 5450
        model.SumSubTotal.Should().Be(4500m);
        model.GrandTotal.Should().Be(5450m);
    }

    [Fact]
    public void Update_Jenis2_updates_dokter_items_and_totals_while_preserving_identity()
    {
        var model = PenjualanModel.CreateDirect(
            "REG002", "Siti", "DOK1", "APT1", "00000", "1", "USR1",
            DateTime.Now, CreateSampleItems());
        var originalId = model.PenjualanId;

        var newItem = PenjualanItemModel.Create(
            noUrut: 1,
            penjualanItemId: $"{originalId}001",
            brgId: "BRG003",
            brgName: "Ibuprofen",
            satuanId: "TAB",
            satuanName: "Tablet",
            qty: 4,
            hargaSatuan: 3000m);

        model.Update(
            items: new[] { newItem },
            tataRekeningAllows: true,
            dokterId: "DOK9",
            biayaLain: 500m);

        model.PenjualanId.Should().Be(originalId);
        model.JenisPenjualan.Should().Be(JenisPenjualanEnum.RegisteredDirect);
        model.RegId.Should().Be("REG002");
        model.DokterId.Should().Be("DOK9");
        model.PasienName.Should().Be("Siti");
        model.GrandTotal.Should().Be(12500m);
    }

    [Fact]
    public void Update_Jenis3_WalkInOTC_updates_buyer_fields_and_marks_items_belibebas()
    {
        var model = PenjualanModel.CreateWalkIn(
            "Pembeli Lama", "Alamat Lama", "APT1", "KASIR1",
            DateTime.Now, CreateSampleItems(), pembeliKota: "Kota Lama", sex: "L");
        var originalId = model.PenjualanId;

        var newItem = PenjualanItemModel.Create(
            noUrut: 1,
            penjualanItemId: $"{originalId}001",
            brgId: "BRG004",
            brgName: "Vitamin C",
            satuanId: "BTL",
            satuanName: "Botol",
            qty: 2,
            hargaSatuan: 15000m,
            isBeliBebas: false);

        model.Update(
            items: new[] { newItem },
            tataRekeningAllows: true,
            dokterId: "IGNORED",
            pasienName: "Pembeli Baru",
            pasienAlamat: "Alamat Baru",
            pasienKota: "Kota Baru",
            sex: "P",
            diskonLain: 2000m);

        model.PenjualanId.Should().Be(originalId);
        model.JenisPenjualan.Should().Be(JenisPenjualanEnum.WalkInOTC);
        model.DokterId.Should().BeEmpty();
        model.PasienName.Should().Be("Pembeli Baru");
        model.PasienAlamat.Should().Be("Alamat Baru");
        model.PasienKota.Should().Be("Kota Baru");
        model.Sex.Should().Be("P");
        model.Items.Should().ContainSingle().Which.IsBeliBebas.Should().BeTrue();
        model.GrandTotal.Should().Be(28000m);
    }

    [Fact]
    public void CanBeModified_and_Update_reject_registered_transaction_when_isRegKeluar_is_true()
    {
        var model = PenjualanModel.CreateDirect(
            "REG1", "Pasien", "DOK1", "APT1", "00000", "3", "USR1",
            DateTime.Now, CreateSampleItems());

        model.CanBeModified(tataRekeningAllows: true, isRegKeluar: true).Should().BeFalse();

        var act = () => model.Update(CreateSampleItems(), tataRekeningAllows: true, isRegKeluar: true);
        act.Should().Throw<ApotekDomainException>()
            .WithMessage("*REG1*sudah keluar*");
    }

    [Fact]
    public void CanBeModified_and_Update_allow_registered_transaction_when_isRegKeluar_is_false()
    {
        var model = PenjualanModel.CreateDirect(
            "REG1", "Pasien", "DOK1", "APT1", "00000", "3", "USR1",
            DateTime.Now, CreateSampleItems());

        model.CanBeModified(tataRekeningAllows: true, isRegKeluar: false).Should().BeTrue();
        model.Update(CreateSampleItems(), tataRekeningAllows: true, isRegKeluar: false);
        model.Items.Should().HaveCount(1);
    }

    [Fact]
    public void CanBeModified_Update_and_Void_exempt_WalkInOTC_even_when_isRegKeluar_is_true()
    {
        var model = PenjualanModel.CreateWalkIn(
            "Pembeli OTC", "Alamat", "APT1", "KASIR1",
            DateTime.Now, CreateSampleItems());

        model.CanBeModified(tataRekeningAllows: true, isRegKeluar: true).Should().BeTrue();
        model.Update(CreateSampleItems(), tataRekeningAllows: true, isRegKeluar: true);
        model.Void("SUPERVISOR1", DateTime.Now, "Batal OTC", tataRekeningAllows: true, isRegKeluar: true);
        model.IsVoid.Should().BeTrue();
    }

    [Fact]
    public void Void_rejects_registered_transaction_when_isRegKeluar_is_true()
    {
        var model = PenjualanModel.CreateDirect(
            "REG1", "Pasien", "DOK1", "APT1", "00000", "3", "USR1",
            DateTime.Now, CreateSampleItems());

        var act = () => model.Void("SUPERVISOR1", DateTime.Now, "Batal", tataRekeningAllows: true, isRegKeluar: true);
        act.Should().Throw<ApotekDomainException>()
            .WithMessage("*REG1*sudah keluar*");
        model.IsVoid.Should().BeFalse();
    }

    [Fact]
    public void Void_allows_registered_transaction_when_isRegKeluar_is_false()
    {
        var model = PenjualanModel.CreateDirect(
            "REG1", "Pasien", "DOK1", "APT1", "00000", "3", "USR1",
            DateTime.Now, CreateSampleItems());

        model.Void("SUPERVISOR1", DateTime.Now, "Batal", tataRekeningAllows: true, isRegKeluar: false);
        model.IsVoid.Should().BeTrue();
    }

    [Fact]
    public void Void_rejects_transaction_when_TglSerah_is_set()
    {
        var model = PenjualanModel.CreateFromTelaah(
            "ARX1", "REG1", "Pasien", "DOK1", "APT1", "POLI1", "00000", "3", "USR1",
            DateTime.Now, CreateSampleItems());

        model.UpdateHandoverInfo(new DateTime(2026, 12, 15), "10:30:00", "FARMASI1", "DI2730001A");

        var act = () => model.Void("SUPERVISOR1", DateTime.Now, "Batal setelah serah", tataRekeningAllows: true);
        act.Should().Throw<ApotekDomainException>()
            .WithMessage("*sudah diserahkan ke pasien*");

        model.IsVoid.Should().BeFalse();
        model.Status.Should().Be(PenjualanStatusEnum.Issued);
    }
}
