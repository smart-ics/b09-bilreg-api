using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.ApotekContext.PenjualanFeature;
using Bilreg.Application.ApotekContext.PenjualanFeature.UseCases;
using Bilreg.Application.ApotekContext.QueueFeature;
using Bilreg.Application.ApotekContext.Shared;
using Bilreg.Application.ApotekContext.TelaahResepFeature;
using Bilreg.Application.SalesContext.ResepFeature;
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
using MediatR;
using Moq;
using Nuna.Lib.PatternHelper;
using TipeBrgType = Bilreg.Domain.BrgContext.PricingPolicyFeature.TipeBrgType;

namespace Bilreg.Test.ApotekContext.PenjualanFeature;

public class PenjualanCommandTest
{
    private readonly InMemoryPenjualanRepo _penjualanRepo = new();
    private readonly InMemoryTelaahRepo _telaahRepo = new();
    private readonly InMemoryResepRepo _resepRepo = new();
    private readonly FakeRegRepo _regRepo = new();
    private readonly FakeTrkTarifPricingPort _pricingPort = new();
    private readonly FakeTrkBillingChargePort _billingChargePort = new();
    private readonly FakeTataRekeningPermissionPort _permissionPort = new();
    private readonly FakeFornasCheckPort _fornasCheckPort = new();
    private readonly AllowAllAuth _auth = new();
    private readonly InMemoryQueueMappingRepo _mappingRepo = new();
    private readonly Mock<IApotekQueueEntryRepo> _queueEntryRepo = new();
    private readonly Mock<IPharmacyQueuePublisher> _publisher = new();
    private readonly Mock<ITrackerPharmacyPort> _trackerPort = new();
    private readonly Mock<IPharmacyServicePointRepo> _servicePointRepo = new();

    #region Helpers

    private RegModel SeedReg(
        string regId = "REG001",
        string tipeJaminanId = "00000",
        bool isRanap = false,
        bool isAktif = true,
        string pasienName = "Budi Santoso",
        JenisRegEnum? jenisReg = null)
    {
        var pasienReff = new PasienReff("PAS001", pasienName, new DateOnly(1990, 1, 1), "L");
        var reg = new RegModel(
            regId,
            DateOnly.FromDateTime(DateTime.Today),
            new AuditInfoType("tester", DateTime.Today),
            isAktif ? AuditInfoType.Default : new AuditInfoType("USER", DateTime.Now),
            AuditInfoType.Default,
            AuditInfoType.Default,
            jenisReg ?? (isRanap ? JenisRegEnum.RegInap : JenisRegEnum.RegJalan),
            pasienReff,
            new TipeJaminanReff(tipeJaminanId, tipeJaminanId == "JKN00" ? "BPJS Kesehatan" : "Umum"),
            PolisModel.Default.ToReff(),
            KelasType.Default.ToReff(),
            CaraMasukDkType.Default,
            RujukanType.Default.ToReff(),
            new PpaReff("DOK001", "dr. Subroto, Sp.PD"),
            new LayananReff("POLI01", "Poli Penyakit Dalam"),
            KarcisType.Default.ToReff(),
            RegEligibilityType.Default,
            []);

        _regRepo.SaveChanges(reg);
        return reg;
    }

    private ResepModel SeedResep(string resepId, RegModel reg, params (string brgId, string brgName, decimal qty)[] items)
    {
        var listObat = new List<ResepObatType>();
        int no = 1;
        foreach (var item in items)
        {
            var brg = BrgObatType.Default with { BrgId = item.brgId, BrgName = item.brgName };
            var etiket = EtiketType.Default with { Signa = "3x1", Instruction = "Sesudah makan", Note = "Habiskan" };
            var obat = ResepObatType.Create(no++, brg, SatuanType.Default, item.qty, 0, etiket);
            listObat.Add(obat);
        }

        var resep = new ResepModel(
            resepId,
            reg.ToReff(),
            BodyMetricType.Default(),
            new DokterReff(reg.Dokter.PpaId, reg.Dokter.PpaName),
            new LayananReff(reg.Layanan.LayananId, reg.Layanan.LayananName),
            UrgenitasType.Default,
            TipeBrgType.Default.ToReff(),
            0,
            "Resep Uji",
            AuditTrailType.Default,
            listObat);

        _resepRepo.SaveChanges(resep);
        return resep;
    }

    private TelaahResepModel SeedTelaah(string resepId, string regId, TelaahStatusEnum status, params (string brgId, string brgName, decimal qty, TelaahDispositionEnum disp)[] items)
    {
        var telaahItems = new List<TelaahResepItemModel>();
        int no = 1;
        foreach (var it in items)
        {
            var acceptedQty = it.disp == TelaahDispositionEnum.Rejected ? 0 : it.qty;
            telaahItems.Add(new TelaahResepItemModel(
                itemNo: no,
                resepItemNo: no++,
                disposition: it.disp,
                acceptedBrgId: it.brgId,
                acceptedBrgName: it.brgName,
                acceptedQty: acceptedQty,
                reason: it.disp == TelaahDispositionEnum.Rejected ? "Tidak tersedia" : "",
                pharmacistId: "APT01"));
        }

        var telaah = TelaahResepModel.Open(resepId, regId, telaahItems);
        if (status is TelaahStatusEnum.Approved or TelaahStatusEnum.PartiallyApproved or TelaahStatusEnum.Rejected)
        {
            telaah.Start("APT01", DateTime.Now);
            telaah.Complete(DateTime.Now);
        }

        _telaahRepo.SaveChanges(telaah);
        return telaah;
    }

    #endregion

    #region 1. PenjualanCreateFromTelaahCmd Tests

    [Fact]
    public async Task CreateFromTelaah_single_document_for_non_bpjs_succeeds()
    {
        // Arrange
        var reg = SeedReg("REG001", "00000", isRanap: false);
        var resep = SeedResep("RSP001", reg, ("BRG01", "Paracetamol 500mg", 10m), ("BRG02", "Amoxicillin 500mg", 15m));
        SeedTelaah("RSP001", reg.RegId, TelaahStatusEnum.Approved,
            ("BRG01", "Paracetamol 500mg", 10m, TelaahDispositionEnum.AcceptedAsPrescribed),
            ("BRG02", "Amoxicillin 500mg", 15m, TelaahDispositionEnum.AcceptedAsPrescribed));

        var sut = new PenjualanCreateFromTelaahHandler(
            _penjualanRepo, _telaahRepo, _resepRepo, _regRepo, _pricingPort, _billingChargePort, _auth, _fornasCheckPort);

        var cmd = new PenjualanCreateFromTelaahCmd("USER01", "RSP001");

        // Act
        var result = await sut.Handle(cmd, default);

        // Assert
        result.Should().HaveCount(1);
        var penjualanId = result[0];
        penjualanId.Should().StartWith("DU");

        var stored = _penjualanRepo.LoadEntity(new PenjualanKey(penjualanId)).Value;
        stored.ResepId.Should().Be("RSP001");
        stored.RegId.Should().Be("REG001");
        stored.TipeJaminanId.Should().Be("00000");
        stored.Status.Should().Be(PenjualanStatusEnum.Issued);
        stored.Items.Should().HaveCount(2);
        stored.Items.All(x => x.PenjualanItemId.StartsWith(penjualanId)).Should().BeTrue();
        stored.Items.All(x => x.NilaiKlaim == 0).Should().BeTrue();
        stored.TrsMutasiId.Should().BeEmpty();
        stored.TglSerah.Should().Be(ApotekDate.Empty);
    }

    [Fact]
    public async Task CreateFromTelaah_single_document_for_bpjs_all_fornas_has_nilaiklaim()
    {
        // Arrange
        var reg = SeedReg("REG002", "JKN00", isRanap: false);
        var resep = SeedResep("RSP002", reg, ("BRG01", "Paracetamol 500mg", 10m));
        SeedTelaah("RSP002", reg.RegId, TelaahStatusEnum.Approved,
            ("BRG01", "Paracetamol 500mg", 10m, TelaahDispositionEnum.AcceptedAsPrescribed));

        var sut = new PenjualanCreateFromTelaahHandler(
            _penjualanRepo, _telaahRepo, _resepRepo, _regRepo, _pricingPort, _billingChargePort, _auth, _fornasCheckPort);

        var cmd = new PenjualanCreateFromTelaahCmd("USER01", "RSP002");

        // Act
        var result = await sut.Handle(cmd, default);

        // Assert
        result.Should().HaveCount(1);
        var stored = _penjualanRepo.LoadEntity(new PenjualanKey(result[0])).Value;
        stored.TipeJaminanId.Should().Be("JKN00");
        stored.Items.Should().HaveCount(1);
        stored.Items[0].NilaiKlaim.Should().Be(stored.Items[0].Total);
    }

    [Fact]
    public async Task CreateFromTelaah_mixed_payer_bpjs_automatically_splits_into_two_du_documents()
    {
        // Arrange
        var reg = SeedReg("REG003", "JKN00", isRanap: false);
        var resep = SeedResep("RSP003", reg,
            ("BRG01", "Paracetamol Fornas", 10m),
            ("BRG02", "Suplemen Non-Fornas", 5m));

        SeedTelaah("RSP003", reg.RegId, TelaahStatusEnum.Approved,
            ("BRG01", "Paracetamol Fornas", 10m, TelaahDispositionEnum.AcceptedAsPrescribed),
            ("BRG02", "Suplemen Non-Fornas", 5m, TelaahDispositionEnum.AcceptedAsPrescribed));

        _fornasCheckPort.NonFornasItemIds.Add("BRG02");

        var sut = new PenjualanCreateFromTelaahHandler(
            _penjualanRepo, _telaahRepo, _resepRepo, _regRepo, _pricingPort, _billingChargePort, _auth, _fornasCheckPort);

        var cmd = new PenjualanCreateFromTelaahCmd("USER01", "RSP003");

        // Act
        var result = await sut.Handle(cmd, default);

        // Assert: 2 DU Documents produced with distinct collision-free IDs
        result.Should().HaveCount(2);
        result[0].Should().NotBe(result[1]);
        result[0].Should().EndWith("A");
        result[1].Should().EndWith("B");

        var bpjsDoc = _penjualanRepo.LoadEntity(new PenjualanKey(result[0])).Value;
        var mandiriDoc = _penjualanRepo.LoadEntity(new PenjualanKey(result[1])).Value;

        // BPJS DU Document: Fornas only, JKN00, has nilaiKlaim
        bpjsDoc.TipeJaminanId.Should().Be("JKN00");
        bpjsDoc.Items.Should().HaveCount(1);
        bpjsDoc.Items[0].BrgId.Should().Be("BRG01");
        bpjsDoc.Items[0].NilaiKlaim.Should().Be(bpjsDoc.Items[0].Total);
        bpjsDoc.ResepId.Should().Be("RSP003");
        bpjsDoc.RegId.Should().Be("REG003");

        // Mandiri DU Document: Non-Fornas only, 00000, zero nilaiKlaim
        mandiriDoc.TipeJaminanId.Should().Be("00000");
        mandiriDoc.Items.Should().HaveCount(1);
        mandiriDoc.Items[0].BrgId.Should().Be("BRG02");
        mandiriDoc.Items[0].NilaiKlaim.Should().Be(0);
        mandiriDoc.ResepId.Should().Be("RSP003");
        mandiriDoc.RegId.Should().Be("REG003");
    }

    [Fact]
    public async Task CreateFromTelaah_mixed_payer_split_repeated_in_loop_never_generates_colliding_ids()
    {
        for (int i = 0; i < 20; i++)
        {
            var regId = $"REG_M_{i:D3}";
            var resepId = $"RSP_M_{i:D3}";

            var reg = SeedReg(regId, "JKN00", isRanap: false);
            var resep = SeedResep(resepId, reg,
                ("BRG01", "Paracetamol Fornas", 10m),
                ("BRG02", "Suplemen Non-Fornas", 5m));

            SeedTelaah(resepId, reg.RegId, TelaahStatusEnum.Approved,
                ("BRG01", "Paracetamol Fornas", 10m, TelaahDispositionEnum.AcceptedAsPrescribed),
                ("BRG02", "Suplemen Non-Fornas", 5m, TelaahDispositionEnum.AcceptedAsPrescribed));

            _fornasCheckPort.NonFornasItemIds.Add("BRG02");

            var sut = new PenjualanCreateFromTelaahHandler(
                _penjualanRepo, _telaahRepo, _resepRepo, _regRepo, _pricingPort, _billingChargePort, _auth, _fornasCheckPort);

            var cmd = new PenjualanCreateFromTelaahCmd("USER01", resepId);
            var result = await sut.Handle(cmd, default);

            result.Should().HaveCount(2);
            result[0].Should().NotBe(result[1]);
            result[0].Should().EndWith("A");
            result[1].Should().EndWith("B");

            var bpjsDoc = _penjualanRepo.LoadEntity(new PenjualanKey(result[0])).Value;
            var mandiriDoc = _penjualanRepo.LoadEntity(new PenjualanKey(result[1])).Value;

            bpjsDoc.TipeJaminanId.Should().Be("JKN00");
            mandiriDoc.TipeJaminanId.Should().Be("00000");
        }
    }

    [Fact]
    public async Task CreateFromTelaah_for_ranap_triggers_billing_charge_and_saves_charge_id()
    {
        // Arrange
        var reg = SeedReg("REG004", "00000", isRanap: true);
        var resep = SeedResep("RSP004", reg, ("BRG01", "Ceftriaxone 1g", 2m));
        SeedTelaah("RSP004", reg.RegId, TelaahStatusEnum.Approved,
            ("BRG01", "Ceftriaxone 1g", 2m, TelaahDispositionEnum.AcceptedAsPrescribed));

        var sut = new PenjualanCreateFromTelaahHandler(
            _penjualanRepo, _telaahRepo, _resepRepo, _regRepo, _pricingPort, _billingChargePort, _auth, _fornasCheckPort);

        var cmd = new PenjualanCreateFromTelaahCmd("USER01", "RSP004");

        // Act
        var result = await sut.Handle(cmd, default);

        // Assert
        result.Should().HaveCount(1);
        _billingChargePort.ChargedRequests.Should().HaveCount(1);

        var stored = _penjualanRepo.LoadEntity(new PenjualanKey(result[0])).Value;
        stored.TrsChargeId.Should().NotBeNullOrWhiteSpace();
        stored.TrsChargeId.Should().StartWith("TB");
    }

    [Fact]
    public async Task CreateFromTelaah_is_idempotent_when_called_again_for_same_resep()
    {
        // Arrange
        var reg = SeedReg("REG005", "00000", isRanap: false);
        var resep = SeedResep("RSP005", reg, ("BRG01", "Paracetamol 500mg", 10m));
        SeedTelaah("RSP005", reg.RegId, TelaahStatusEnum.Approved,
            ("BRG01", "Paracetamol 500mg", 10m, TelaahDispositionEnum.AcceptedAsPrescribed));

        var sut = new PenjualanCreateFromTelaahHandler(
            _penjualanRepo, _telaahRepo, _resepRepo, _regRepo, _pricingPort, _billingChargePort, _auth, _fornasCheckPort);

        var cmd = new PenjualanCreateFromTelaahCmd("USER01", "RSP005");

        // Act
        var firstCall = await sut.Handle(cmd, default);
        var secondCall = await sut.Handle(cmd, default);

        // Assert
        secondCall.Should().BeEquivalentTo(firstCall);
        _penjualanRepo.Store.Should().HaveCount(1);
    }

    [Fact]
    public async Task CreateFromTelaah_throws_when_telaah_is_not_approved()
    {
        // Arrange
        var reg = SeedReg("REG006", "00000", isRanap: false);
        var resep = SeedResep("RSP006", reg, ("BRG01", "Paracetamol 500mg", 10m));
        SeedTelaah("RSP006", reg.RegId, TelaahStatusEnum.UnderReview,
            ("BRG01", "Paracetamol 500mg", 10m, TelaahDispositionEnum.Pending));

        var sut = new PenjualanCreateFromTelaahHandler(
            _penjualanRepo, _telaahRepo, _resepRepo, _regRepo, _pricingPort, _billingChargePort, _auth, _fornasCheckPort);

        var cmd = new PenjualanCreateFromTelaahCmd("USER01", "RSP006");

        // Act & Assert
        var act = () => sut.Handle(cmd, default);
        await act.Should().ThrowAsync<ApotekDomainException>()
            .WithMessage("*telaah belum Approved atau PartiallyApproved*");
    }

    [Fact]
    public async Task CreateFromTelaah_WithAntrianContext_CreatesMapping_BackfillsRegistration_TransitionsToPenyiapan_AndPublishesSignalR()
    {
        // Arrange
        var reg = SeedReg("REG_Q01", "00000", isRanap: false);
        var resep = SeedResep("RSP_Q01", reg, ("BRG01", "Paracetamol 500mg", 10m));
        SeedTelaah("RSP_Q01", reg.RegId, TelaahStatusEnum.Approved,
            ("BRG01", "Paracetamol 500mg", 10m, TelaahDispositionEnum.AcceptedAsPrescribed));

        var entry = ApotekQueueEntryModel.Create("ANT_Q01", 1, "SP01", "B");
        entry.ApotekPhase.Should().Be(ApotekPhaseEnum.TAKEN);
        _queueEntryRepo.Setup(x => x.Get("ANT_Q01", 1)).Returns(MayBe.From(entry));

        var sp = PharmacyServicePointModel.Create("SP01", "DEP01", "Umum", "B", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        _servicePointRepo.Setup(x => x.Get("SP01")).Returns(MayBe.From(sp));

        var sut = new PenjualanCreateFromTelaahHandler(
            _penjualanRepo, _telaahRepo, _resepRepo, _regRepo, _pricingPort, _billingChargePort, _auth, _fornasCheckPort,
            pasienRepo: null,
            mappingRepo: _mappingRepo,
            queueEntryRepo: _queueEntryRepo.Object,
            publisher: _publisher.Object,
            trackerPort: _trackerPort.Object,
            servicePointRepo: _servicePointRepo.Object);

        var cmd = new PenjualanCreateFromTelaahCmd(
            UserId: "USER01",
            ResepId: "RSP_Q01",
            AntrianId: "ANT_Q01",
            NoUrut: 1);

        // Act
        var createdIds = await sut.Handle(cmd, default);

        // Assert
        createdIds.Should().NotBeEmpty();
        var mapping = _mappingRepo.GetByDemand(QueueDemandKindEnum.ResepKerja, "RSP_Q01");
        mapping.HasValue.Should().BeTrue();
        mapping.Value.PasienHadir.Should().BeTrue();
        mapping.Value.AntrianId.Should().Be("ANT_Q01");
        mapping.Value.NoUrut.Should().Be(1);

        entry.RegId.Should().Be(reg.RegId);
        entry.ApotekPhase.Should().Be(ApotekPhaseEnum.PENYIAPAN);

        _trackerPort.Verify(x => x.ServeOnce("ANT_Q01", 1, "-", "RSP_Q01", It.IsAny<DateTime>()), Times.Once);
        _queueEntryRepo.Verify(x => x.SaveChanges(entry), Times.Once);
        _publisher.Verify(x => x.PublishWorklistRefresh("DEP01", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateFromTelaah_with_custom_items_uses_server_pricing_splits_bpjs_and_does_not_writeback_resep_or_telaah()
    {
        // Arrange
        var reg = SeedReg("REG-OVR-01", "JKN00", isRanap: false);
        var resep = SeedResep("RSP-OVR-01", reg, ("BRG01", "Paracetamol Fornas", 10m));
        SeedTelaah("RSP-OVR-01", reg.RegId, TelaahStatusEnum.Approved,
            ("BRG01", "Paracetamol Fornas", 10m, TelaahDispositionEnum.AcceptedAsPrescribed));

        _fornasCheckPort.NonFornasItemIds.Add("BRG-NONFORNAS");

        var sut = new PenjualanCreateFromTelaahHandler(
            _penjualanRepo, _telaahRepo, _resepRepo, _regRepo, _pricingPort, _billingChargePort, _auth, _fornasCheckPort);

        var customItems = new List<PenjualanDirectItemInput>
        {
            // Edited qty + attempted client price override (999m must be ignored in favor of 10000m)
            new("BRG01", "Paracetamol Fornas", "TAB", "Tablet", 20m, CustomHargaSatuan: 999m, Etiket: "3x1"),
            // Added racik with non-fornas component
            new("RACIK", "Puyer Tambahan", "BKS", "Bungkus", 5m, CustomFee: 1m, IsRacik: true,
                RacikComponents:
                [
                    new PenjualanDirectRacikComponentInput("BRG-NONFORNAS", "Suplemen Non-Fornas", "TAB", "Tablet", 5m, CustomHargaSatuan: 123m)
                ])
        };

        var cmd = new PenjualanCreateFromTelaahCmd(
            UserId: "USER01",
            ResepId: "RSP-OVR-01",
            Items: customItems,
            DiskonLain: 500m,
            BiayaLain: 1000m);

        // Act
        var result = await sut.Handle(cmd, default);

        // Assert: Mixed-payer split produces 2 DU documents
        result.Should().HaveCount(2);
        var bpjsDoc = _penjualanRepo.LoadEntity(new PenjualanKey(result[0])).Value;
        var mandiriDoc = _penjualanRepo.LoadEntity(new PenjualanKey(result[1])).Value;

        bpjsDoc.JenisPenjualan.Should().Be(JenisPenjualanEnum.PrescriptionBased);
        bpjsDoc.TipeJaminanId.Should().Be("JKN00");
        bpjsDoc.ResepId.Should().Be("RSP-OVR-01");
        bpjsDoc.RegId.Should().Be("REG-OVR-01");
        bpjsDoc.DiskonLain.Should().Be(500m);
        bpjsDoc.BiayaLain.Should().Be(1000m);
        bpjsDoc.Items.Should().ContainSingle();
        bpjsDoc.Items[0].Qty.Should().Be(20m);
        bpjsDoc.Items[0].HargaSatuan.Should().Be(15000m); // server-side pricing, ignored 999m

        mandiriDoc.JenisPenjualan.Should().Be(JenisPenjualanEnum.PrescriptionBased);
        mandiriDoc.TipeJaminanId.Should().Be("00000");
        mandiriDoc.Items.Should().HaveCount(2); // parent racik + 1 component
        mandiriDoc.Items[0].IsRacik.Should().BeTrue();
        mandiriDoc.Items[0].Fee.Should().Be(3000m); // server-side /R, ignored CustomFee=1m
        mandiriDoc.Items[1].IsKomponen.Should().BeTrue();
        mandiriDoc.Items[1].RacikId.Should().Be(mandiriDoc.Items[0].PenjualanItemId);
        mandiriDoc.Items[1].HargaSatuan.Should().Be(15000m); // server-side pricing, ignored 123m

        // Non-writeback: source Resep & Telaah remain unchanged
        var storedResep = _resepRepo.LoadEntity(ResepModel.Key("RSP-OVR-01")).Value;
        storedResep.ListObat.Should().ContainSingle();
        storedResep.ListObat.First().Qty.Should().Be(10m);
    }

    #endregion

    #region 2. PenjualanCreateDirectCmd Tests

    [Fact]
    public async Task CreateDirect_with_active_reg_creates_registered_direct_sale()
    {
        // Arrange
        var reg = SeedReg("REG007", "00000", isRanap: false);
        var sut = new PenjualanCreateDirectHandler(_penjualanRepo, _regRepo, _pricingPort, _billingChargePort, _auth);

        var items = new List<PenjualanDirectItemInput>
        {
            new("BRG01", "Infus RL 500ml", "BTL", "Botol", 2m),
            new("BRG02", "Abocath 20G", "PCS", "Pcs", 1m)
        };

        var cmd = new PenjualanCreateDirectCmd(
            UserId: "USER01",
            RegId: "REG007",
            DokterId: "DOK001",
            LayananId: "IGD01",
            Items: items);

        // Act
        var penjualanId = await sut.Handle(cmd, default);

        // Assert
        penjualanId.Should().StartWith("DU");
        var stored = _penjualanRepo.LoadEntity(new PenjualanKey(penjualanId)).Value;
        stored.JenisPenjualan.Should().Be(JenisPenjualanEnum.RegisteredDirect);
        stored.RegId.Should().Be("REG007");
        stored.ResepId.Should().BeEmpty();
        stored.PasienName.Should().Be("Budi Santoso");
        stored.DokterId.Should().Be("DOK001");
        stored.Items.Should().HaveCount(2);
        stored.GrandTotal.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task CreateDirect_for_ranap_triggers_billing_charge()
    {
        // Arrange
        var reg = SeedReg("REG008", "00000", isRanap: true);
        var sut = new PenjualanCreateDirectHandler(_penjualanRepo, _regRepo, _pricingPort, _billingChargePort, _auth);

        var items = new List<PenjualanDirectItemInput>
        {
            new("BRG01", "Spuit 3cc", "PCS", "Pcs", 5m)
        };

        var cmd = new PenjualanCreateDirectCmd(
            UserId: "USER01",
            RegId: "REG008",
            DokterId: "DOK001",
            LayananId: "RANAP01",
            Items: items);

        // Act
        var penjualanId = await sut.Handle(cmd, default);

        // Assert
        var stored = _penjualanRepo.LoadEntity(new PenjualanKey(penjualanId)).Value;
        stored.TrsChargeId.Should().NotBeNullOrWhiteSpace();
        _billingChargePort.ChargedRequests.Should().HaveCount(1);
    }

    [Fact]
    public async Task CreateDirect_throws_when_registration_is_inactive()
    {
        // Arrange
        var reg = SeedReg("REG009", "00000", isRanap: false, isAktif: false);
        var sut = new PenjualanCreateDirectHandler(_penjualanRepo, _regRepo, _pricingPort, _billingChargePort, _auth);

        var items = new List<PenjualanDirectItemInput>
        {
            new("BRG01", "Spuit 3cc", "PCS", "Pcs", 1m)
        };

        var cmd = new PenjualanCreateDirectCmd(
            UserId: "USER01",
            RegId: "REG009",
            DokterId: "DOK001",
            LayananId: "IGD01",
            Items: items);

        // Act & Assert
        var act = () => sut.Handle(cmd, default);
        await act.Should().ThrowAsync<ApotekDomainException>()
            .WithMessage("*tidak aktif atau sudah keluar/batal*");
    }

    [Fact]
    public async Task CreateDirect_WithAntrianContext_CreatesMapping_BackfillsRegistration_TransitionsToPenyiapan_AndPublishesSignalR()
    {
        // Arrange
        var reg = SeedReg("REG_Q02", "00000", isRanap: false);
        var entry = ApotekQueueEntryModel.Create("ANT_Q02", 2, "SP01", "B");
        entry.ApotekPhase.Should().Be(ApotekPhaseEnum.TAKEN);
        _queueEntryRepo.Setup(x => x.Get("ANT_Q02", 2)).Returns(MayBe.From(entry));

        var sp = PharmacyServicePointModel.Create("SP01", "DEP01", "Umum", "B", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        _servicePointRepo.Setup(x => x.Get("SP01")).Returns(MayBe.From(sp));

        var sut = new PenjualanCreateDirectHandler(
            _penjualanRepo, _regRepo, _pricingPort, _billingChargePort, _auth,
            pasienRepo: null,
            mappingRepo: _mappingRepo,
            queueEntryRepo: _queueEntryRepo.Object,
            publisher: _publisher.Object,
            trackerPort: _trackerPort.Object,
            servicePointRepo: _servicePointRepo.Object);

        var items = new List<PenjualanDirectItemInput>
        {
            new("BRG01", "Infus RL 500ml", "BTL", "Botol", 2m)
        };

        var cmd = new PenjualanCreateDirectCmd(
            UserId: "USER01",
            RegId: "REG_Q02",
            DokterId: "DOK001",
            LayananId: "POLI01",
            Items: items,
            AntrianId: "ANT_Q02",
            NoUrut: 2);

        // Act
        var penjualanId = await sut.Handle(cmd, default);

        // Assert
        penjualanId.Should().StartWith("DU");
        var mapping = _mappingRepo.GetByDemand(QueueDemandKindEnum.JualBebas, penjualanId);
        mapping.HasValue.Should().BeTrue();
        mapping.Value.PasienHadir.Should().BeTrue();
        mapping.Value.AntrianId.Should().Be("ANT_Q02");
        mapping.Value.NoUrut.Should().Be(2);

        entry.RegId.Should().Be("REG_Q02");
        entry.ApotekPhase.Should().Be(ApotekPhaseEnum.PENYIAPAN);

        _trackerPort.Verify(x => x.ServeOnce("ANT_Q02", 2, "-", penjualanId, It.IsAny<DateTime>()), Times.Once);
        _queueEntryRepo.Verify(x => x.SaveChanges(entry), Times.Once);
        _publisher.Verify(x => x.PublishWorklistRefresh("DEP01", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateDirect_uses_tglJamProvider_when_TransactionDate_omitted_and_forwards_isRanap()
    {
        var reg = SeedReg("REG010", "00000", isRanap: true);
        var fixedNow = new DateTime(2024, 6, 6, 14, 30, 0);
        var clock = new Bilreg.Test.Shared.TestTglJamProvider(fixedNow);
        var sut = new PenjualanCreateDirectHandler(
            _penjualanRepo, _regRepo, _pricingPort, _billingChargePort, _auth,
            tglJamProvider: clock);

        var items = new List<PenjualanDirectItemInput>
        {
            new("BRG01", "Paracetamol 500mg", "TAB", "Tablet", 2m)
        };

        var cmd = new PenjualanCreateDirectCmd(
            UserId: "USER01",
            RegId: "REG010",
            DokterId: "DOK001",
            LayananId: "FAR01",
            Items: items);

        var penjualanId = await sut.Handle(cmd, default);

        var stored = _penjualanRepo.LoadEntity(new PenjualanKey(penjualanId)).Value;
        stored.PenjualanDate.Should().Be(fixedNow);
        _pricingPort.CapturedRequests.Should().ContainSingle(r =>
            r.BrgId == "BRG01" &&
            r.TransactionDate == fixedNow &&
            r.IsRanap);
    }

    [Fact]
    public async Task CreateDirect_throws_domain_error_when_price_unavailable_and_no_custom_price()
    {
        var reg = SeedReg("REG011", "00000", isRanap: false);
        _pricingPort.UnavailablePriceBrgIds.Add("BRG_NO_HNA");
        var sut = new PenjualanCreateDirectHandler(_penjualanRepo, _regRepo, _pricingPort, _billingChargePort, _auth);

        var items = new List<PenjualanDirectItemInput>
        {
            new("BRG_NO_HNA", "Obat Tanpa HNA", "TAB", "Tablet", 1m)
        };

        var cmd = new PenjualanCreateDirectCmd(
            UserId: "USER01",
            RegId: "REG011",
            DokterId: "DOK001",
            LayananId: "FAR01",
            Items: items);

        var act = () => sut.Handle(cmd, default);
        await act.Should().ThrowAsync<ApotekDomainException>()
            .WithMessage("*BRG_NO_HNA*Obat Tanpa HNA*");
    }

    [Fact]
    public async Task CreateDirect_succeeds_when_price_unavailable_but_custom_harga_provided()
    {
        var reg = SeedReg("REG012", "00000", isRanap: false);
        _pricingPort.UnavailablePriceBrgIds.Add("BRG_NO_HNA");
        var sut = new PenjualanCreateDirectHandler(_penjualanRepo, _regRepo, _pricingPort, _billingChargePort, _auth);

        var items = new List<PenjualanDirectItemInput>
        {
            new("BRG_NO_HNA", "Obat Tanpa HNA", "TAB", "Tablet", 1m, CustomHargaSatuan: 5000m)
        };

        var cmd = new PenjualanCreateDirectCmd(
            UserId: "USER01",
            RegId: "REG012",
            DokterId: "DOK001",
            LayananId: "FAR01",
            Items: items);

        var penjualanId = await sut.Handle(cmd, default);
        penjualanId.Should().StartWith("DU");

        var stored = _penjualanRepo.LoadEntity(new PenjualanKey(penjualanId)).Value;
        stored.Items.Should().ContainSingle();
        stored.Items[0].HargaSatuan.Should().Be(5000m);
    }

    [Fact]
    public async Task CreateDirect_with_mixed_single_and_racik_creates_parent_and_components_atomically()
    {
        // Arrange
        SeedReg("REG013", "00000", isRanap: false);
        _pricingPort.DefaultBiaya_R = 3500m;
        var sut = new PenjualanCreateDirectHandler(_penjualanRepo, _regRepo, _pricingPort, _billingChargePort, _auth);

        var items = new List<PenjualanDirectItemInput>
        {
            new("BRG01", "Paracetamol 500mg", "TAB", "Tablet", 10m),
            new(
                BrgId: "",
                BrgName: "Puyer Batuk Anak",
                SatuanId: "BKS",
                SatuanName: "Bungkus",
                Qty: 10m,
                Etiket: "3 x 1 bks",
                IsRacik: true,
                RacikComponents:
                [
                    new PenjualanDirectRacikComponentInput("BRG02", "Ambroxol 30mg", "TAB", "Tablet", 5m, EtiketCatatan: "1/2 tab"),
                    new PenjualanDirectRacikComponentInput("BRG03", "CTM 4mg", "TAB", "Tablet", 2.5m)
                ])
        };

        var cmd = new PenjualanCreateDirectCmd(
            UserId: "USER01",
            RegId: "REG013",
            DokterId: "DOK001",
            LayananId: "FAR01",
            Items: items);

        // Act
        var penjualanId = await sut.Handle(cmd, default);

        // Assert
        var stored = _penjualanRepo.LoadEntity(new PenjualanKey(penjualanId)).Value;
        stored.Items.Should().HaveCount(4);

        var single = stored.Items[0];
        single.NoUrut.Should().Be(1);
        single.BrgId.Should().Be("BRG01");
        single.IsRacik.Should().BeFalse();
        single.IsKomponen.Should().BeFalse();
        single.Fee.Should().Be(0m);

        var parent = stored.Items[1];
        parent.NoUrut.Should().Be(2);
        parent.PenjualanItemId.Should().Be($"{penjualanId}002");
        parent.BrgId.Should().Be("RACIK");
        parent.BrgName.Should().Be("Puyer Batuk Anak");
        parent.SatuanId.Should().Be("BKS");
        parent.Qty.Should().Be(10m);
        parent.HargaSatuan.Should().Be(0m);
        parent.Diskon.Should().Be(0m);
        parent.Biaya.Should().Be(3500m);
        parent.Fee.Should().Be(0m);
        parent.IsRacik.Should().BeTrue();
        parent.IsKomponen.Should().BeFalse();
        parent.RacikId.Should().BeEmpty();

        var comp1 = stored.Items[2];
        comp1.NoUrut.Should().Be(3);
        comp1.PenjualanItemId.Should().Be($"{penjualanId}003");
        comp1.BrgId.Should().Be("BRG02");
        comp1.Qty.Should().Be(5m);
        comp1.Fee.Should().Be(0m);
        comp1.IsRacik.Should().BeFalse();
        comp1.IsKomponen.Should().BeTrue();
        comp1.RacikId.Should().Be(parent.PenjualanItemId);
        comp1.EtiketCatatan.Should().Be("1/2 tab");

        var comp2 = stored.Items[3];
        comp2.NoUrut.Should().Be(4);
        comp2.PenjualanItemId.Should().Be($"{penjualanId}004");
        comp2.BrgId.Should().Be("BRG03");
        comp2.Qty.Should().Be(2.5m);
        comp2.Fee.Should().Be(0m);
        comp2.IsRacik.Should().BeFalse();
        comp2.IsKomponen.Should().BeTrue();
        comp2.RacikId.Should().Be(parent.PenjualanItemId);

        _pricingPort.CapturedRequests.Select(r => r.BrgId)
            .Should().BeEquivalentTo(new[] { "BRG01", "BRG02", "BRG03" });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreateDirect_throws_when_racik_has_no_components(bool useEmptyList)
    {
        // Arrange
        SeedReg("REG014", "00000", isRanap: false);
        var sut = new PenjualanCreateDirectHandler(_penjualanRepo, _regRepo, _pricingPort, _billingChargePort, _auth);

        var items = new List<PenjualanDirectItemInput>
        {
            new(
                BrgId: "",
                BrgName: "Puyer Kosong",
                SatuanId: "BKS",
                SatuanName: "Bungkus",
                Qty: 10m,
                IsRacik: true,
                RacikComponents: useEmptyList ? Array.Empty<PenjualanDirectRacikComponentInput>() : null)
        };

        var cmd = new PenjualanCreateDirectCmd(
            UserId: "USER01",
            RegId: "REG014",
            DokterId: "DOK001",
            LayananId: "FAR01",
            Items: items);

        // Act & Assert
        var act = () => sut.Handle(cmd, default);
        await act.Should().ThrowAsync<ApotekDomainException>()
            .WithMessage("*wajib memiliki minimal satu komponen bahan*");
    }

    #endregion

    #region 3. PenjualanCreateWalkInCmd Tests

    [Fact]
    public async Task CreateWalkIn_without_registration_sets_00000_and_belibebas()
    {
        // Arrange
        var sut = new PenjualanCreateWalkInHandler(_penjualanRepo, _pricingPort, _auth);

        var items = new List<PenjualanWalkInItemInput>
        {
            new("BRG01", "Minyak Kayu Putih 60ml", "BTL", "Botol", 1m),
            new("BRG02", "Plester Cepat", "PCS", "Pcs", 5m)
        };

        var cmd = new PenjualanCreateWalkInCmd(
            UserId: "KASIR01",
            PembeliName: "Ny. Siska Handayani",
            LayananId: "APT_OTC",
            Items: items,
            PembeliAlamat: "Jl. Veteran No. 45",
            PembeliKota: "Pekalongan");

        // Act
        var penjualanId = await sut.Handle(cmd, default);

        // Assert
        penjualanId.Should().StartWith("DU");
        var stored = _penjualanRepo.LoadEntity(new PenjualanKey(penjualanId)).Value;
        stored.JenisPenjualan.Should().Be(JenisPenjualanEnum.WalkInOTC);
        stored.RegId.Should().BeEmpty();
        stored.ResepId.Should().BeEmpty();
        stored.PasienName.Should().Be("Ny. Siska Handayani");
        stored.PasienAlamat.Should().Be("Jl. Veteran No. 45");
        stored.PasienKota.Should().Be("Pekalongan");
        stored.TipeJaminanId.Should().Be("00000");
        stored.Items.Should().HaveCount(2);
        stored.Items.All(x => x.IsBeliBebas).Should().BeTrue();
    }

    [Fact]
    public async Task CreateWalkIn_WithAntrianContext_CreatesMapping_TransitionsToPenyiapan_AndPublishesSignalR()
    {
        // Arrange
        var entry = ApotekQueueEntryModel.Create("ANT_Q03", 3, "SP01", "B");
        entry.ApotekPhase.Should().Be(ApotekPhaseEnum.TAKEN);
        _queueEntryRepo.Setup(x => x.Get("ANT_Q03", 3)).Returns(MayBe.From(entry));

        var sp = PharmacyServicePointModel.Create("SP01", "DEP01", "Umum", "B", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        _servicePointRepo.Setup(x => x.Get("SP01")).Returns(MayBe.From(sp));

        var sut = new PenjualanCreateWalkInHandler(
            _penjualanRepo, _pricingPort, _auth,
            mappingRepo: _mappingRepo,
            queueEntryRepo: _queueEntryRepo.Object,
            publisher: _publisher.Object,
            trackerPort: _trackerPort.Object,
            servicePointRepo: _servicePointRepo.Object);

        var items = new List<PenjualanWalkInItemInput>
        {
            new("BRG01", "Minyak Kayu Putih 60ml", "BTL", "Botol", 1m)
        };

        var cmd = new PenjualanCreateWalkInCmd(
            UserId: "KASIR01",
            PembeliName: "Ny. Siska Handayani",
            LayananId: "APT_OTC",
            Items: items,
            AntrianId: "ANT_Q03",
            NoUrut: 3);

        // Act
        var penjualanId = await sut.Handle(cmd, default);

        // Assert
        penjualanId.Should().StartWith("DU");
        var mapping = _mappingRepo.GetByDemand(QueueDemandKindEnum.JualBebas, penjualanId);
        mapping.HasValue.Should().BeTrue();
        mapping.Value.PasienHadir.Should().BeTrue();
        mapping.Value.AntrianId.Should().Be("ANT_Q03");
        mapping.Value.NoUrut.Should().Be(3);

        entry.ApotekPhase.Should().Be(ApotekPhaseEnum.PENYIAPAN);

        _trackerPort.Verify(x => x.ServeOnce("ANT_Q03", 3, "-", penjualanId, It.IsAny<DateTime>()), Times.Once);
        _queueEntryRepo.Verify(x => x.SaveChanges(entry), Times.Once);
        _publisher.Verify(x => x.PublishWorklistRefresh("DEP01", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateWalkIn_with_nested_RacikComponents_expands_parent_and_child_rows()
    {
        // Arrange
        var sut = new PenjualanCreateWalkInHandler(_penjualanRepo, _pricingPort, _auth);

        var items = new List<PenjualanWalkInItemInput>
        {
            new(
                BrgId: "RACIK",
                BrgName: "Puyer Flu Anak",
                SatuanId: "BKS",
                SatuanName: "Bungkus",
                Qty: 10m,
                IsRacik: true,
                RacikComponents:
                [
                    new PenjualanDirectRacikComponentInput("BRG01", "Paracetamol", "TAB", "Tablet", 5m),
                    new PenjualanDirectRacikComponentInput("BRG02", "CTM", "TAB", "Tablet", 2m)
                ])
        };

        var cmd = new PenjualanCreateWalkInCmd(
            UserId: "KASIR01",
            PembeliName: "Tn. Andi",
            LayananId: "APT_OTC",
            Items: items);

        // Act
        var penjualanId = await sut.Handle(cmd, default);

        // Assert
        var stored = _penjualanRepo.LoadEntity(new PenjualanKey(penjualanId)).Value;
        stored.JenisPenjualan.Should().Be(JenisPenjualanEnum.WalkInOTC);
        stored.TipeJaminanId.Should().Be("00000");
        stored.Items.Should().HaveCount(3);
        stored.Items.All(x => x.IsBeliBebas).Should().BeTrue();

        var parent = stored.Items[0];
        parent.IsRacik.Should().BeTrue();
        parent.IsKomponen.Should().BeFalse();
        parent.Biaya.Should().Be(3000m);
        parent.Fee.Should().Be(0m);

        var child1 = stored.Items[1];
        child1.IsKomponen.Should().BeTrue();
        child1.RacikId.Should().Be(parent.PenjualanItemId);
        child1.BrgId.Should().Be("BRG01");

        var child2 = stored.Items[2];
        child2.IsKomponen.Should().BeTrue();
        child2.RacikId.Should().Be(parent.PenjualanItemId);
        child2.BrgId.Should().Be("BRG02");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreateWalkIn_throws_when_racik_has_no_components(bool useEmptyList)
    {
        // Arrange
        var sut = new PenjualanCreateWalkInHandler(_penjualanRepo, _pricingPort, _auth);

        var items = new List<PenjualanWalkInItemInput>
        {
            new(
                BrgId: "",
                BrgName: "Puyer Kosong",
                SatuanId: "BKS",
                SatuanName: "Bungkus",
                Qty: 10m,
                IsRacik: true,
                RacikComponents: useEmptyList ? Array.Empty<PenjualanDirectRacikComponentInput>() : null)
        };

        var cmd = new PenjualanCreateWalkInCmd(
            UserId: "KASIR01",
            PembeliName: "Tn. Andi",
            LayananId: "APT_OTC",
            Items: items);

        // Act & Assert
        var act = () => sut.Handle(cmd, default);
        await act.Should().ThrowAsync<ApotekDomainException>()
            .WithMessage("*wajib memiliki minimal satu komponen bahan*");
    }

    [Fact]
    public async Task CreateFromTelaah_throws_when_racik_has_no_components()
    {
        // Arrange
        var reg = SeedReg("REG_RCK_EMPTY", "00000", isRanap: false);
        var brg = BrgObatType.Default with { BrgId = "RACIK", BrgName = "Puyer Kosong" };
        var etiket = EtiketType.Default with { Signa = "3x1", Instruction = "Sesudah makan", Note = "" };
        var emptyRacikObat = ResepObatType.CreateRacik(1, brg, SatuanType.Default, 10m, 0, etiket);
        var resep = new ResepModel(
            "RSP_RCK_EMPTY",
            reg.ToReff(),
            BodyMetricType.Default(),
            new DokterReff(reg.Dokter.PpaId, reg.Dokter.PpaName),
            new LayananReff(reg.Layanan.LayananId, reg.Layanan.LayananName),
            UrgenitasType.Default,
            TipeBrgType.Default.ToReff(),
            0,
            "Resep Racik Kosong",
            AuditTrailType.Default,
            [emptyRacikObat]);
        _resepRepo.SaveChanges(resep);

        SeedTelaah("RSP_RCK_EMPTY", "REG_RCK_EMPTY", TelaahStatusEnum.Approved,
            ("RACIK", "Puyer Kosong", 10m, TelaahDispositionEnum.AcceptedAsPrescribed));

        var sut = new PenjualanCreateFromTelaahHandler(
            _penjualanRepo, _telaahRepo, _resepRepo, _regRepo, _pricingPort, _billingChargePort, _auth, _fornasCheckPort);

        var cmd = new PenjualanCreateFromTelaahCmd("USER01", "RSP_RCK_EMPTY");

        // Act & Assert
        var act = () => sut.Handle(cmd, default);
        await act.Should().ThrowAsync<ApotekDomainException>()
            .WithMessage("*wajib memiliki minimal satu komponen bahan*");
    }

    #endregion

    #region 4. PenjualanVoidCmd Tests

    [Fact]
    public async Task Void_soft_voids_header_and_details_and_cancels_billing_charge()
    {
        // Arrange
        var reg = SeedReg("REG010", "00000", isRanap: true);
        var resep = SeedResep("RSP010", reg, ("BRG01", "Obat Ranap", 1m));
        SeedTelaah("RSP010", reg.RegId, TelaahStatusEnum.Approved,
            ("BRG01", "Obat Ranap", 1m, TelaahDispositionEnum.AcceptedAsPrescribed));

        var createHandler = new PenjualanCreateFromTelaahHandler(
            _penjualanRepo, _telaahRepo, _resepRepo, _regRepo, _pricingPort, _billingChargePort, _auth, _fornasCheckPort);
        var created = await createHandler.Handle(new PenjualanCreateFromTelaahCmd("USER01", "RSP010"), default);
        var penjualanId = created[0];

        var sut = new PenjualanVoidHandler(_penjualanRepo, _permissionPort, _billingChargePort, _auth);
        var voidCmd = new PenjualanVoidCmd("USER01", penjualanId, "Salah entri resep dokter");

        // Act
        await sut.Handle(voidCmd, default);

        // Assert
        var stored = _penjualanRepo.LoadEntity(new PenjualanKey(penjualanId)).Value;
        stored.IsVoid.Should().BeTrue();
        stored.Status.Should().Be(PenjualanStatusEnum.Cancelled);
        stored.VoidReason.Should().Be("Salah entri resep dokter");
        stored.PetugasVoid.Should().Be("USER01");
        stored.Items.All(x => x.IsVoid).Should().BeTrue();

        _billingChargePort.CancelledCharges.Should().HaveCount(1);
        _billingChargePort.CancelledCharges[0].ChargeId.Should().Be(stored.TrsChargeId);
    }

    [Fact]
    public async Task Void_rejected_when_tata_rekening_denies_permission()
    {
        // Arrange
        var reg = SeedReg("REG011", "00000", isRanap: false);
        var resep = SeedResep("RSP011", reg, ("BRG01", "Obat Rajal", 1m));
        SeedTelaah("RSP011", reg.RegId, TelaahStatusEnum.Approved,
            ("BRG01", "Obat Rajal", 1m, TelaahDispositionEnum.AcceptedAsPrescribed));

        var createHandler = new PenjualanCreateFromTelaahHandler(
            _penjualanRepo, _telaahRepo, _resepRepo, _regRepo, _pricingPort, _billingChargePort, _auth, _fornasCheckPort);
        var created = await createHandler.Handle(new PenjualanCreateFromTelaahCmd("USER01", "RSP011"), default);
        var penjualanId = created[0];

        _permissionPort.AllowVoidResult = false; // Denied by ADR-APT-003

        var sut = new PenjualanVoidHandler(_penjualanRepo, _permissionPort, _billingChargePort, _auth);
        var voidCmd = new PenjualanVoidCmd("USER01", penjualanId, "Batal");

        // Act & Assert
        var act = () => sut.Handle(voidCmd, default);
        await act.Should().ThrowAsync<ApotekDomainException>()
            .WithMessage("*ADR-APT-003*");
    }

    #endregion

    #region 5. PenjualanUpdateHandoverInfoCmd Tests

    [Fact]
    public async Task UpdateHandoverInfo_updates_handover_and_mutation_reference()
    {
        // Arrange
        var reg = SeedReg("REG012", "00000", isRanap: false);
        var resep = SeedResep("RSP012", reg, ("BRG01", "Obat Serah", 1m));
        SeedTelaah("RSP012", reg.RegId, TelaahStatusEnum.Approved,
            ("BRG01", "Obat Serah", 1m, TelaahDispositionEnum.AcceptedAsPrescribed));

        var createHandler = new PenjualanCreateFromTelaahHandler(
            _penjualanRepo, _telaahRepo, _resepRepo, _regRepo, _pricingPort, _billingChargePort, _auth, _fornasCheckPort);
        var created = await createHandler.Handle(new PenjualanCreateFromTelaahCmd("USER01", "RSP012"), default);
        var penjualanId = created[0];

        var sut = new PenjualanUpdateHandoverInfoHandler(_penjualanRepo, _auth);
        var handoverDate = new DateTime(2026, 10, 18, 14, 30, 0);

        var cmd = new PenjualanUpdateHandoverInfoCmd(
            UserId: "USER01",
            PenjualanId: penjualanId,
            TglSerah: handoverDate,
            JamSerah: "14:30:00",
            PetugasSerah: "APT_SERAH_01",
            TrsMutasiId: "DI202610180001");

        // Act
        await sut.Handle(cmd, default);

        // Assert
        var stored = _penjualanRepo.LoadEntity(new PenjualanKey(penjualanId)).Value;
        stored.TglSerah.Should().Be(handoverDate);
        stored.JamSerah.Should().Be("14:30:00");
        stored.PetugasSerah.Should().Be("APT_SERAH_01");
        stored.TrsMutasiId.Should().Be("DI202610180001");
    }

    [Fact]
    public async Task Update_preserves_snapshot_price_for_existing_items_looks_up_new_items_and_syncs_billing()
    {
        var reg = SeedReg("REG020", "00000", isRanap: true);
        _pricingPort.CustomPrices["BRG_NEW"] = new TrkTarifItemPricingResult(
            BrgId: "BRG_NEW",
            TipeHargaId: "00000",
            HargaSatuan: 4000m,
            DiskonPersen: 0m,
            BiayaPerObat_r: 500m,
            BiayaPerResep_R: 1000m,
            HnaApplied: 3000m,
            MarginPersenApplied: 25m,
            IsFixedPriceApplied: false,
            IsHetCapped: false,
            HetNominal: 0m);

        var createHandler = new PenjualanCreateDirectHandler(
            _penjualanRepo, _regRepo, _pricingPort, _billingChargePort, _auth);

        var penjualanId = await createHandler.Handle(new PenjualanCreateDirectCmd(
            UserId: "USER01",
            RegId: reg.RegId,
            DokterId: "DOK01",
            LayananId: "APT01",
            Items: new[]
            {
                new PenjualanDirectItemInput("BRG_OLD", "Obat Lama", "TAB", "Tablet", 2, CustomHargaSatuan: 9000m, CustomBiaya: 200m)
            }), default);

        var sut = new PenjualanUpdateHandler(
            _penjualanRepo, _permissionPort, _pricingPort, _billingChargePort, _auth, _regRepo);

        var cmd = new PenjualanUpdateCmd(
            UserId: "USER02",
            PenjualanId: penjualanId,
            DokterId: "DOK02",
            Items: new[]
            {
                // Existing item: snapshot price 9000 preserved even if tariff changed
                new PenjualanDirectItemInput("BRG_OLD", "Obat Lama", "TAB", "Tablet", 3, CustomHargaSatuan: 9000m, CustomBiaya: 200m),
                // New item: CustomHargaSatuan null => resolved via ITrkTarifPricingPort (4000 + 500 biaya)
                new PenjualanDirectItemInput("BRG_NEW", "Obat Baru", "TAB", "Tablet", 2)
            },
            DiskonLain: 500m,
            BiayaLain: 1000m);

        var result = await sut.Handle(cmd, default);

        result.DokterId.Should().Be("DOK02");
        result.Items.Should().HaveCount(2);
        result.Items[0].HargaSatuan.Should().Be(9000m);
        result.Items[0].Qty.Should().Be(3);
        result.Items[1].HargaSatuan.Should().Be(4000m);
        result.Items[1].Biaya.Should().Be(500m);
        // Item1: 27000 + 200 = 27200; Item2: 8000 + 500 = 8500; SubTotal = 35700; GrandTotal = 35700 - 500 + 1000 = 36200
        result.GrandTotal.Should().Be(36200m);

        _billingChargePort.UpdatedCharges.Should().ContainSingle();
        _billingChargePort.UpdatedCharges[0].Request.Total.Should().Be(36200m);
    }

    [Fact]
    public async Task Update_rejects_when_tata_rekening_blocks_modification()
    {
        var reg = SeedReg("REG021", "00000", isRanap: true);
        var createHandler = new PenjualanCreateDirectHandler(
            _penjualanRepo, _regRepo, _pricingPort, _billingChargePort, _auth);
        var penjualanId = await createHandler.Handle(new PenjualanCreateDirectCmd(
            UserId: "USER01",
            RegId: reg.RegId,
            DokterId: "DOK01",
            LayananId: "APT01",
            Items: new[]
            {
                new PenjualanDirectItemInput("BRG01", "Obat", "TAB", "Tablet", 1, CustomHargaSatuan: 5000m)
            }), default);

        _permissionPort.AllowModificationResult = false;
        var sut = new PenjualanUpdateHandler(
            _penjualanRepo, _permissionPort, _pricingPort, _billingChargePort, _auth, _regRepo);

        var act = () => sut.Handle(new PenjualanUpdateCmd(
            UserId: "USER01",
            PenjualanId: penjualanId,
            Items: new[]
            {
                new PenjualanDirectItemInput("BRG01", "Obat", "TAB", "Tablet", 2, CustomHargaSatuan: 5000m)
            }), default);

        await act.Should().ThrowAsync<ApotekDomainException>()
            .WithMessage("*Tata Rekening*");
    }

    [Fact]
    public async Task Void_rejected_when_registrasi_sudah_keluar_leaves_repo_and_billing_untouched()
    {
        var reg = SeedReg("REG030", "00000", isRanap: true);
        var createHandler = new PenjualanCreateDirectHandler(
            _penjualanRepo, _regRepo, _pricingPort, _billingChargePort, _auth);
        var penjualanId = await createHandler.Handle(new PenjualanCreateDirectCmd(
            UserId: "USER01",
            RegId: reg.RegId,
            DokterId: "DOK01",
            LayananId: "APT01",
            Items: new[]
            {
                new PenjualanDirectItemInput("BRG01", "Obat", "TAB", "Tablet", 1, CustomHargaSatuan: 5000m)
            }), default);

        var regStatusPort = new FakeRegistrasiStatusPort();
        regStatusPort.ClosedRegIds.Add(reg.RegId);
        var sut = new PenjualanVoidHandler(_penjualanRepo, _permissionPort, _billingChargePort, _auth, regStatusPort);

        var act = () => sut.Handle(new PenjualanVoidCmd("USER01", penjualanId, "Batal"), default);
        await act.Should().ThrowAsync<ApotekDomainException>()
            .WithMessage("*REG030*sudah keluar*");

        _penjualanRepo.LoadEntity(new PenjualanKey(penjualanId)).Value.IsVoid.Should().BeFalse();
        _billingChargePort.CancelledCharges.Should().BeEmpty();
    }

    [Fact]
    public async Task Void_exempts_WalkInOTC_even_when_registrasi_port_defaults_true()
    {
        var createHandler = new PenjualanCreateWalkInHandler(
            _penjualanRepo, _pricingPort, _auth);
        var penjualanId = await createHandler.Handle(new PenjualanCreateWalkInCmd(
            UserId: "USER01",
            PembeliName: "Pembeli OTC",
            PembeliAlamat: "Alamat",
            LayananId: "APT01",
            Items: new[]
            {
                new PenjualanWalkInItemInput("BRG01", "Obat OTC", "TAB", "Tablet", 1, CustomHargaSatuan: 5000m)
            }), default);

        var regStatusPort = new FakeRegistrasiStatusPort { DefaultIsRegKeluar = true };
        var sut = new PenjualanVoidHandler(_penjualanRepo, _permissionPort, _billingChargePort, _auth, regStatusPort);

        await sut.Handle(new PenjualanVoidCmd("USER01", penjualanId, "Batal OTC"), default);
        _penjualanRepo.LoadEntity(new PenjualanKey(penjualanId)).Value.IsVoid.Should().BeTrue();
    }

    [Fact]
    public async Task Void_rejected_when_obat_sudah_diserahkan_leaves_repo_and_billing_untouched()
    {
        var reg = SeedReg("REG032", "00000", isRanap: true);
        var createHandler = new PenjualanCreateDirectHandler(
            _penjualanRepo, _regRepo, _pricingPort, _billingChargePort, _auth);
        var penjualanId = await createHandler.Handle(new PenjualanCreateDirectCmd(
            UserId: "USER01",
            RegId: reg.RegId,
            DokterId: "DOK01",
            LayananId: "APT01",
            Items: new[]
            {
                new PenjualanDirectItemInput("BRG01", "Obat", "TAB", "Tablet", 1, CustomHargaSatuan: 5000m)
            }), default);

        var handoverHandler = new PenjualanUpdateHandoverInfoHandler(_penjualanRepo, _auth);
        await handoverHandler.Handle(new PenjualanUpdateHandoverInfoCmd(
            "USER01", penjualanId, new DateTime(2026, 12, 15), "10:30:00", "FARMASI1", "DI2730001A"), default);

        var sut = new PenjualanVoidHandler(_penjualanRepo, _permissionPort, _billingChargePort, _auth);

        var act = () => sut.Handle(new PenjualanVoidCmd("USER01", penjualanId, "Batal"), default);
        await act.Should().ThrowAsync<ApotekDomainException>()
            .WithMessage("*sudah diserahkan ke pasien*");

        _penjualanRepo.LoadEntity(new PenjualanKey(penjualanId)).Value.IsVoid.Should().BeFalse();
        _billingChargePort.CancelledCharges.Should().BeEmpty();
    }

    [Fact]
    public async Task Update_rejected_when_registrasi_sudah_keluar_leaves_repo_and_billing_untouched()
    {
        var reg = SeedReg("REG031", "00000", isRanap: true);
        var createHandler = new PenjualanCreateDirectHandler(
            _penjualanRepo, _regRepo, _pricingPort, _billingChargePort, _auth);
        var penjualanId = await createHandler.Handle(new PenjualanCreateDirectCmd(
            UserId: "USER01",
            RegId: reg.RegId,
            DokterId: "DOK01",
            LayananId: "APT01",
            Items: new[]
            {
                new PenjualanDirectItemInput("BRG01", "Obat", "TAB", "Tablet", 1, CustomHargaSatuan: 5000m)
            }), default);

        var regStatusPort = new FakeRegistrasiStatusPort();
        regStatusPort.ClosedRegIds.Add(reg.RegId);
        var sut = new PenjualanUpdateHandler(
            _penjualanRepo, _permissionPort, _pricingPort, _billingChargePort, _auth, _regRepo, null, regStatusPort);

        var act = () => sut.Handle(new PenjualanUpdateCmd(
            UserId: "USER01",
            PenjualanId: penjualanId,
            Items: new[]
            {
                new PenjualanDirectItemInput("BRG01", "Obat", "TAB", "Tablet", 3, CustomHargaSatuan: 5000m)
            }), default);

        await act.Should().ThrowAsync<ApotekDomainException>()
            .WithMessage("*REG031*sudah keluar*");

        _penjualanRepo.LoadEntity(new PenjualanKey(penjualanId)).Value.Items.Single().Qty.Should().Be(1);
        _billingChargePort.UpdatedCharges.Should().BeEmpty();
    }

    [Fact]
    public async Task Update_exempts_WalkInOTC_even_when_registrasi_port_defaults_true()
    {
        var createHandler = new PenjualanCreateWalkInHandler(
            _penjualanRepo, _pricingPort, _auth);
        var penjualanId = await createHandler.Handle(new PenjualanCreateWalkInCmd(
            UserId: "USER01",
            PembeliName: "Pembeli OTC",
            PembeliAlamat: "Alamat",
            LayananId: "APT01",
            Items: new[]
            {
                new PenjualanWalkInItemInput("BRG01", "Obat OTC", "TAB", "Tablet", 1, CustomHargaSatuan: 5000m)
            }), default);

        var regStatusPort = new FakeRegistrasiStatusPort { DefaultIsRegKeluar = true };
        var sut = new PenjualanUpdateHandler(
            _penjualanRepo, _permissionPort, _pricingPort, _billingChargePort, _auth, _regRepo, null, regStatusPort);

        var res = await sut.Handle(new PenjualanUpdateCmd(
            UserId: "USER01",
            PenjualanId: penjualanId,
            Items: new[]
            {
                new PenjualanDirectItemInput("BRG01", "Obat OTC", "TAB", "Tablet", 2, CustomHargaSatuan: 5000m)
            }), default);

        res.Items.Single().Qty.Should().Be(2);
    }

    [Fact]
    public async Task CreateDirect_resolves_default_TaxProsen_and_routes_racikFee_to_Biaya()
    {
        _pricingPort.DefaultTaxPersen = 11m;
        _pricingPort.DefaultBiaya_R = 4000m;
        SeedReg("REG-TAX-01", tipeJaminanId: "00000");

        var sut = new PenjualanCreateDirectHandler(
            _penjualanRepo, _regRepo, _pricingPort, _billingChargePort, _auth);

        var cmd = new PenjualanCreateDirectCmd(
            UserId: "USER01",
            RegId: "REG-TAX-01",
            DokterId: "DOK01",
            LayananId: "APT01",
            Items: new[]
            {
                new PenjualanDirectItemInput(
                    "BRG01", "Paracetamol", "TAB", "Tablet", 2m,
                    CustomHargaSatuan: 10000m, CustomDiskon: 0m, CustomBiaya: 500m),
                new PenjualanDirectItemInput(
                    "RACIK", "Puyer Tax", "BKS", "Bungkus", 5m,
                    IsRacik: true,
                    RacikComponents: new[]
                    {
                        new PenjualanDirectRacikComponentInput(
                            "BRG02", "CTM", "TAB", "Tablet", 4m,
                            CustomHargaSatuan: 2500m, CustomDiskon: 0m, CustomBiaya: 300m)
                    })
            });

        var penjualanId = await sut.Handle(cmd, default);
        var stored = _penjualanRepo.LoadEntity(new PenjualanKey(penjualanId)).Value;

        // Item satuan: SubTotal = 20000, Biaya = 500, Tax = 11% of 20000 = 2200 (fb_biaya_tax = false)
        var single = stored.Items[0];
        single.TaxProsen.Should().Be(11m);
        single.TaxRupiah.Should().Be(2200m);
        single.Total.Should().Be(22700m);

        // Parent racik: Biaya = 4000, Fee = 0, TaxProsen = 0
        var parent = stored.Items[1];
        parent.IsRacik.Should().BeTrue();
        parent.Biaya.Should().Be(4000m);
        parent.Fee.Should().Be(0m);
        parent.TaxProsen.Should().Be(0m);
        parent.TaxRupiah.Should().Be(0m);

        // Component racik: SubTotal = 10000, Biaya = 300, Tax = 11% of 10000 = 1100
        var comp = stored.Items[2];
        comp.IsKomponen.Should().BeTrue();
        comp.TaxProsen.Should().Be(11m);
        comp.TaxRupiah.Should().Be(1100m);
        comp.Total.Should().Be(11400m);
    }

    [Fact]
    public async Task CreateWalkIn_resolves_default_TaxProsen_and_routes_racikFee_to_Biaya()
    {
        _pricingPort.DefaultTaxPersen = 11m;
        _pricingPort.DefaultBiaya_R = 3000m;

        var sut = new PenjualanCreateWalkInHandler(_penjualanRepo, _pricingPort, _auth);
        var cmd = new PenjualanCreateWalkInCmd(
            UserId: "USER01",
            PembeliName: "WalkIn Tax",
            PembeliAlamat: "Alamat",
            LayananId: "APT01",
            Items: new[]
            {
                new PenjualanWalkInItemInput(
                    "BRG01", "Obat A", "TAB", "Tablet", 1m,
                    CustomHargaSatuan: 10000m, CustomDiskon: 0m, CustomBiaya: 500m),
                new PenjualanWalkInItemInput(
                    "RACIK", "Racik WalkIn", "BKS", "Bungkus", 2m,
                    IsRacik: true,
                    RacikComponents: new[]
                    {
                        new PenjualanDirectRacikComponentInput(
                            "BRG02", "Obat B", "TAB", "Tablet", 2m,
                            CustomHargaSatuan: 5000m, CustomDiskon: 0m, CustomBiaya: 200m)
                    })
            });

        var penjualanId = await sut.Handle(cmd, default);
        var stored = _penjualanRepo.LoadEntity(new PenjualanKey(penjualanId)).Value;

        stored.Items[0].TaxProsen.Should().Be(11m);
        stored.Items[0].TaxRupiah.Should().Be(1100m);

        stored.Items[1].IsRacik.Should().BeTrue();
        stored.Items[1].Biaya.Should().Be(3000m);
        stored.Items[1].Fee.Should().Be(0m);
        stored.Items[1].TaxProsen.Should().Be(0m);

        stored.Items[2].IsKomponen.Should().BeTrue();
        stored.Items[2].TaxProsen.Should().Be(11m);
        stored.Items[2].TaxRupiah.Should().Be(1100m);
    }

    [Fact]
    public async Task Update_resolves_default_TaxProsen_and_routes_racikFee_to_Biaya()
    {
        _pricingPort.DefaultTaxPersen = 11m;
        _pricingPort.DefaultBiaya_R = 3500m;
        SeedReg("REG-UPD-TAX", tipeJaminanId: "00000");

        var createHandler = new PenjualanCreateDirectHandler(
            _penjualanRepo, _regRepo, _pricingPort, _billingChargePort, _auth);
        var penjualanId = await createHandler.Handle(new PenjualanCreateDirectCmd(
            UserId: "USER01",
            RegId: "REG-UPD-TAX",
            DokterId: "DOK01",
            LayananId: "APT01",
            Items: new[]
            {
                new PenjualanDirectItemInput("BRG01", "Obat Awal", "TAB", "Tablet", 1m, CustomHargaSatuan: 5000m)
            }), default);

        var sut = new PenjualanUpdateHandler(
            _penjualanRepo, _permissionPort, _pricingPort, _billingChargePort, _auth, _regRepo);
        var updated = await sut.Handle(new PenjualanUpdateCmd(
            UserId: "USER01",
            PenjualanId: penjualanId,
            Items: new[]
            {
                new PenjualanDirectItemInput(
                    "BRG01", "Obat Update", "TAB", "Tablet", 2m,
                    CustomHargaSatuan: 10000m, CustomDiskon: 0m, CustomBiaya: 500m),
                new PenjualanDirectItemInput(
                    "RACIK", "Racik Update", "BKS", "Bungkus", 3m,
                    IsRacik: true,
                    RacikComponents: new[]
                    {
                        new PenjualanDirectRacikComponentInput(
                            "BRG02", "Komp Update", "TAB", "Tablet", 2m,
                            CustomHargaSatuan: 5000m, CustomDiskon: 0m, CustomBiaya: 200m)
                    })
            }), default);

        updated.Items[0].TaxProsen.Should().Be(11m);
        updated.Items[0].TaxRupiah.Should().Be(2200m);

        updated.Items[1].IsRacik.Should().BeTrue();
        updated.Items[1].Biaya.Should().Be(3500m);
        updated.Items[1].Fee.Should().Be(0m);
        updated.Items[1].TaxProsen.Should().Be(0m);

        updated.Items[2].IsKomponen.Should().BeTrue();
        updated.Items[2].TaxProsen.Should().Be(11m);
        updated.Items[2].TaxRupiah.Should().Be(1100m);
    }

    [Theory]
    [InlineData(JenisRegEnum.RegJalan, 11, false)]
    [InlineData(JenisRegEnum.External, 11, false)]
    [InlineData(JenisRegEnum.Darurat, 11, false)]
    [InlineData(JenisRegEnum.RegInap, 0, true)]
    [InlineData(JenisRegEnum.ExternalInap, 0, true)]
    public async Task CreateFromTelaah_AcceptedItems_AppliesTaxRulesAndBpjsNilaiKlaim(
        JenisRegEnum jenisReg, decimal expectedTaxProsen, bool expectedIsRanap)
    {
        _pricingPort.DefaultTaxPersen = 11m;
        _pricingPort.DefaultHargaSatuan = 10000m;
        _pricingPort.DefaultBiaya_r = 500m;
        var reg = SeedReg("REG-TEL-TAX", tipeJaminanId: "JKN00", jenisReg: jenisReg);
        var resep = SeedResep("RSP-TEL-TAX", reg, ("BRG01", "Paracetamol", 2m));
        SeedTelaah("RSP-TEL-TAX", reg.RegId, TelaahStatusEnum.Approved,
            ("BRG01", "Paracetamol", 2m, TelaahDispositionEnum.AcceptedAsPrescribed));

        var sut = new PenjualanCreateFromTelaahHandler(
            _penjualanRepo, _telaahRepo, _resepRepo, _regRepo,
            _pricingPort, _billingChargePort, _auth, _fornasCheckPort);

        var ids = await sut.Handle(new PenjualanCreateFromTelaahCmd("USER01", "RSP-TEL-TAX"), default);

        ids.Should().ContainSingle();
        var stored = _penjualanRepo.Store[ids[0]];
        stored.Items[0].TaxProsen.Should().Be(expectedTaxProsen);
        stored.Items[0].NilaiKlaim.Should().Be(stored.Items[0].Total);
        _pricingPort.CapturedRequests.Should().OnlyContain(r => r.IsRanap == expectedIsRanap);
    }

    [Fact]
    public async Task CreateFromTelaah_CustomItems_AppliesTaxAndBpjsNilaiKlaim()
    {
        _pricingPort.DefaultTaxPersen = 11m;
        _pricingPort.DefaultHargaSatuan = 10000m;
        _pricingPort.DefaultBiaya_r = 0m;
        var reg = SeedReg("REG-TEL-CUST", tipeJaminanId: "JKN00", jenisReg: JenisRegEnum.RegJalan);
        SeedResep("RSP-TEL-CUST", reg, ("BRG01", "Paracetamol", 2m));
        SeedTelaah("RSP-TEL-CUST", reg.RegId, TelaahStatusEnum.Approved,
            ("BRG01", "Paracetamol", 2m, TelaahDispositionEnum.AcceptedAsPrescribed));

        var sut = new PenjualanCreateFromTelaahHandler(
            _penjualanRepo, _telaahRepo, _resepRepo, _regRepo,
            _pricingPort, _billingChargePort, _auth, _fornasCheckPort);

        var ids = await sut.Handle(new PenjualanCreateFromTelaahCmd(
            "USER01",
            "RSP-TEL-CUST",
            Items: new[]
            {
                new PenjualanDirectItemInput("BRG01", "Paracetamol", "TAB", "Tablet", 2m, CustomTaxProsen: 99m)
            }), default);

        var stored = _penjualanRepo.Store[ids[0]];
        stored.Items[0].TaxProsen.Should().Be(11m);
        stored.Items[0].TaxRupiah.Should().Be(2200m);
        stored.Items[0].NilaiKlaim.Should().Be(stored.Items[0].Total);
    }

    [Theory]
    [InlineData(JenisRegEnum.RegJalan, 11, false)]
    [InlineData(JenisRegEnum.External, 11, false)]
    [InlineData(JenisRegEnum.Darurat, 11, false)]
    [InlineData(JenisRegEnum.RegInap, 0, true)]
    [InlineData(JenisRegEnum.ExternalInap, 0, true)]
    public async Task CreateDirect_IgnoresStaleCustomTaxProsen_AndIncludesTaxInBpjsNilaiKlaim(
        JenisRegEnum jenisReg, decimal expectedTaxProsen, bool expectedIsRanap)
    {
        _pricingPort.DefaultTaxPersen = 11m;
        _pricingPort.DefaultHargaSatuan = 10000m;
        _pricingPort.DefaultBiaya_r = 0m;
        SeedReg("REG-DIR-TAX", tipeJaminanId: "JKN00", jenisReg: jenisReg);

        var sut = new PenjualanCreateDirectHandler(
            _penjualanRepo, _regRepo, _pricingPort, _billingChargePort, _auth);

        var penjualanId = await sut.Handle(new PenjualanCreateDirectCmd(
            UserId: "USER01",
            RegId: "REG-DIR-TAX",
            DokterId: "DOK01",
            LayananId: "APT01",
            Items: new[]
            {
                new PenjualanDirectItemInput("BRG01", "Paracetamol", "TAB", "Tablet", 2m, CustomTaxProsen: 99m),
                new PenjualanDirectItemInput(
                    "RACIK", "Puyer", "BKS", "Bungkus", 1m,
                    IsRacik: true,
                    RacikComponents: new[]
                    {
                        new PenjualanDirectRacikComponentInput("BRG02", "Komp", "TAB", "Tablet", 1m, CustomTaxProsen: 88m)
                    })
            }), default);

        var stored = _penjualanRepo.Store[penjualanId];
        stored.Items[0].TaxProsen.Should().Be(expectedTaxProsen);
        stored.Items[0].NilaiKlaim.Should().Be(stored.Items[0].Total);
        stored.Items[1].TaxProsen.Should().Be(0m);
        stored.Items[2].TaxProsen.Should().Be(expectedTaxProsen);
        stored.Items[2].NilaiKlaim.Should().Be(stored.Items[2].Total);
        _pricingPort.CapturedRequests.Should().OnlyContain(r => r.IsRanap == expectedIsRanap);
    }

    [Fact]
    public async Task CreateWalkIn_IgnoresStaleCustomTaxProsen_ForSingleAndRacik()
    {
        _pricingPort.DefaultTaxPersen = 11m;
        _pricingPort.DefaultHargaSatuan = 10000m;
        var sut = new PenjualanCreateWalkInHandler(_penjualanRepo, _pricingPort, _auth);

        var penjualanId = await sut.Handle(new PenjualanCreateWalkInCmd(
            UserId: "USER01",
            PembeliName: "Walk In",
            PembeliAlamat: "Jl Test",
            LayananId: "APT01",
            Items: new[]
            {
                new PenjualanWalkInItemInput("BRG01", "Obat", "TAB", "Tablet", 1m, CustomTaxProsen: 0m),
                new PenjualanWalkInItemInput(
                    "RACIK", "Puyer", "BKS", "Bungkus", 1m,
                    IsRacik: true,
                    RacikComponents: new[]
                    {
                        new PenjualanDirectRacikComponentInput("BRG02", "Komp", "TAB", "Tablet", 1m, CustomTaxProsen: 5m)
                    })
            }), default);

        var stored = _penjualanRepo.Store[penjualanId];
        stored.Items[0].TaxProsen.Should().Be(11m);
        stored.Items[1].TaxProsen.Should().Be(0m);
        stored.Items[2].TaxProsen.Should().Be(11m);
    }

    [Fact]
    public async Task Update_PreservesSnapshotTaxAndPrice_WhileNewItemsUseActivePolicy()
    {
        _pricingPort.DefaultTaxPersen = 11m;
        _pricingPort.DefaultHargaSatuan = 12000m;
        SeedReg("REG-UPD-SNAP", tipeJaminanId: "00000", jenisReg: JenisRegEnum.RegJalan);

        var createHandler = new PenjualanCreateDirectHandler(
            _penjualanRepo, _regRepo, _pricingPort, _billingChargePort, _auth);
        var penjualanId = await createHandler.Handle(new PenjualanCreateDirectCmd(
            UserId: "USER01",
            RegId: "REG-UPD-SNAP",
            DokterId: "DOK01",
            LayananId: "APT01",
            Items: new[]
            {
                new PenjualanDirectItemInput("BRG01", "Obat Snapshot", "TAB", "Tablet", 1m, CustomHargaSatuan: 5000m)
            }), default);

        var sut = new PenjualanUpdateHandler(
            _penjualanRepo, _permissionPort, _pricingPort, _billingChargePort, _auth, _regRepo);
        var updated = await sut.Handle(new PenjualanUpdateCmd(
            UserId: "USER01",
            PenjualanId: penjualanId,
            Items: new[]
            {
                new PenjualanDirectItemInput(
                    "BRG01", "Obat Snapshot", "TAB", "Tablet", 1m,
                    CustomHargaSatuan: 5000m, CustomDiskon: 0m, CustomBiaya: 0m, CustomTaxProsen: 5m),
                new PenjualanDirectItemInput(
                    "BRG02", "Obat Baru", "TAB", "Tablet", 1m,
                    CustomHargaSatuan: null, CustomTaxProsen: 99m)
            }), default);

        updated.Items[0].HargaSatuan.Should().Be(5000m);
        updated.Items[0].TaxProsen.Should().Be(5m);
        updated.Items[1].HargaSatuan.Should().Be(12000m);
        updated.Items[1].TaxProsen.Should().Be(11m);
    }

    #endregion
}
