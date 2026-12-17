using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.ApotekContext.PenjualanFeature.UseCases;
using Bilreg.Application.SalesContext.ResepFeature.UseCases;
using Nuna.Lib.ValidationHelper;
using Bilreg.Domain.AdmisiContext.JaminanFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.AdmisiContext.RujukanFeature;
using Bilreg.Domain.ApotekContext.PenjualanFeature;
using Bilreg.Domain.ApotekContext.QueueFeature;
using Bilreg.Domain.ApotekContext.Shared;
using Bilreg.Domain.ApotekContext.TelaahResepFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.SalesContext.ResepFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Test.ApotekContext.Support;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using TipeBrgType = Bilreg.Domain.BrgContext.PricingPolicyFeature.TipeBrgType;

namespace Bilreg.Test.ApotekContext.PenjualanFeature;

public class PenjualanSearchResepHandlerTest
{
    private readonly InMemoryResepRepo _resepRepo = new();
    private readonly InMemoryPenjualanRepo _penjualanRepo = new();
    private readonly InMemoryTelaahRepo _telaahRepo = new();
    private readonly InMemoryQueueMappingRepo _mappingRepo = new();
    private readonly Mock<ITglJamProvider> _tglJamProvider = new();
    private readonly PenjualanSearchResepHandler _sut;

    public PenjualanSearchResepHandlerTest()
    {
        _tglJamProvider.Setup(x => x.Now).Returns(new DateTime(2026, 11, 18, 10, 0, 0));
        _sut = new PenjualanSearchResepHandler(_resepRepo, _penjualanRepo, _telaahRepo, _mappingRepo, _tglJamProvider.Object);
    }

    [Fact]
    public async Task Search_by_MedicalRecordNo_returns_matching_prescription()
    {
        // Arrange
        var resep = SeedResep("KP001", "REG01", "MR001", "Budi Santoso", ("B01", "Paracetamol", 10m));

        // Act
        var result = await _sut.Handle(new PenjualanSearchResepQry("MR001"), default);

        // Assert
        result.Should().ContainSingle();
        var item = result.First();
        item.ResepId.Should().Be("KP001");
        item.PasienId.Should().Be("MR001");
        item.PasienName.Should().Be("Budi Santoso");
        item.RegId.Should().Be("REG01");
        item.IsBilled.Should().BeFalse();
    }

    [Fact]
    public async Task Search_with_registration_id_and_null_date_allows_cross_date_search()
    {
        // Arrange
        var resep = SeedResep("KP0309043A", "RG01376590", "337502200259299", "PUJI ASIH", ("B01", "Amlodipine", 30m));

        // Act
        var result = await _sut.Handle(new PenjualanSearchResepQry("RG01376590", null), default);

        // Assert
        result.Should().ContainSingle();
        var item = result.First();
        item.ResepId.Should().Be("KP0309043A");
        item.RegId.Should().Be("RG01376590");
        item.PasienName.Should().Be("PUJI ASIH");
    }

    [Fact]
    public async Task Search_with_empty_query_and_null_date_defaults_to_business_date_provider()
    {
        // Arrange
        _tglJamProvider.Setup(x => x.Now).Returns(new DateTime(2024, 6, 6, 8, 0, 0));
        SeedResep("KP001", "REG01", "MR001", "Pasien A", ("B01", "Paracetamol", 10m));

        // Act
        var result = await _sut.Handle(new PenjualanSearchResepQry(string.Empty, null), default);

        // Assert
        result.Should().NotBeNull();
        _tglJamProvider.Verify(x => x.Now, Times.AtLeastOnce);
    }

    [Fact]
    public async Task Search_by_RegistrationId_returns_matching_prescription()
    {
        // Arrange
        var resep = SeedResep("KP002", "REG-RAD-100", "MR002", "Siti Rahma", ("B01", "Amoxicillin", 15m));

        // Act
        var result = await _sut.Handle(new PenjualanSearchResepQry("REG-RAD-100"), default);

        // Assert
        result.Should().ContainSingle();
        result[0].ResepId.Should().Be("KP002");
        result[0].PasienName.Should().Be("Siti Rahma");
    }

    [Fact]
    public async Task Search_by_PatientName_returns_matching_prescription()
    {
        // Arrange
        var resep = SeedResep("KP003", "REG03", "MR003", "Ahmad Fauzi", ("B02", "Antasida", 5m));

        // Act
        var result = await _sut.Handle(new PenjualanSearchResepQry("Fauzi"), default);

        // Assert
        result.Should().ContainSingle();
        result[0].ResepId.Should().Be("KP003");
        result[0].PasienName.Should().Be("Ahmad Fauzi");
    }

    [Fact]
    public async Task Search_by_ResepId_returns_matching_prescription()
    {
        // Arrange
        var resep = SeedResep("KP999", "REG04", "MR004", "Dewi Lestari", ("B03", "Cetirizine", 10m));

        // Act
        var result = await _sut.Handle(new PenjualanSearchResepQry("KP999"), default);

        // Assert
        result.Should().ContainSingle();
        result[0].ResepId.Should().Be("KP999");
    }

    [Fact]
    public async Task Prescription_already_billed_in_dobill_umum_is_included_with_is_billed_true()
    {
        // Arrange
        var resep = SeedResep("KP010", "REG10", "MR010", "Pasien Billed", ("B01", "Drug A", 10m));
        
        // Simulasikan tagihan komersial DU... telah terbit untuk resep ini
        var pItem = PenjualanItemModel.Create(
            noUrut: 1,
            penjualanItemId: "DU2400000101",
            brgId: "B01",
            brgName: "Drug A",
            satuanId: "TAB",
            satuanName: "Tablet",
            qty: 10,
            hargaSatuan: 500);

        var duModel = PenjualanModel.CreateFromTelaah(
            resepId: "KP010",
            regId: "REG10",
            pasienName: "Pasien Billed",
            dokterId: "DOK01",
            layananId: "FAR01",
            layananResepId: "FAR01",
            tipeJaminanId: "00000",
            kelasId: "3",
            petugasId: "u",
            penjualanDate: DateTime.Today,
            items: new[] { pItem },
            penjualanId: "DU24000001");
        _penjualanRepo.SaveChanges(duModel);

        // Act
        var result = await _sut.Handle(new PenjualanSearchResepQry("MR010"), default);

        // Assert: Tetap disertakan dengan IsBilled == true
        result.Should().ContainSingle();
        result[0].ResepId.Should().Be("KP010");
        result[0].IsBilled.Should().BeTrue();
    }

    [Fact]
    public async Task Prescription_with_only_voided_penjualan_is_included_with_is_billed_false()
    {
        // Arrange
        SeedResep("KP011", "REG11", "MR011", "Pasien Void Bill", ("B01", "Drug B", 5m));

        var pItem = PenjualanItemModel.Create(
            noUrut: 1,
            penjualanItemId: "DU2400000201",
            brgId: "B01",
            brgName: "Drug B",
            satuanId: "TAB",
            satuanName: "Tablet",
            qty: 5,
            hargaSatuan: 500);

        var duModel = PenjualanModel.CreateFromTelaah(
            resepId: "KP011",
            regId: "REG11",
            pasienName: "Pasien Void Bill",
            dokterId: "DOK01",
            layananId: "FAR01",
            layananResepId: "FAR01",
            tipeJaminanId: "00000",
            kelasId: "3",
            petugasId: "u",
            penjualanDate: DateTime.Today,
            items: new[] { pItem },
            penjualanId: "DU24000002");
        duModel.Void("u", DateTime.Now, "Batal tagih", tataRekeningAllows: true);
        _penjualanRepo.SaveChanges(duModel);

        // Act
        var result = await _sut.Handle(new PenjualanSearchResepQry("MR011"), default);

        // Assert: Voided PenjualanModel tidak menandai resep sebagai billed
        result.Should().ContainSingle();
        result[0].ResepId.Should().Be("KP011");
        result[0].IsBilled.Should().BeFalse();
    }

    [Fact]
    public async Task Prescription_with_approved_telaah_returns_disetujui_and_can_establish_true()
    {
        // Arrange
        var resep = SeedResep("KP020", "REG20", "MR020", "Pasien Disetujui", ("B01", "Amoxicillin", 10m));
        
        var telaah = TelaahResepModel.Open(
            resep.ResepId,
            resep.Register.RegId,
            [new TelaahResepItemModel(1, 1, "B01", "Amoxicillin", 10m, TelaahDispositionEnum.AcceptedAsPrescribed, "B01", "Amoxicillin", 10m, "", "pharm")]);
        telaah.Start("pharm", DateTime.Now);
        telaah.Complete(DateTime.Now);
        _telaahRepo.SaveChanges(telaah);

        // Act
        var result = await _sut.Handle(new PenjualanSearchResepQry("KP020"), default);

        // Assert
        result.Should().ContainSingle();
        var item = result[0];
        item.TelaahResepId.Should().Be(telaah.TelaahResepId);
        item.TelaahStatus.Should().Be((int)TelaahStatusEnum.Approved);
        item.TelaahStatusDesc.Should().Be("Disetujui");
        item.CanEstablishSalesOrder.Should().BeTrue();
        item.Items.Should().ContainSingle();
        item.Items[0].AcceptedQty.Should().Be(10m);
        item.Items[0].Disposition.Should().Be((int)TelaahDispositionEnum.AcceptedAsPrescribed);
    }

    [Fact]
    public async Task Prescription_without_telaah_returns_belum_ditelaah_and_can_establish_false()
    {
        // Arrange
        var resep = SeedResep("KP030", "REG30", "MR030", "Pasien Belum Telaah", ("B01", "Drug X", 10m));

        // Act
        var result = await _sut.Handle(new PenjualanSearchResepQry("KP030"), default);

        // Assert
        result.Should().ContainSingle();
        var item = result[0];
        item.TelaahResepId.Should().BeEmpty();
        item.TelaahStatus.Should().BeNull();
        item.TelaahStatusDesc.Should().Be("Belum Ditelaah");
        item.CanEstablishSalesOrder.Should().BeFalse();
    }

    [Fact]
    public async Task Prescription_with_mapped_queue_ticket_returns_queue_info_and_pasien_hadir()
    {
        // Arrange
        var resep = SeedResep("KP040", "REG40", "MR040", "Pasien Hadir di Loket", ("B01", "Drug Y", 10m));
        
        var mapping = QueueMappingModel.Create(
            QueueDemandKindEnum.Resep,
            resep.ResepId,
            "ANT-001",
            5,
            "",
            QueueMappingMethodEnum.Manual,
            "officer",
            DateTime.Now,
            pasienHadir: true,
            pasienHadirAt: DateTime.Now);
        _mappingRepo.SaveChanges(mapping);

        // Act
        var result = await _sut.Handle(new PenjualanSearchResepQry("KP040"), default);

        // Assert
        result.Should().ContainSingle();
        var item = result[0];
        item.AntrianId.Should().Be("ANT-001");
        item.NoUrut.Should().Be(5);
        item.PasienHadir.Should().BeTrue();
        item.PasienHadirAt.Should().NotBeNull();
    }

    [Fact]
    public async Task Search_with_no_matching_prescriptions_returns_empty_list()
    {
        // Arrange
        SeedResep("KP001", "REG01", "MR001", "Budi Santoso", ("B01", "Drug", 5m));

        // Act
        var result = await _sut.Handle(new PenjualanSearchResepQry("XYZ_NON_EXISTENT"), default);

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task Search_multiple_prescriptions_for_same_reg_uses_batch_enrichment_correctly()
    {
        // Arrange
        SeedResep("KP101", "RG999001", "MR101", "Pasien Batch", ("B01", "Paracetamol", 10m));
        SeedResep("KP102", "RG999001", "MR101", "Pasien Batch", ("B02", "Amoxicillin", 15m));

        var pItem = PenjualanItemModel.Create(1, "DU2400010101", "B01", "Paracetamol", "TAB", "Tablet", 10, 1000);
        var penjualan = PenjualanModel.CreateFromTelaah(
            resepId: "KP101",
            regId: "RG999001",
            pasienName: "Pasien Batch",
            dokterId: "DOK01",
            layananId: "FAR01",
            layananResepId: "FAR01",
            tipeJaminanId: "00000",
            kelasId: "3",
            petugasId: "u",
            penjualanDate: DateTime.Today,
            items: new[] { pItem },
            penjualanId: "DU24000101");
        _penjualanRepo.SaveChanges(penjualan);

        var telaah = TelaahResepModel.Open(
            "KP101",
            "RG999001",
            [new TelaahResepItemModel(1, 1, "B01", "Paracetamol", 10m, TelaahDispositionEnum.AcceptedAsPrescribed, "B01", "Paracetamol", 10m, "", "pharm")]);
        _telaahRepo.SaveChanges(telaah);

        // Act
        var result = await _sut.Handle(new PenjualanSearchResepQry("RG999001"), default);

        // Assert
        result.Should().HaveCount(2);
        var kp101 = result.Single(x => x.ResepId == "KP101");
        var kp102 = result.Single(x => x.ResepId == "KP102");
        kp101.IsBilled.Should().BeTrue();
        kp101.TelaahResepId.Should().Be(telaah.TelaahResepId);
        kp102.IsBilled.Should().BeFalse();
        kp102.TelaahResepId.Should().BeEmpty();
    }

    [Fact]
    public async Task Racik_prescription_item_returns_populated_ordered_ListItemRacik()
    {
        // Arrange
        var resep = SeedResepRacik("KP-RACIK-01", "REG-RACIK", "MR-RACIK", "Pasien Racik");

        // Act
        var result = await _sut.Handle(new PenjualanSearchResepQry("KP-RACIK-01"), default);

        // Assert
        result.Should().ContainSingle();
        var response = result.First();
        response.Items.Should().ContainSingle();
        var item = response.Items.First();
        item.IsRacik.Should().BeTrue();
        item.ListItemRacik.Should().NotBeNull();
        item.ListItemRacik.Should().HaveCount(2);

        // Verify ordered by NoUrut
        var comp1 = item.ListItemRacik[0];
        comp1.NoUrut.Should().Be(1);
        comp1.BrgId.Should().Be("BRG-RACIK-01");
        comp1.BrgName.Should().Be("Komponen A");
        comp1.SatuanId.Should().Be("TAB");
        comp1.SatuanName.Should().Be("Tablet");
        comp1.Qty.Should().Be(10m);
        comp1.Dosis.Should().Be(5m);
        comp1.DosisTxt.Should().Be("5 tablet");

        var comp2 = item.ListItemRacik[1];
        comp2.NoUrut.Should().Be(2);
        comp2.BrgId.Should().Be("BRG-RACIK-02");
        comp2.BrgName.Should().Be("Komponen B");
        comp2.SatuanId.Should().Be("BTL");
        comp2.SatuanName.Should().Be("Botol");
        comp2.Qty.Should().Be(5m);
        comp2.Dosis.Should().Be(2.5m);
        comp2.DosisTxt.Should().Be("2.5 ml");
    }

    [Fact]
    public async Task Non_racik_prescription_item_returns_empty_ListItemRacik()
    {
        // Arrange
        var resep = SeedResep("KP-NONRACIK-01", "REG-NONRACIK", "MR-NONRACIK", "Pasien Non Racik", ("B01", "Paracetamol", 10m));

        // Act
        var result = await _sut.Handle(new PenjualanSearchResepQry("KP-NONRACIK-01"), default);

        // Assert
        result.Should().ContainSingle();
        var response = result.First();
        response.Items.Should().ContainSingle();
        var item = response.Items.First();
        item.IsRacik.Should().BeFalse();
        item.ListItemRacik.Should().NotBeNull();
        item.ListItemRacik.Should().BeEmpty();
    }

    [Fact]
    public async Task Search_with_regRepo_batch_resolves_distinct_regs_and_populates_jaminan_and_layananStok()
    {
        // Arrange
        var regRepo = new Mock<IRegRepo>();
        var reg1 = CreateReg("REG-BPJS-1", "JKN00", "BPJS Kesehatan", "1", isRanap: true);
        regRepo.Setup(x => x.LoadEntity(It.Is<IRegKey>(k => k.RegId == "REG-BPJS-1")))
            .Returns(MayBe.From(reg1));
        regRepo.Setup(x => x.LoadEntity(It.Is<IRegKey>(k => k.RegId == "REG-MISSING")))
            .Returns(MayBe<RegModel>.None);

        var sutWithReg = new PenjualanSearchResepHandler(
            _resepRepo, _penjualanRepo, _telaahRepo, _mappingRepo, _tglJamProvider.Object, regRepo.Object);

        SeedResepWithDepo("KP-REG-1", "REG-BPJS-1", "MR1", "Pasien A", "APT01", "Depo Rajal");
        SeedResepWithDepo("KP-REG-2", "REG-BPJS-1", "MR1", "Pasien A", "APT02", "Depo Ranap");
        SeedResepWithDepo("KP-REG-3", "REG-MISSING", "MR2", "Pasien B", "APT03", "Depo IGD");

        // Act
        var result = await sutWithReg.Handle(new PenjualanSearchResepQry(string.Empty, DateOnly.FromDateTime(DateTime.Today)), default);

        // Assert
        result.Should().HaveCount(3);
        regRepo.Verify(x => x.LoadEntity(It.Is<IRegKey>(k => k.RegId == "REG-BPJS-1")), Times.Once);

        var kp1 = result.Single(x => x.ResepId == "KP-REG-1");
        kp1.TipeJaminanId.Should().Be("JKN00");
        kp1.TipeJaminanName.Should().Be("BPJS Kesehatan");
        kp1.KelasId.Should().Be("1");
        kp1.IsRanap.Should().BeTrue();
        kp1.LayananStokId.Should().Be("APT01");
        kp1.LayananStokName.Should().Be("Depo Rajal");

        var kp3 = result.Single(x => x.ResepId == "KP-REG-3");
        kp3.TipeJaminanId.Should().Be("00000");
        kp3.TipeJaminanName.Should().Be("Umum");
        kp3.KelasId.Should().Be("3");
        kp3.IsRanap.Should().BeFalse();
        kp3.LayananStokId.Should().Be("APT03");
        kp3.LayananStokName.Should().Be("Depo IGD");
    }

    [Fact]
    public async Task Search_without_regRepo_defaults_registration_context_gracefully()
    {
        // Arrange: _sut uses 5-arg constructor (regRepo = null)
        SeedResep("KP-NOREG", "REG-999", "MR-999", "Pasien Default", ("B01", "Paracetamol", 5m));

        // Act
        var result = await _sut.Handle(new PenjualanSearchResepQry("KP-NOREG"), default);

        // Assert
        result.Should().ContainSingle();
        result[0].TipeJaminanId.Should().Be("00000");
        result[0].TipeJaminanName.Should().Be("Umum");
        result[0].KelasId.Should().Be("3");
        result[0].IsRanap.Should().BeFalse();
    }

    [Theory]
    [InlineData(JenisRegEnum.RegJalan, false)]
    [InlineData(JenisRegEnum.RegInap, true)]
    [InlineData(JenisRegEnum.External, false)]
    [InlineData(JenisRegEnum.Darurat, false)]
    [InlineData(JenisRegEnum.ExternalInap, true)]
    public async Task Search_detects_IsRanap_correctly_for_each_JenisReg(JenisRegEnum jenisReg, bool expectedIsRanap)
    {
        var regRepo = new Mock<IRegRepo>();
        var reg = CreateReg("REG-JNS-1", "00000", "Umum", "3", jenisReg);
        regRepo.Setup(x => x.LoadEntity(It.Is<IRegKey>(k => k.RegId == "REG-JNS-1")))
            .Returns(MayBe.From(reg));

        var sutWithReg = new PenjualanSearchResepHandler(
            _resepRepo, _penjualanRepo, _telaahRepo, _mappingRepo, _tglJamProvider.Object, regRepo.Object);
        SeedResep("KP-JNS-1", "REG-JNS-1", "MR1", "Pasien Test", ("B01", "Paracetamol", 5m));

        var result = await sutWithReg.Handle(new PenjualanSearchResepQry("KP-JNS-1"), default);

        result.Should().ContainSingle();
        result[0].IsRanap.Should().Be(expectedIsRanap);
    }

    #region Helpers

    private static RegModel CreateReg(string regId, string tipeJaminanId, string tipeJaminanName, string kelasId, bool isRanap)
        => CreateReg(regId, tipeJaminanId, tipeJaminanName, kelasId, isRanap ? JenisRegEnum.RegInap : JenisRegEnum.RegJalan);

    private static RegModel CreateReg(string regId, string tipeJaminanId, string tipeJaminanName, string kelasId, JenisRegEnum jenisReg)
    {
        return new RegModel(
            regId,
            DateOnly.FromDateTime(DateTime.Today),
            new AuditInfoType("tester", DateTime.Today),
            AuditInfoType.Default,
            AuditInfoType.Default,
            AuditInfoType.Default,
            jenisReg,
            new PasienReff("MR1", "Pasien A", new DateOnly(1990, 1, 1), "L"),
            new TipeJaminanReff(tipeJaminanId, tipeJaminanName),
            PolisModel.Default.ToReff(),
            new KelasReff(kelasId, $"Kelas {kelasId}"),
            CaraMasukDkType.Default,
            RujukanType.Default.ToReff(),
            new PpaReff("DOK01", "dr. Test"),
            new LayananReff("POLI01", "Poli Test"),
            KarcisType.Default.ToReff(),
            RegEligibilityType.Default,
            []);
    }

    private ResepModel SeedResepWithDepo(
        string resepId,
        string regId,
        string pasienId,
        string pasienName,
        string layananStokId,
        string layananStokName)
    {
        var regReff = new RegReff(regId, pasienId, pasienName);
        var resep = new ResepModel(
            resepId: resepId,
            reg: regReff,
            bodyMetric: BodyMetricType.Default(),
            dokter: DokterType.Default.ToReff(),
            layanan: LayananType.Default.ToReff(),
            layananStok: new LayananReff(layananStokId, layananStokName),
            urgenitas: UrgenitasType.Default,
            tipeBrg: TipeBrgType.Default.ToReff(),
            iter: 0,
            description: "Test Prescription",
            tglRencanaPeriksa: DateTime.Today,
            resepAsalReffId: AppConst.DASH,
            voidReason: AppConst.DASH,
            auditTrail: AuditTrailType.Create("doctor", DateTime.Now),
            listObat: []);
        resep.AddObat(BrgObatType.Default with { BrgId = "B01", BrgName = "Paracetamol" }, SatuanType.Default, 10m, 0, "3x1", "Sesudah Makan", "");
        _resepRepo.SaveChanges(resep);
        return resep;
    }

    private ResepModel SeedResep(
        string resepId,
        string regId,
        string pasienId,
        string pasienName,
        params (string brgId, string brgName, decimal qty)[] items)
    {
        var regReff = new RegReff(regId, pasienId, pasienName);
        var resep = new ResepModel(
            resepId: resepId,
            reg: regReff,
            bodyMetric: BodyMetricType.Default(),
            dokter: DokterType.Default.ToReff(),
            layanan: LayananType.Default.ToReff(),
            layananStok: LayananType.Default.ToReff(),
            urgenitas: UrgenitasType.Default,
            tipeBrg: TipeBrgType.Default.ToReff(),
            iter: 0,
            description: "Test Prescription",
            tglRencanaPeriksa: DateTime.Today,
            resepAsalReffId: AppConst.DASH,
            voidReason: AppConst.DASH,
            auditTrail: AuditTrailType.Create("doctor", DateTime.Now),
            listObat: []);

        foreach (var (brgId, brgName, qty) in items)
        {
            var brg = BrgObatType.Default with { BrgId = brgId, BrgName = brgName };
            resep.AddObat(brg, SatuanType.Default, qty, 0, "3x1", "Sesudah Makan", "");
        }

        _resepRepo.SaveChanges(resep);
        return resep;
    }

    private ResepModel SeedResepRacik(
        string resepId,
        string regId,
        string pasienId,
        string pasienName)
    {
        var regReff = new RegReff(regId, pasienId, pasienName);
        var resep = new ResepModel(
            resepId: resepId,
            reg: regReff,
            bodyMetric: BodyMetricType.Default(),
            dokter: DokterType.Default.ToReff(),
            layanan: LayananType.Default.ToReff(),
            layananStok: LayananType.Default.ToReff(),
            urgenitas: UrgenitasType.Default,
            tipeBrg: TipeBrgType.Default.ToReff(),
            iter: 0,
            description: "Test Racik Prescription",
            tglRencanaPeriksa: DateTime.Today,
            resepAsalReffId: AppConst.DASH,
            voidReason: AppConst.DASH,
            auditTrail: AuditTrailType.Create("doctor", DateTime.Now),
            listObat: []);

        // Add racik obat with components
        var brgRacik = BrgObatType.Default with { BrgId = "BRG-RACIK-WADAH", BrgName = "Racikan Campuran" };
        var satuan = SatuanType.Default;
        resep.AddObat(brgRacik, satuan, 1m, 0, "3x1", "Sesudah Makan", "");

        // Get the added obat and add racik components
        var obatRacik = resep.ListObat.First();

        var brgComp1 = BrgObatType.Default with { BrgId = "BRG-RACIK-01", BrgName = "Komponen A" };
        obatRacik.AddItemRacik(brgComp1, SatuanType.Default, 10m, 5m, "5 tablet");

        var brgComp2 = BrgObatType.Default with { BrgId = "BRG-RACIK-02", BrgName = "Komponen B" };
        obatRacik.AddItemRacik(brgComp2, SatuanType.Default, 5m, 2.5m, "2.5 ml");

        _resepRepo.SaveChanges(resep);
        return resep;
    }

    #endregion
}
