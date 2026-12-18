using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.ChargeContext.TarifFeature;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Application.LabContext.LabOrderFeature.UseCases;
using Bilreg.Domain.AdmisiContext.JaminanFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.AdmisiContext.RujukanFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.LabContext.LabOrderFeature;

public class LabOrderGetHandlerTest
{
    private const string OrderId = "LBO09A8QKSFR";
    private const string EmrOrderId = "EMR-20261015-001";
    private const string OrderNo = "LAB20261015001";
    private static readonly DateTime FixedNow = new(2026, 10, 15, 14, 0, 0);

    private readonly Mock<ILabOrderRepo> _repo = new();
    private readonly LabOrderGetHandler _sut;

    public LabOrderGetHandlerTest()
    {
        _sut = new LabOrderGetHandler(_repo.Object);
    }

    private static LabOrderModel CreateSampleOrder(
        LabOrderUrgencyEnum orderUrgency = LabOrderUrgencyEnum.Cito,
        LabOrderUrgencyEnum itemUrgency = LabOrderUrgencyEnum.Cito)
    {
        var snapshot = new PatientSnapshotType(
            "REG001", "MR001", "Budi Santoso", new DateTime(1985, 5, 20), "L", 41);

        var item = LabOrderItemModel.Create(
            testDefinitionId: "DEF-CKMB",
            labTestCode: "CKMB",
            labTestName: "Creatine Kinase-MB",
            tarifId: "TRF-CKMB",
            tarifCode: "CKMB01",
            tarifName: "Pemeriksaan CK-MB",
            tubeType: VacutainerTypeEnum.Edta,
            specimenType: "Serum",
            requiredTubeCount: 1,
            urgency: itemUrgency);

        var component = LabOrderTestSupport.SampleComponent(
            componentId: "CMP-CKMB-VAL",
            componentCode: "CKMB_VAL",
            componentName: "Kadar CK-MB",
            resultType: LabResultTypeEnum.Numeric,
            unit: "U/L",
            referenceRangeText: "< 25",
            sequenceNo: 1,
            isMandatory: true);

        var line = new LabOrderModel.ResolvedOrderLine(item, [component]);
        var audit = new AuditInfoType("DOKTER01", FixedNow);

        return LabOrderModel.CreateFromEmr(
            emrOrderId: EmrOrderId,
            snapshot: snapshot,
            lines: [line],
            orderNo: OrderNo,
            audit: audit,
            dokterPerujukId: "DOK001",
            dokterPerujukName: "dr. Andi, Sp.PK",
            layananPerujukId: "LAY001",
            layananPerujukName: "Instalasi Gawat Darurat",
            clinicalNote: "Nyeri dada akut tipikal 2 jam",
            urgency: orderUrgency);
    }

    [Fact]
    public async Task Handle_GivenEmptyOrderId_ThrowsArgumentException()
    {
        var act = async () => await _sut.Handle(new LabOrderGetQuery(""), CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Handle_GivenOrderNotFound_ThrowsKeyNotFoundException()
    {
        _repo.Setup(r => r.LoadEntity(It.Is<ILabOrderKey>(k => k.OrderId == OrderId)))
            .Returns(MayBe<LabOrderModel>.None);

        var act = async () => await _sut.Handle(new LabOrderGetQuery(OrderId), CancellationToken.None);
        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage($"*LabOrder '{OrderId}' not found*");
    }

    [Fact]
    public async Task Handle_GivenCitoOrder_ReturnsFullDetailWithClinicalContextAndUrgency()
    {
        // Arrange
        var order = CreateSampleOrder(LabOrderUrgencyEnum.Cito, LabOrderUrgencyEnum.Cito);
        _repo.Setup(r => r.LoadEntity(It.Is<ILabOrderKey>(k => k.OrderId == order.OrderId)))
            .Returns(MayBe.From(order));

        // Act
        var result = await _sut.Handle(new LabOrderGetQuery(order.OrderId), CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result.OrderId.Should().Be(order.OrderId);
        result.EmrOrderId.Should().Be(EmrOrderId);
        result.OrderNo.Should().Be(OrderNo);

        // Clinical context & urgency assertions on header
        result.DokterPerujukId.Should().Be("DOK001");
        result.DokterPerujukName.Should().Be("dr. Andi, Sp.PK");
        result.LayananPerujukId.Should().Be("LAY001");
        result.LayananPerujukName.Should().Be("Instalasi Gawat Darurat");
        result.ClinicalNote.Should().Be("Nyeri dada akut tipikal 2 jam");
        result.Urgency.Should().Be((int)LabOrderUrgencyEnum.Cito);
        result.IsCito.Should().BeTrue();

        // Item-level urgency & TarifPrice assertions
        result.Items.Should().HaveCount(1);
        var item = result.Items.First();
        item.TestDefinitionId.Should().Be("DEF-CKMB");
        item.LabTestName.Should().Be("Creatine Kinase-MB");
        item.Urgency.Should().Be((int)LabOrderUrgencyEnum.Cito);
        item.IsCito.Should().BeTrue();
        item.TarifPrice.Should().Be(0m);

        // Component assertions
        result.ItemComponents.Should().HaveCount(1);
        var component = result.ItemComponents.First();
        component.ComponentCode.Should().Be("CKMB_VAL");
        component.Unit.Should().Be("U/L");
    }

    [Fact]
    public async Task Handle_GivenRutinOrder_ReturnsRutinUrgencyAndIsCitoFalse()
    {
        // Arrange
        var order = CreateSampleOrder(LabOrderUrgencyEnum.Rutin, LabOrderUrgencyEnum.Rutin);
        _repo.Setup(r => r.LoadEntity(It.Is<ILabOrderKey>(k => k.OrderId == order.OrderId)))
            .Returns(MayBe.From(order));

        // Act
        var result = await _sut.Handle(new LabOrderGetQuery(order.OrderId), CancellationToken.None);

        // Assert
        result.Urgency.Should().Be((int)LabOrderUrgencyEnum.Rutin);
        result.IsCito.Should().BeFalse();

        var item = result.Items.Single();
        item.Urgency.Should().Be((int)LabOrderUrgencyEnum.Rutin);
        item.IsCito.Should().BeFalse();
        item.TarifPrice.Should().Be(0m);
    }

    [Fact]
    public async Task Handle_GivenNilaiTarifRepo_MapsTarifPriceToItem()
    {
        // Arrange
        var order = CreateSampleOrder();
        _repo.Setup(r => r.LoadEntity(It.Is<ILabOrderKey>(k => k.OrderId == order.OrderId)))
            .Returns(MayBe.From(order));

        var nilaiTarifRepoMock = new Mock<INilaiTarifRepo>();
        var sampleNilaiTarif = new NilaiTarifType(
            nilaiTarifId: "NT-001",
            tarifId: "TRF-CKMB",
            tarifName: "Pemeriksaan CK-MB",
            tipeTarif: TipeTarifType.Default.ToReff(),
            kelas: KelasType.Default.ToReff(),
            nilai: 185000m,
            listKomponen: []);

        nilaiTarifRepoMock
            .Setup(r => r.LoadEntity(It.Is<INilaiTarifCompositKey>(k => k.TarifId == "TRF-CKMB")))
            .Returns(MayBe.From(sampleNilaiTarif));

        var sutWithTarif = new LabOrderGetHandler(_repo.Object, nilaiTarifRepoMock.Object);

        // Act
        var result = await sutWithTarif.Handle(new LabOrderGetQuery(order.OrderId), CancellationToken.None);

        // Assert
        result.Items.Should().HaveCount(1);
        result.Items.First().TarifPrice.Should().Be(185000m);
    }

    [Fact]
    public async Task Handle_GivenNilaiTarifRepoAndRegRepo_ResolvesTarifPriceUsingPatientRegistration()
    {
        // Arrange
        var order = CreateSampleOrder();
        _repo.Setup(r => r.LoadEntity(It.Is<ILabOrderKey>(k => k.OrderId == order.OrderId)))
            .Returns(MayBe.From(order));

        var regRepoMock = new Mock<IRegRepo>();
        var regModel = new RegModel(
            "REG001",
            new DateOnly(2026, 10, 15),
            new AuditInfoType("USER01", FixedNow),
            AuditInfoType.Default,
            AuditInfoType.Default,
            AuditInfoType.Default,
            JenisRegEnum.RegJalan,
            new PasienReff("MR001", "Budi Santoso", new DateOnly(1985, 5, 20), "L"),
            new TipeJaminanReff("00000", "Umum"),
            PolisModel.Default.ToReff(),
            new KelasReff("I", "Kelas 1"),
            CaraMasukDkType.Default,
            RujukanType.Default.ToReff(),
            PpaType.Default.ToReff(),
            LayananType.Default.ToReff(),
            KarcisType.Default.ToReff(),
            new RegEligibilityType("-", "-", "-"),
            []);

        regRepoMock.Setup(r => r.LoadEntity(It.Is<IRegKey>(k => k.RegId == "REG001")))
            .Returns(MayBe.From(regModel));

        var nilaiTarifRepoMock = new Mock<INilaiTarifRepo>();
        var sampleNilaiTarif = new NilaiTarifType(
            nilaiTarifId: "NT-002",
            tarifId: "TRF-CKMB",
            tarifName: "Pemeriksaan CK-MB",
            tipeTarif: new TipeTarifReff("RJ", "Rawat Jalan"),
            kelas: new KelasReff("I", "Kelas 1"),
            nilai: 210000m,
            listKomponen: []);

        nilaiTarifRepoMock
            .Setup(r => r.LoadEntity(It.Is<INilaiTarifCompositKey>(k => k.TarifId == "TRF-CKMB" && k.KelasId == "I" && k.TipeTarifId == "RJ")))
            .Returns(MayBe.From(sampleNilaiTarif));

        var sut = new LabOrderGetHandler(_repo.Object, nilaiTarifRepoMock.Object, regRepoMock.Object);

        // Act
        var result = await sut.Handle(new LabOrderGetQuery(order.OrderId), CancellationToken.None);

        // Assert
        result.Items.Should().HaveCount(1);
        result.Items.First().TarifPrice.Should().Be(210000m);
    }

    [Fact]
    public async Task Handle_WhenTarifNotFound_DefaultsTarifPriceToZero()
    {
        // Arrange
        var order = CreateSampleOrder();
        _repo.Setup(r => r.LoadEntity(It.Is<ILabOrderKey>(k => k.OrderId == order.OrderId)))
            .Returns(MayBe.From(order));

        var nilaiTarifRepoMock = new Mock<INilaiTarifRepo>();
        nilaiTarifRepoMock
            .Setup(r => r.LoadEntity(It.IsAny<INilaiTarifCompositKey>()))
            .Returns(MayBe<NilaiTarifType>.None);

        var sut = new LabOrderGetHandler(_repo.Object, nilaiTarifRepoMock.Object);

        // Act
        var result = await sut.Handle(new LabOrderGetQuery(order.OrderId), CancellationToken.None);

        // Assert
        result.Items.Should().HaveCount(1);
        result.Items.First().TarifPrice.Should().Be(0m);
    }

    [Fact]
    public async Task Handle_WhenCompositeNotFound_FallsBackToFirstActiveRate()
    {
        // Arrange
        var order = CreateSampleOrder();
        _repo.Setup(r => r.LoadEntity(It.Is<ILabOrderKey>(k => k.OrderId == order.OrderId)))
            .Returns(MayBe.From(order));

        var sampleNilaiTarif = new NilaiTarifType(
            nilaiTarifId: "NT-003",
            tarifId: "TRF-CKMB",
            tarifName: "Pemeriksaan CK-MB",
            tipeTarif: new TipeTarifReff("RJ", "Rawat Jalan"),
            kelas: new KelasReff("I", "Kelas 1"),
            nilai: 175000m,
            listKomponen: []);

        var nilaiTarifRepoMock = new Mock<INilaiTarifRepo>();
        nilaiTarifRepoMock
            .Setup(r => r.LoadEntity(It.IsAny<INilaiTarifCompositKey>()))
            .Returns(MayBe<NilaiTarifType>.None);
        nilaiTarifRepoMock
            .Setup(r => r.LoadFirstActiveRate(It.Is<ITarifKey>(k => k.TarifId == "TRF-CKMB")))
            .Returns(MayBe.From(sampleNilaiTarif));

        var sut = new LabOrderGetHandler(_repo.Object, nilaiTarifRepoMock.Object);

        // Act
        var result = await sut.Handle(new LabOrderGetQuery(order.OrderId), CancellationToken.None);

        // Assert
        result.Items.Should().HaveCount(1);
        result.Items.First().TarifPrice.Should().Be(175000m);
    }

    [Fact]
    public async Task Handle_GivenOrderWithServiceTypeAndClassification_MapsAllFieldsToResponse()
    {
        // Arrange
        var snapshot = new PatientSnapshotType(
            "REG001", "MR001", "Budi Santoso", new DateTime(1985, 5, 20), "L", 41);

        var item = LabOrderItemModel.Create(
            testDefinitionId: "LTD-BIOPSI",
            labTestCode: "PA-01",
            labTestName: "Biopsi Jaringan Kecil",
            tarifId: "TR-PA",
            tarifCode: "T-PA",
            tarifName: "Tarif Biopsi PA",
            tubeType: VacutainerTypeEnum.None,
            specimenType: "Jaringan Kulit",
            requiredTubeCount: 0,
            urgency: LabOrderUrgencyEnum.Rutin,
            serviceType: LaboratoryServiceType.AnatomicalPathology,
            disciplineId: "DISC-PAH",
            disciplineName: "Histopatologi",
            testGroupId: "GRP-BIOPSI",
            testGroupName: "Biopsi Jaringan");

        var line = new LabOrderModel.ResolvedOrderLine(item, []);
        var audit = new AuditInfoType("DOKTER01", FixedNow);

        var order = LabOrderModel.CreateFromEmr(
            emrOrderId: EmrOrderId,
            snapshot: snapshot,
            lines: [line],
            orderNo: OrderNo,
            audit: audit,
            serviceType: LaboratoryServiceType.AnatomicalPathology);

        _repo.Setup(r => r.LoadEntity(It.Is<ILabOrderKey>(k => k.OrderId == order.OrderId)))
            .Returns(MayBe.From(order));

        // Act
        var result = await _sut.Handle(new LabOrderGetQuery(order.OrderId), CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result.ServiceType.Should().Be((int)LaboratoryServiceType.AnatomicalPathology);

        result.Items.Should().HaveCount(1);
        var resItem = result.Items.Single();
        resItem.ServiceType.Should().Be((int)LaboratoryServiceType.AnatomicalPathology);
        resItem.DisciplineId.Should().Be("DISC-PAH");
        resItem.DisciplineName.Should().Be("Histopatologi");
        resItem.TestGroupId.Should().Be("GRP-BIOPSI");
        resItem.TestGroupName.Should().Be("Biopsi Jaringan");
    }

    [Fact]
    public async Task Handle_GivenHospitalOrderWithRegistration_ResolvesPenjaminNameFromRegRepo()
    {
        // Arrange
        var order = CreateSampleOrder();
        _repo.Setup(r => r.LoadEntity(It.Is<ILabOrderKey>(k => k.OrderId == order.OrderId)))
            .Returns(MayBe.From(order));

        var regRepoMock = new Mock<IRegRepo>();
        var regModel = new RegModel(
            "REG001",
            new DateOnly(2026, 10, 15),
            new AuditInfoType("USER01", FixedNow),
            AuditInfoType.Default,
            AuditInfoType.Default,
            AuditInfoType.Default,
            JenisRegEnum.RegJalan,
            new PasienReff("MR001", "Budi Santoso", new DateOnly(1985, 5, 20), "L"),
            new TipeJaminanReff("JMN01", "BPJS Kesehatan"),
            PolisModel.Default.ToReff(),
            new KelasReff("I", "Kelas 1"),
            CaraMasukDkType.Default,
            RujukanType.Default.ToReff(),
            PpaType.Default.ToReff(),
            LayananType.Default.ToReff(),
            KarcisType.Default.ToReff(),
            new RegEligibilityType("-", "-", "-"),
            []);

        regRepoMock.Setup(r => r.LoadEntity(It.Is<IRegKey>(k => k.RegId == "REG001")))
            .Returns(MayBe.From(regModel));

        var sut = new LabOrderGetHandler(_repo.Object, regRepo: regRepoMock.Object);

        // Act
        var result = await sut.Handle(new LabOrderGetQuery(order.OrderId), CancellationToken.None);

        // Assert
        result.PenjaminName.Should().Be("BPJS Kesehatan");
    }

    [Fact]
    public async Task Handle_GivenExternalPatientOrder_ResolvesPenjaminNameToUmumPasienLuar()
    {
        // Arrange
        var snapshot = new PatientSnapshotType(
            "EXT001", "MR-EXT", "Pasien Luar Walkin", new DateTime(1990, 1, 1), "L", 36);

        var item = LabOrderItemModel.Create(
            testDefinitionId: "DEF-CKMB",
            labTestCode: "CKMB",
            labTestName: "Creatine Kinase-MB",
            tarifId: "TRF-CKMB",
            tarifCode: "CKMB01",
            tarifName: "Pemeriksaan CK-MB",
            tubeType: VacutainerTypeEnum.Edta,
            specimenType: "Serum",
            requiredTubeCount: 1,
            urgency: LabOrderUrgencyEnum.Rutin);

        var line = new LabOrderModel.ResolvedOrderLine(item, []);
        var audit = new AuditInfoType("PETUGAS01", FixedNow);

        var order = LabOrderModel.CreateExternal(
            emrOrderId: null,
            snapshot: snapshot,
            lines: [line],
            orderNo: "EXT20261015001",
            audit: audit);

        _repo.Setup(r => r.LoadEntity(It.Is<ILabOrderKey>(k => k.OrderId == order.OrderId)))
            .Returns(MayBe.From(order));

        // Act
        var result = await _sut.Handle(new LabOrderGetQuery(order.OrderId), CancellationToken.None);

        // Assert
        result.PenjaminName.Should().Be("Umum / Pasien Luar");
    }

    [Fact]
    public async Task Handle_WhenTindakanBarangHasRealizedRows_ReturnsRealizedBomItemsAndEnrichesBrgName()
    {
        // Arrange
        var order = CreateSampleOrder();
        _repo.Setup(r => r.LoadEntity(It.Is<ILabOrderKey>(k => k.OrderId == order.OrderId)))
            .Returns(MayBe.From(order));

        var tindakanBarangRepo = new Mock<ITindakanBarangRepo>();
        tindakanBarangRepo.Setup(r => r.ListByTindakanId(order.OrderId))
            .Returns([
                new TindakanBarangType(
                    TindakanBarangId: "TB001",
                    TindakanId: order.OrderId,
                    NoUrut: 1,
                    BrgId: "BRG001",
                    SatuanBomId: "PCS",
                    QtyBom: 1m,
                    SatuanKecilId: "PCS",
                    QtyKecilRequested: 1m,
                    QtyKecilDeducted: 1m,
                    QtyKecilPending: 0m,
                    IsChargeBarang: true,
                    HargaJualTotal: 15000m,
                    PakaiBrgId: "PKB001",
                    TrsBillingId: "BIL001",
                    IsVoid: false,
                    BrgName: "")
            ]);

        var brg = new Mock<IBrg>();
        brg.SetupGet(b => b.BrgId).Returns("BRG001");
        brg.SetupGet(b => b.BrgName).Returns("Tabung EDTA 3ml");

        var brgRepo = new Mock<IBrgRepo>();
        brgRepo.Setup(r => r.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "BRG001")))
            .Returns(MayBe.From(brg.Object));

        var bomProcessor = new Mock<ILabOrderBomProcessor>();

        var sut = new LabOrderGetHandler(
            _repo.Object,
            tindakanBarangRepo: tindakanBarangRepo.Object,
            brgRepo: brgRepo.Object,
            labOrderBomProcessor: bomProcessor.Object);

        // Act
        var result = await sut.Handle(new LabOrderGetQuery(order.OrderId), CancellationToken.None);

        // Assert
        result.BomItems.Should().HaveCount(1);
        var bom = result.BomItems!.First();
        bom.BrgId.Should().Be("BRG001");
        bom.BrgName.Should().Be("Tabung EDTA 3ml");
        bom.QtyKecilRequested.Should().Be(1m);
        bom.QtyKecilDeducted.Should().Be(1m);
        bom.PakaiBrgId.Should().Be("PKB001");
        bom.IsStockSufficient.Should().BeTrue();
        bom.IsVoid.Should().BeFalse();

        bomProcessor.Verify(p => p.PreviewRequirements(It.IsAny<LabOrderModel>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenOrderedAndNoRealizedRows_ReturnsPreviewBomItems()
    {
        // Arrange
        var order = CreateSampleOrder();
        _repo.Setup(r => r.LoadEntity(It.Is<ILabOrderKey>(k => k.OrderId == order.OrderId)))
            .Returns(MayBe.From(order));

        var tindakanBarangRepo = new Mock<ITindakanBarangRepo>();
        tindakanBarangRepo.Setup(r => r.ListByTindakanId(order.OrderId))
            .Returns([]);

        var bomProcessor = new Mock<ILabOrderBomProcessor>();
        bomProcessor.Setup(p => p.PreviewRequirements(order, "4LB01"))
            .Returns([
                new LabOrderBomPreviewItem(
                    BrgId: "BRG002",
                    BrgName: "Reagen CK-MB",
                    SatuanBomId: "ML",
                    QtyBom: 2m,
                    SatuanKecilId: "ML",
                    QtyKecilRequested: 2m,
                    QtyAvailable: 1m,
                    IsStockSufficient: false)
            ]);

        var sut = new LabOrderGetHandler(
            _repo.Object,
            tindakanBarangRepo: tindakanBarangRepo.Object,
            labOrderBomProcessor: bomProcessor.Object,
            labOptions: Options.Create(new LabOptions { LayananLabId = "4LB01" }));

        // Act
        var result = await sut.Handle(new LabOrderGetQuery(order.OrderId), CancellationToken.None);

        // Assert
        result.BomItems.Should().HaveCount(1);
        var bom = result.BomItems!.First();
        bom.BrgId.Should().Be("BRG002");
        bom.BrgName.Should().Be("Reagen CK-MB");
        bom.QtyKecilRequested.Should().Be(2m);
        bom.QtyAvailable.Should().Be(1m);
        bom.IsStockSufficient.Should().BeFalse();
        bom.QtyKecilDeducted.Should().Be(0m);
        bom.PakaiBrgId.Should().BeEmpty();
        bom.IsVoid.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_WhenOrderedAndNoRealizedRows_WithRequestLayananLabId_OverridesLabOptions()
    {
        var order = CreateSampleOrder();
        _repo.Setup(r => r.LoadEntity(It.Is<ILabOrderKey>(k => k.OrderId == order.OrderId)))
            .Returns(MayBe.From(order));

        var tindakanBarangRepo = new Mock<ITindakanBarangRepo>();
        tindakanBarangRepo.Setup(r => r.ListByTindakanId(order.OrderId)).Returns([]);

        var bomProcessor = new Mock<ILabOrderBomProcessor>();
        bomProcessor.Setup(p => p.PreviewRequirements(order, "4LB02"))
            .Returns([]);

        var sut = new LabOrderGetHandler(
            _repo.Object,
            tindakanBarangRepo: tindakanBarangRepo.Object,
            labOrderBomProcessor: bomProcessor.Object,
            labOptions: Options.Create(new LabOptions { LayananLabId = "4LB01" }));

        await sut.Handle(new LabOrderGetQuery(order.OrderId, " 4LB02 "), CancellationToken.None);

        bomProcessor.Verify(p => p.PreviewRequirements(order, "4LB02"), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenOrderedAndNoRealizedRows_WhenBothLayananLabIdMissing_ThrowsInvalidOperationException()
    {
        var order = CreateSampleOrder();
        _repo.Setup(r => r.LoadEntity(It.Is<ILabOrderKey>(k => k.OrderId == order.OrderId)))
            .Returns(MayBe.From(order));

        var tindakanBarangRepo = new Mock<ITindakanBarangRepo>();
        tindakanBarangRepo.Setup(r => r.ListByTindakanId(order.OrderId)).Returns([]);

        var bomProcessor = new Mock<ILabOrderBomProcessor>();

        var sut = new LabOrderGetHandler(
            _repo.Object,
            tindakanBarangRepo: tindakanBarangRepo.Object,
            labOrderBomProcessor: bomProcessor.Object,
            labOptions: Options.Create(new LabOptions { LayananLabId = "  " }));

        var act = async () => await sut.Handle(new LabOrderGetQuery(order.OrderId, null), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*LayananLabId tidak ditemukan*");
    }

    [Fact]
    public async Task Handle_WhenOrderHasTerminologySnapshot_MapsSpecimenAndLoincFieldsToResponse()
    {
        var item = LabOrderItemModel.Create(
            "LTD0001", "HB", "Hemoglobin", "TR1", "T-HB", "Tarif HB",
            VacutainerTypeEnum.Edta, "Blood", 1,
            specimenId: "SPC001",
            snomedSpecimenCode: "119297000");

        var component = new LabOrderItemComponentModel(
            0, 0, "MLC0001", "HB", "Hemoglobin",
            (int)LabResultTypeEnum.Numeric, "g/dL", "12-16", 1, true,
            LoincCode: "718-7",
            LoincScale: LoincScaleEnum.Quantitative);

        var order = LabOrderModel.CreateFromEmr(
            EmrOrderId,
            new PatientSnapshotType("REG001", "MR001", "Budi", new DateTime(1990, 1, 1), "L", 36),
            [new LabOrderModel.ResolvedOrderLine(item, [component])],
            OrderNo,
            new AuditInfoType("U1", FixedNow));

        _repo.Setup(r => r.LoadEntity(It.Is<ILabOrderKey>(k => k.OrderId == order.OrderId)))
            .Returns(MayBe.From(order));

        var result = await _sut.Handle(new LabOrderGetQuery(order.OrderId), CancellationToken.None);

        result.Items.Should().ContainSingle();
        var itemRes = result.Items.Single();
        itemRes.SpecimenId.Should().Be("SPC001");
        itemRes.SnomedSpecimenCode.Should().Be("119297000");

        result.ItemComponents.Should().ContainSingle();
        var compRes = result.ItemComponents.Single();
        compRes.LoincCode.Should().Be("718-7");
        compRes.LoincScale.Should().Be("Quantitative");
    }

    [Fact]
    public async Task Handle_PropagatesStructuredReferenceRangeBoundsToComponentResponse()
    {
        var item = LabOrderItemModel.Create(
            "LTD001", "HB", "Hemoglobin", "TRF001", "T-HB", "Tarif HB",
            VacutainerTypeEnum.Edta, "Whole Blood", 1);
        var component = new LabOrderItemComponentModel(
            1, 1, "CMP001", "HB", "Hemoglobin", (int)LabResultTypeEnum.Numeric,
            "g/dL", "13.0 - 17.0", 1, true, "718-7", LoincScaleEnum.Quantitative,
            13.0m, 17.0m, 7.0m, 20.0m);

        var order = LabOrderModel.CreateFromEmr(
            EmrOrderId,
            new PatientSnapshotType("REG001", "MR001", "Budi", new DateTime(1990, 1, 1), "L", 36),
            [new LabOrderModel.ResolvedOrderLine(item, [component])],
            OrderNo,
            new AuditInfoType("U1", FixedNow));

        _repo.Setup(r => r.LoadEntity(It.Is<ILabOrderKey>(k => k.OrderId == order.OrderId)))
            .Returns(MayBe.From(order));

        var result = await _sut.Handle(new LabOrderGetQuery(order.OrderId), CancellationToken.None);

        var compRes = result.ItemComponents.Should().ContainSingle().Subject;
        compRes.ReferenceRangeText.Should().Be("13.0 - 17.0");
        compRes.RefRangeLow.Should().Be(13.0m);
        compRes.RefRangeHigh.Should().Be(17.0m);
        compRes.CritLow.Should().Be(7.0m);
        compRes.CritHigh.Should().Be(20.0m);
    }
}
