using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.ApotekContext.QueueFeature;
using Bilreg.Application.ApotekContext.QueueFeature.UseCases;
using Bilreg.Application.ApotekContext.TelaahResepFeature;
using Bilreg.Application.SalesContext.ResepFeature;
using Bilreg.Domain.AdmisiContext.JaminanFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.ApotekContext.QueueFeature;
using Bilreg.Domain.ApotekContext.Shared;
using Bilreg.Domain.ApotekContext.TelaahResepFeature;
using Bilreg.Domain.BrgContext.PricingPolicyFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.SalesContext.ResepFeature;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.ApotekContext.QueueFeature;

public class PharmacyQueueWorklistHandlerTest
{
    private readonly Mock<IApotekQueueEntryRepo> _queueEntryRepo = new();
    private readonly Mock<IPharmacyServicePointRepo> _servicePointRepo = new();
    private readonly Mock<IPharmacyQueueMappingRepo> _mappingRepo = new();
    private readonly Mock<IResepRepo> _resepRepo = new();
    private readonly Mock<IRegRepo> _regRepo = new();
    private readonly Mock<ITelaahResepRepo> _telaahRepo = new();
    private readonly Mock<IPharmacyQueueOperationRepo> _queueOpRepo = new();

    private readonly DateTime _testTime = new(2026, 10, 18, 10, 0, 0);

    private PharmacyQueueWorklistHandler CreateSut(bool includeEnrichment = false, bool includeQueueOp = false)
    {
        if (includeEnrichment)
        {
            return new PharmacyQueueWorklistHandler(
                _queueEntryRepo.Object,
                _servicePointRepo.Object,
                _mappingRepo.Object,
                _resepRepo.Object,
                _regRepo.Object,
                _telaahRepo.Object,
                includeQueueOp ? _queueOpRepo.Object : null);
        }

        return new PharmacyQueueWorklistHandler(
            _queueEntryRepo.Object,
            _servicePointRepo.Object,
            _mappingRepo.Object,
            queueOpRepo: includeQueueOp ? _queueOpRepo.Object : null);
    }

    [Fact]
    public async Task Handle_Throws_When_LayananId_NullOrWhiteSpace()
    {
        var sut = CreateSut();
        var act = () => sut.Handle(new PharmacyQueueWorklistQry(""), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Handle_Returns_All_Active_Entries_With_Summary_Counts()
    {
        // Arrange
        var sp1 = PharmacyServicePointModel.Create("SP-01", "DEPO-RJ", "Resep Non-Racik", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        var sp2 = PharmacyServicePointModel.Create("SP-02", "DEPO-RJ", "Resep Racikan", "B", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        _servicePointRepo.Setup(x => x.ListData("DEPO-RJ", false)).Returns([sp1, sp2]);

        var itemTaken = ApotekQueueEntryModel.Create("ANT-1", 1, "SP-01", "A", _testTime.AddMinutes(-20));
        var itemServed = ApotekQueueEntryModel.Create("ANT-1", 2, "SP-01", "A", _testTime.AddMinutes(-15));
        itemServed.StartServicePenerimaan(_testTime.AddMinutes(-10));
        var itemReady = ApotekQueueEntryModel.Create("ANT-1", 3, "SP-02", "B", _testTime.AddMinutes(-12));
        itemReady.TransitionToPenyiapan();
        itemReady.ConsolidateToSiapSerah(_testTime.AddMinutes(-2));

        _queueEntryRepo.Setup(x => x.ListActiveByDepo("DEPO-RJ")).Returns([itemTaken, itemServed, itemReady]);
        _mappingRepo.Setup(x => x.ListByQueue(It.IsAny<string>(), It.IsAny<int>())).Returns([]);

        var sut = CreateSut();

        // Act
        var result = await sut.Handle(new PharmacyQueueWorklistQry("DEPO-RJ"), CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result.LayananId.Should().Be("DEPO-RJ");
        result.TotalCount.Should().Be(3);
        result.WaitingCount.Should().Be(1);
        result.PreparedCount.Should().Be(1);
        result.Items.Should().HaveCount(3);
        result.Items.Select(x => x.QueueLabel).Should().BeEquivalentTo(["A001", "A002", "B003"]);
    }

    [Fact]
    public async Task Handle_Filters_By_Tab_Menunggu()
    {
        var sp1 = PharmacyServicePointModel.Create("SP-01", "DEPO-RJ", "Non-Racik", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        _servicePointRepo.Setup(x => x.ListData("DEPO-RJ", false)).Returns([sp1]);

        var itemTaken = ApotekQueueEntryModel.Create("ANT-1", 1, "SP-01", "A", _testTime);
        var itemServed = ApotekQueueEntryModel.Create("ANT-1", 2, "SP-01", "A", _testTime);
        itemServed.StartServicePenerimaan(_testTime);

        _queueEntryRepo.Setup(x => x.ListActiveByDepo("DEPO-RJ")).Returns([itemTaken, itemServed]);
        _mappingRepo.Setup(x => x.ListByQueue(It.IsAny<string>(), It.IsAny<int>())).Returns([]);

        var sut = CreateSut();
        var result = await sut.Handle(new PharmacyQueueWorklistQry("DEPO-RJ", FilterTab: "Menunggu"), CancellationToken.None);

        result.Items.Should().ContainSingle();
        result.Items[0].ApotekPhase.Should().Be(ApotekPhaseEnum.TAKEN);
        result.Items[0].QueueLabel.Should().Be("A001");
    }

    [Fact]
    public async Task Handle_Filters_By_Tab_MenungguTelaah()
    {
        var sp1 = PharmacyServicePointModel.Create("SP-01", "DEPO-RJ", "Non-Racik", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        _servicePointRepo.Setup(x => x.ListData("DEPO-RJ", false)).Returns([sp1]);

        var itemTaken = ApotekQueueEntryModel.Create("ANT-1", 1, "SP-01", "A", _testTime);
        var itemServed = ApotekQueueEntryModel.Create("ANT-1", 2, "SP-01", "A", _testTime);
        itemServed.StartServicePenerimaan(_testTime);

        _queueEntryRepo.Setup(x => x.ListActiveByDepo("DEPO-RJ")).Returns([itemTaken, itemServed]);
        _mappingRepo.Setup(x => x.ListByQueue(It.IsAny<string>(), It.IsAny<int>())).Returns([]);

        var sut = CreateSut();
        var result = await sut.Handle(new PharmacyQueueWorklistQry("DEPO-RJ", FilterTab: "Menunggu Telaah"), CancellationToken.None);

        result.Items.Should().ContainSingle();
        result.Items[0].ApotekPhase.Should().Be(ApotekPhaseEnum.PENERIMAAN);
        result.Items[0].QueueLabel.Should().Be("A002");
    }

    [Fact]
    public async Task Handle_Filters_By_Tab_Dilewati()
    {
        var sp1 = PharmacyServicePointModel.Create("SP-01", "DEPO-RJ", "Non-Racik", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        _servicePointRepo.Setup(x => x.ListData("DEPO-RJ", false)).Returns([sp1]);

        var item1 = ApotekQueueEntryModel.Create("ANT-1", 1, "SP-01", "A", _testTime);
        var item2 = ApotekQueueEntryModel.Create("ANT-1", 2, "SP-01", "A", _testTime);
        item2.Skip(ServiceStageEnum.Intake, _testTime);

        _queueEntryRepo.Setup(x => x.ListActiveByDepo("DEPO-RJ")).Returns([item1, item2]);
        _mappingRepo.Setup(x => x.ListByQueue(It.IsAny<string>(), It.IsAny<int>())).Returns([]);

        var sut = CreateSut();
        var result = await sut.Handle(new PharmacyQueueWorklistQry("DEPO-RJ", FilterTab: "Dilewati"), CancellationToken.None);

        result.Items.Should().ContainSingle();
        result.Items[0].ApotekPhase.Should().Be(ApotekPhaseEnum.DILEWATI);
        result.Items[0].QueueLabel.Should().Be("A002");
    }

    [Fact]
    public async Task Handle_Filters_By_Tab_SiapPenjualan_When_Telaah_Approved()
    {
        var sp1 = PharmacyServicePointModel.Create("SP-01", "DEPO-RJ", "Non-Racik", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        _servicePointRepo.Setup(x => x.ListData("DEPO-RJ", false)).Returns([sp1]);

        var item = ApotekQueueEntryModel.Create("ANT-1", 5, "SP-01", "A", _testTime);
        item.StartServicePenerimaan(_testTime);

        _queueEntryRepo.Setup(x => x.ListActiveByDepo("DEPO-RJ")).Returns([item]);

        // Map demand to prescription KP001
        var mapping = QueueMappingModel.Create(QueueDemandKindEnum.Resep, "KP001", "ANT-1", 5, "TRK-01", QueueMappingMethodEnum.Manual, "user1", _testTime);
        _mappingRepo.Setup(x => x.ListByQueue("ANT-1", 5)).Returns([mapping]);

        // Resep mock
        var resep = ResepModel.Key("KP001");
        _resepRepo.Setup(x => x.LoadEntity(It.Is<IResepKey>(k => k.ResepId == "KP001"))).Returns(MayBe.From(resep));

        // Telaah mock with Approved status (CanEstablishSalesOrder = true)
        var telaah = TelaahResepModel.Rehydrate("TEL001", "KP001", "REG-01", TelaahStatusEnum.Approved, "PHARM-01", _testTime, _testTime, 1, [
            new TelaahResepItemModel(1, 1, TelaahDispositionEnum.AcceptedAsPrescribed, "B01", "Obat", 10, "", "PHARM-01")
        ]);
        _telaahRepo.Setup(x => x.LoadByResep("KP001")).Returns(MayBe.From(telaah));

        var sut = CreateSut(includeEnrichment: true);
        var result = await sut.Handle(new PharmacyQueueWorklistQry("DEPO-RJ", FilterTab: "Siap Penjualan"), CancellationToken.None);

        result.Items.Should().ContainSingle();
        result.Items[0].QueueLabel.Should().Be("A005");
    }

    [Fact]
    public async Task Handle_Filters_By_Tab_SiapSerah()
    {
        var sp1 = PharmacyServicePointModel.Create("SP-01", "DEPO-RJ", "Non-Racik", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        _servicePointRepo.Setup(x => x.ListData("DEPO-RJ", false)).Returns([sp1]);

        var item1 = ApotekQueueEntryModel.Create("ANT-1", 1, "SP-01", "A", _testTime);
        var item2 = ApotekQueueEntryModel.Create("ANT-1", 2, "SP-01", "A", _testTime);
        item2.TransitionToPenyiapan();
        item2.ConsolidateToSiapSerah(_testTime);

        _queueEntryRepo.Setup(x => x.ListActiveByDepo("DEPO-RJ")).Returns([item1, item2]);
        _mappingRepo.Setup(x => x.ListByQueue(It.IsAny<string>(), It.IsAny<int>())).Returns([]);

        var sut = CreateSut();
        var result = await sut.Handle(new PharmacyQueueWorklistQry("DEPO-RJ", FilterTab: "Siap Serah"), CancellationToken.None);

        result.Items.Should().ContainSingle();
        result.Items[0].ApotekPhase.Should().Be(ApotekPhaseEnum.SIAP_SERAH);
        result.Items[0].QueueLabel.Should().Be("A002");
    }

    [Fact]
    public async Task Handle_Filters_By_Explicit_Phase_Enum()
    {
        var sp1 = PharmacyServicePointModel.Create("SP-01", "DEPO-RJ", "Non-Racik", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        _servicePointRepo.Setup(x => x.ListData("DEPO-RJ", false)).Returns([sp1]);

        var item1 = ApotekQueueEntryModel.Create("ANT-1", 1, "SP-01", "A", _testTime);
        var item2 = ApotekQueueEntryModel.Create("ANT-1", 2, "SP-01", "A", _testTime);
        item2.Skip(ServiceStageEnum.Intake, _testTime);

        _queueEntryRepo.Setup(x => x.ListActiveByDepo("DEPO-RJ")).Returns([item1, item2]);
        _mappingRepo.Setup(x => x.ListByQueue(It.IsAny<string>(), It.IsAny<int>())).Returns([]);

        var sut = CreateSut();
        var result = await sut.Handle(new PharmacyQueueWorklistQry("DEPO-RJ", Phase: ApotekPhaseEnum.DILEWATI), CancellationToken.None);

        result.Items.Should().ContainSingle();
        result.Items[0].ApotekPhase.Should().Be(ApotekPhaseEnum.DILEWATI);
    }

    [Fact]
    public async Task Handle_Orders_By_Cito_PasienHadir_And_NoUrut()
    {
        var sp = PharmacyServicePointModel.Create("SP-01", "DEPO-RJ", "Non-Racik", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        _servicePointRepo.Setup(x => x.ListData("DEPO-RJ", false)).Returns([sp]);

        // item 1: Normal, PasienHadir = false, NoUrut = 1
        var item1 = ApotekQueueEntryModel.Create("ANT-1", 1, "SP-01", "A", _testTime);
        // item 2: Normal, PasienHadir = true, NoUrut = 5
        var item2 = ApotekQueueEntryModel.Create("ANT-1", 5, "SP-01", "A", _testTime);
        // item 3: CITO, PasienHadir = false, NoUrut = 10
        var item3 = ApotekQueueEntryModel.Create("ANT-1", 10, "SP-01", "A", _testTime);

        _queueEntryRepo.Setup(x => x.ListActiveByDepo("DEPO-RJ")).Returns([item1, item2, item3]);

        var map1 = QueueMappingModel.Create(QueueDemandKindEnum.Resep, "KP001", "ANT-1", 1, "TRK-1", QueueMappingMethodEnum.Manual, "u", _testTime);
        var map2 = QueueMappingModel.Create(QueueDemandKindEnum.Resep, "KP002", "ANT-1", 5, "TRK-2", QueueMappingMethodEnum.Manual, "u", _testTime);
        map2.MarkPasienHadir(_testTime);
        var map3 = QueueMappingModel.Create(QueueDemandKindEnum.Resep, "KP003", "ANT-1", 10, "TRK-3", QueueMappingMethodEnum.Manual, "u", _testTime);

        _mappingRepo.Setup(x => x.ListByQueue("ANT-1", 1)).Returns([map1]);
        _mappingRepo.Setup(x => x.ListByQueue("ANT-1", 5)).Returns([map2]);
        _mappingRepo.Setup(x => x.ListByQueue("ANT-1", 10)).Returns([map3]);

        var resep1 = new ResepModel("KP001", new RegReff("R1", "P1", "Patient 1"), null!, null!, null!, UrgenitasType.Default, null!, 0, "", null!, []);
        var resep2 = new ResepModel("KP002", new RegReff("R2", "P2", "Patient 2"), null!, null!, null!, UrgenitasType.Default, null!, 0, "", null!, []);
        var resep3 = new ResepModel("KP003", new RegReff("R3", "P3", "Patient 3"), null!, null!, null!, UrgenitasType.Load("1", "CITO"), null!, 0, "", null!, []);

        _resepRepo.Setup(x => x.LoadEntity(It.Is<IResepKey>(k => k.ResepId == "KP001"))).Returns(MayBe.From(resep1));
        _resepRepo.Setup(x => x.LoadEntity(It.Is<IResepKey>(k => k.ResepId == "KP002"))).Returns(MayBe.From(resep2));
        _resepRepo.Setup(x => x.LoadEntity(It.Is<IResepKey>(k => k.ResepId == "KP003"))).Returns(MayBe.From(resep3));

        var sut = CreateSut(includeEnrichment: true);
        var result = await sut.Handle(new PharmacyQueueWorklistQry("DEPO-RJ"), CancellationToken.None);

        // Expected order:
        // 1st: item 3 (CITO)
        // 2nd: item 2 (PasienHadir)
        // 3rd: item 1 (Normal)
        result.Items.Select(x => x.NoUrut).Should().ContainInOrder([10, 5, 1]);
    }

    [Fact]
    public async Task Handle_Enriches_With_Patient_Resep_And_Telaah_Data()
    {
        var sp = PharmacyServicePointModel.Create("SP-01", "DEPO-RJ", "Non-Racikan", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        _servicePointRepo.Setup(x => x.ListData("DEPO-RJ", false)).Returns([sp]);

        var item = ApotekQueueEntryModel.Create("ANT-1", 7, "SP-01", "A", _testTime);
        _queueEntryRepo.Setup(x => x.ListActiveByDepo("DEPO-RJ")).Returns([item]);

        var mapping = QueueMappingModel.Create(QueueDemandKindEnum.Resep, "KP007", "ANT-1", 7, "TRK-7", QueueMappingMethodEnum.Manual, "petugas1", _testTime);
        mapping.MarkPasienHadir(_testTime.AddMinutes(5));
        _mappingRepo.Setup(x => x.ListByQueue("ANT-1", 7)).Returns([mapping]);

        var dokterReff = new DokterReff("D01", "dr. Sutomo, Sp.PD");
        var layananReff = new LayananReff("L01", "Poli Penyakit Dalam");
        var resep = new ResepModel(
            "KP007",
            new RegReff("REG-99", "RM-123", "Ny. Siti"),
            null!,
            dokterReff,
            layananReff,
            UrgenitasType.Load("1", "CITO"),
            new TipeBrgReff("TB01", "BPJS Fornas"),
            0,
            "Resep kronis",
            null!,
            []);
        _resepRepo.Setup(x => x.LoadEntity(It.Is<IResepKey>(k => k.ResepId == "KP007"))).Returns(MayBe.From(resep));

        var ppaReff = new PpaReff("D01", "dr. Sutomo, Sp.PD");
        var reg = new RegModel(
            "REG-99",
            DateOnly.FromDateTime(_testTime),
            null!, null!, null!, null!,
            JenisRegEnum.RegJalan,
            new PasienReff("RM-123", "Ny. Siti", DateOnly.FromDateTime(_testTime.AddYears(-30)), "P"),
            new TipeJaminanReff("BPJS", "BPJS Kesehatan"),
            null!, null!, null!, null!,
            ppaReff, layananReff, null!, null!, []);
        _regRepo.Setup(x => x.LoadEntity(It.Is<IRegKey>(k => k.RegId == "REG-99"))).Returns(MayBe.From(reg));

        var sut = CreateSut(includeEnrichment: true);
        var result = await sut.Handle(new PharmacyQueueWorklistQry("DEPO-RJ"), CancellationToken.None);

        result.Items.Should().ContainSingle();
        var row = result.Items[0];
        row.AntrianId.Should().Be("ANT-1");
        row.NoUrut.Should().Be(7);
        row.QueueLabel.Should().Be("A007");
        row.PatientName.Should().Be("Ny. Siti");
        row.MedicalRecordNo.Should().Be("RM-123");
        row.RegistrationId.Should().Be("REG-99");
        row.DokterName.Should().Be("dr. Sutomo, Sp.PD");
        row.PoliName.Should().Be("Poli Penyakit Dalam");
        row.Penjamin.Should().Be("BPJS Kesehatan");
        row.IsCito.Should().BeTrue();
        row.PasienHadir.Should().BeTrue();
        row.PasienHadirAt.Should().Be(_testTime.AddMinutes(5));
        row.DemandIds.Should().ContainSingle().Which.Should().Be("KP007");
    }

    [Fact]
    public async Task Handle_Filters_By_ServicePointIds_When_Provided()
    {
        // Arrange
        var spBpjs = PharmacyServicePointModel.Create("SP-FAR-BPJS", "DEPO-RJ", "Resep BPJS", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        var spUmum = PharmacyServicePointModel.Create("SP-FAR-UMUM", "DEPO-RJ", "Resep Umum", "B", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        _servicePointRepo.Setup(x => x.ListData("DEPO-RJ", false)).Returns([spBpjs, spUmum]);

        var itemBpjs = ApotekQueueEntryModel.Create("ANT-1", 1, "SP-FAR-BPJS", "A", _testTime);
        var itemUmum = ApotekQueueEntryModel.Create("ANT-1", 2, "SP-FAR-UMUM", "B", _testTime);

        _queueEntryRepo.Setup(x => x.ListActiveByDepo("DEPO-RJ")).Returns([itemBpjs, itemUmum]);
        _mappingRepo.Setup(x => x.ListByQueue(It.IsAny<string>(), It.IsAny<int>())).Returns([]);

        var sut = CreateSut();

        // Act: Filter specifically for SP-FAR-BPJS
        var result = await sut.Handle(
            new PharmacyQueueWorklistQry("DEPO-RJ", ServicePointIds: ["SP-FAR-BPJS"]),
            CancellationToken.None);

        // Assert: Only BPJS item is returned
        result.TotalCount.Should().Be(1);
        result.WaitingCount.Should().Be(1);
        result.Items.Should().ContainSingle();
        result.Items[0].QueueLabel.Should().Be("A001");
        result.Items[0].ServicePointId.Should().Be("SP-FAR-BPJS");
    }

    [Fact]
    public async Task Handle_Returns_All_ServicePoints_When_ServicePointIds_NullOrEmpty()
    {
        // Arrange
        var spBpjs = PharmacyServicePointModel.Create("SP-FAR-BPJS", "DEPO-RJ", "Resep BPJS", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        var spUmum = PharmacyServicePointModel.Create("SP-FAR-UMUM", "DEPO-RJ", "Resep Umum", "B", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        _servicePointRepo.Setup(x => x.ListData("DEPO-RJ", false)).Returns([spBpjs, spUmum]);

        var itemBpjs = ApotekQueueEntryModel.Create("ANT-1", 1, "SP-FAR-BPJS", "A", _testTime);
        var itemUmum = ApotekQueueEntryModel.Create("ANT-1", 2, "SP-FAR-UMUM", "B", _testTime);

        _queueEntryRepo.Setup(x => x.ListActiveByDepo("DEPO-RJ")).Returns([itemBpjs, itemUmum]);
        _mappingRepo.Setup(x => x.ListByQueue(It.IsAny<string>(), It.IsAny<int>())).Returns([]);

        var sut = CreateSut();

        // Act: No servicePointIds filter passed
        var result = await sut.Handle(
            new PharmacyQueueWorklistQry("DEPO-RJ", ServicePointIds: null),
            CancellationToken.None);

        // Assert: All items returned
        result.TotalCount.Should().Be(2);
        result.Items.Should().HaveCount(2);
        result.Items.Select(x => x.QueueLabel).Should().BeEquivalentTo(["A001", "B002"]);
    }

    [Fact]
    public async Task Handle_Resolves_Patient_Identity_From_Entry_RegId_When_DemandIds_Empty()
    {
        // Arrange: Ticket intake from kiosk with RegId & PasienId, but no demand mapping yet (GAP-011, GAP-012)
        var sp = PharmacyServicePointModel.Create("SP-FAR-BPJS", "DEPO-RJ", "Resep BPJS", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        _servicePointRepo.Setup(x => x.ListData("DEPO-RJ", false)).Returns([sp]);

        var item = ApotekQueueEntryModel.Create(
            "ANT-BPJS-01", 1, "SP-FAR-BPJS", "A", _testTime,
            regId: "REG-BPJS-2026-001", pasienId: "RM-001");
        _queueEntryRepo.Setup(x => x.ListActiveByDepo("DEPO-RJ")).Returns([item]);

        // Demand mappings is empty!
        _mappingRepo.Setup(x => x.ListByQueue("ANT-BPJS-01", 1)).Returns([]);

        var poliAnak = new LayananReff("L01", "Poli Anak");
        var regBpjs = new RegModel(
            "REG-BPJS-2026-001",
            DateOnly.FromDateTime(_testTime),
            null!, null!, null!, null!,
            JenisRegEnum.RegJalan,
            new PasienReff("RM-001", "Budi Santoso", new DateOnly(1985, 5, 20), "L"),
            new TipeJaminanReff("1", "BPJS Kesehatan"),
            null!, null!, null!, null!,
            new PpaReff("D01", "dr. Budi, Sp.A"),
            poliAnak,
            null!, null!, []);

        _regRepo.Setup(x => x.LoadEntity(It.Is<IRegKey>(k => k.RegId == "REG-BPJS-2026-001")))
            .Returns(MayBe.From(regBpjs));

        var sut = CreateSut(includeEnrichment: true);

        // Act
        var result = await sut.Handle(new PharmacyQueueWorklistQry("DEPO-RJ"), CancellationToken.None);

        // Assert: Patient identity is resolved from entry.RegId even though demandIds is empty
        result.Items.Should().ContainSingle();
        var row = result.Items[0];
        row.AntrianId.Should().Be("ANT-BPJS-01");
        row.NoUrut.Should().Be(1);
        row.QueueLabel.Should().Be("A001");
        row.RegistrationId.Should().Be("REG-BPJS-2026-001");
        row.PatientName.Should().Be("Budi Santoso");
        row.MedicalRecordNo.Should().Be("RM-001");
        row.Penjamin.Should().Be("BPJS Kesehatan");
        row.DemandIds.Should().BeEmpty();
        row.DokterName.Should().BeEmpty();
        row.PoliName.Should().BeEmpty();
        row.IsCito.Should().BeFalse();
        row.PasienHadir.Should().BeFalse();
        row.ClaimedByWorkstationId.Should().BeEmpty();
        row.ClaimedByWorkstationName.Should().BeEmpty();
        row.WorkstationClaimState.Should().BeNull();
    }

    [Fact]
    public async Task Handle_Projects_Active_Workstation_Claim_Ownership_And_Ignores_Idle_Workstations()
    {
        // Arrange
        var sp = PharmacyServicePointModel.Create("SP-01", "DEPO-RJ", "Non-Racik", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        _servicePointRepo.Setup(x => x.ListData("DEPO-RJ", false)).Returns([sp]);

        var claimedItem = ApotekQueueEntryModel.Create("ANT-1", 1, "SP-01", "A", _testTime);
        var unclaimedItem = ApotekQueueEntryModel.Create("ANT-1", 2, "SP-01", "A", _testTime);
        _queueEntryRepo.Setup(x => x.ListActiveByDepo("DEPO-RJ")).Returns([claimedItem, unclaimedItem]);
        _mappingRepo.Setup(x => x.ListByQueue(It.IsAny<string>(), It.IsAny<int>())).Returns([]);

        var ws2 = PharmacyWorkstationModel.Create("WS-2", "LYAPT", WorkstationTypeEnum.Operator, "Loket 2");
        var ws1 = PharmacyWorkstationModel.Create("WS-1", "LYAPT", WorkstationTypeEnum.Operator, "Loket 1");
        var activeRecord = new PharmacyWorkstationCallRecord(
            ws2,
            new PharmacyWorkstationCallSession("WS-2", "ANT-1", 1, "SP-01", WorkstationClaimStateEnum.Called, true, 1, _testTime, DateTime.MinValue, DateTime.MinValue, []));
        var idleRecord = new PharmacyWorkstationCallRecord(
            ws1,
            new PharmacyWorkstationCallSession("WS-1", "ANT-1", 2, "SP-01", WorkstationClaimStateEnum.Idle, false, 1, DateTime.MinValue, DateTime.MinValue, _testTime, []));
        _queueOpRepo.Setup(x => x.ListActiveWorkstationCalls("DEPO-RJ")).Returns([activeRecord, idleRecord]);

        var sut = CreateSut(includeQueueOp: true);

        // Act
        var result = await sut.Handle(new PharmacyQueueWorklistQry("DEPO-RJ"), CancellationToken.None);

        // Assert
        result.Items.Should().HaveCount(2);
        var first = result.Items.Single(x => x.NoUrut == 1);
        first.ClaimedByWorkstationId.Should().Be("WS-2");
        first.ClaimedByWorkstationName.Should().Be("Loket 2");
        first.CalledServicePointId.Should().Be("SP-01");
        first.WorkstationClaimState.Should().Be(WorkstationClaimStateEnum.Called);

        var second = result.Items.Single(x => x.NoUrut == 2);
        second.ClaimedByWorkstationId.Should().BeEmpty();
        second.ClaimedByWorkstationName.Should().BeEmpty();
        second.WorkstationClaimState.Should().BeNull();
    }

    [Fact]
    public async Task Handle_Computes_All_Tab_Counts_Across_Active_Entries_Even_When_Filtered()
    {
        // Arrange
        var sp = PharmacyServicePointModel.Create("SP-01", "DEPO-RJ", "Non-Racik", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        _servicePointRepo.Setup(x => x.ListData("DEPO-RJ", false)).Returns([sp]);

        var itemTaken = ApotekQueueEntryModel.Create("ANT-1", 1, "SP-01", "A", _testTime);
        var itemTelaah = ApotekQueueEntryModel.Create("ANT-1", 2, "SP-01", "A", _testTime);
        itemTelaah.StartServicePenerimaan(_testTime);
        var itemSkipped = ApotekQueueEntryModel.Create("ANT-1", 3, "SP-01", "A", _testTime);
        itemSkipped.Skip(ServiceStageEnum.Intake, _testTime);
        var itemReadyForSale = ApotekQueueEntryModel.Create("ANT-1", 4, "SP-01", "A", _testTime);
        itemReadyForSale.StartServicePenerimaan(_testTime);
        var itemDone = ApotekQueueEntryModel.Create("ANT-1", 5, "SP-01", "A", _testTime);
        itemDone.TransitionToPenyiapan();
        itemDone.ConsolidateToSiapSerah(_testTime);
        itemDone.StartServiceSerah(_testTime);
        itemDone.CompleteHandover(_testTime);

        _queueEntryRepo.Setup(x => x.ListActiveByDepo("DEPO-RJ"))
            .Returns([itemTaken, itemTelaah, itemSkipped, itemReadyForSale, itemDone]);
        _mappingRepo.Setup(x => x.ListByQueue(It.IsAny<string>(), It.IsAny<int>())).Returns([]);
        var mappingReady = QueueMappingModel.Create(QueueDemandKindEnum.Resep, "RSP-04", "ANT-1", 4, "TRK-4", QueueMappingMethodEnum.Manual, "u", _testTime);
        _mappingRepo.Setup(x => x.ListByQueue("ANT-1", 4)).Returns([mappingReady]);

        var resep = new ResepModel("RSP-04", new RegReff("REG-4", "PAS-4", "Pasien 4"), null!, null!, null!, UrgenitasType.Default, null!, 0, "", null!, []);
        _resepRepo.Setup(x => x.LoadEntity(It.Is<IResepKey>(k => k.ResepId == "RSP-04")))
            .Returns(MayBe.From(resep));
        var telaah = TelaahResepModel.Rehydrate("TEL004", "RSP-04", "REG-4", TelaahStatusEnum.Approved, "PHARM-01", _testTime, _testTime, 1, [
            new TelaahResepItemModel(1, 1, TelaahDispositionEnum.AcceptedAsPrescribed, "B01", "Obat", 10, "", "PHARM-01")
        ]);
        _telaahRepo.Setup(x => x.LoadByResep("RSP-04")).Returns(MayBe.From(telaah));

        var sut = CreateSut(includeEnrichment: true, includeQueueOp: true);

        var result = await sut.Handle(
            new PharmacyQueueWorklistQry("DEPO-RJ", FilterTab: "Menunggu"),
            CancellationToken.None);

        // Assert
        result.Items.Should().ContainSingle();
        result.TotalCount.Should().Be(5);
        result.WaitingCount.Should().Be(1);
        result.WaitingTelaahCount.Should().Be(1);
        result.SkippedCount.Should().Be(1);
        result.ReadyForSaleCount.Should().Be(1);
        result.DoneCount.Should().Be(1);
    }
}
