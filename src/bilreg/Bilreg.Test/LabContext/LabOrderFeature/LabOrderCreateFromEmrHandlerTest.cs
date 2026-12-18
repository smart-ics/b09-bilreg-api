using Bilreg.Application.AdmisiContext.PpaFeature;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Application.LabContext.LabOrderFeature.UseCases;
using Bilreg.Domain.AdmisiContext.JaminanFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.AdmisiContext.RujukanFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.Shared.Helpers;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.LabContext.LabOrderFeature;

public class LabOrderCreateFromEmrHandlerTest
{
    private readonly Mock<ILabOrderRepo> _repo = new();
    private readonly Mock<ISequencer> _sequencer = new();
    private readonly Mock<ILabTestResolutionService> _resolution = new();
    private readonly Mock<IRegRepo> _regRepo = new();
    private readonly Mock<IPpaRepo> _ppaRepo = new();
    private readonly Mock<ILabOrderDal> _labOrderDal = new();
    private readonly LabOrderCreateFromEmrHandler _sut;

    public LabOrderCreateFromEmrHandlerTest()
    {
        _sequencer.Setup(s => s.GetNextNoUrut("LAB")).Returns(42);
        _resolution
            .Setup(r => r.ResolveByTarifItems(It.IsAny<IEnumerable<LabOrderTarifItemInput>>(), It.IsAny<LabPatientDemographics>()))
            .Returns([new ResolvedLabOrderLine(LabOrderTestSupport.SampleItem(), [])]);

        // Default: active registration
        _regRepo.Setup(r => r.LoadEntity(It.IsAny<IRegKey>()))
            .Returns(MayBe.From(CreateTestReg("REG001")));

        // Default: valid doctor
        var doctor = PpaType.Default with { PpaId = "DR01", PpaName = "dr. Strange" };
        _ppaRepo.Setup(r => r.LoadEntity(It.IsAny<IPpaKey>()))
            .Returns(MayBe.From(doctor));

        // Default: no duplicate active tests
        _labOrderDal.Setup(d => d.ListActiveTestsByPatientWithinHours(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<DateTime>()))
            .Returns([]);

        // Default: no existing order by EmrOrderId
        _repo.Setup(r => r.LoadByEmrOrderId(It.IsAny<string>()))
            .Returns(MayBe<LabOrderModel>.None);

        _sut = new LabOrderCreateFromEmrHandler(
            _repo.Object,
            _sequencer.Object,
            _resolution.Object,
            TestTglJamProvider.Instance,
            _regRepo.Object,
            _ppaRepo.Object,
            _labOrderDal.Object);
    }

    private static RegModel CreateTestReg(
        string regId = "REG001",
        bool isDischarged = false,
        bool isVoided = false,
        PasienReff? pasien = null)
    {
        return new RegModel(
            regId,
            new DateOnly(2026, 1, 1),
            new AuditInfoType("tester", DateTime.Now),
            isDischarged ? new AuditInfoType("discharger", DateTime.Now) : AuditInfoType.Default,
            AuditInfoType.Default,
            isVoided ? new AuditInfoType("voider", DateTime.Now) : AuditInfoType.Default,
            JenisRegEnum.RegJalan,
            pasien ?? PasienModel.Default.ToReff(),
            TipeJaminanType.Default.ToReff(),
            PolisModel.Default.ToReff(),
            KelasType.Default.ToReff(),
            CaraMasukDkType.Default,
            RujukanType.Default.ToReff(),
            PpaType.Default.ToReff(),
            LayananType.Default.ToReff(),
            KarcisType.Default.ToReff(),
            new RegEligibilityType("-", "-", "-"),
            []);
    }

    private static LabOrderCreateFromEmrCmd ValidCmd() =>
        new(
            UserId: "U1",
            EmrOrderId: "EMR-ORDER-001",
            RegId: "REG001",
            PatientId: "MR0001",
            PatientName: "Pasien Tes",
            BirthDateYmd: "1990-05-15",
            Gender: "L",
            Items: [new LabOrderTarifItemInput("TR1", "Tarif HB")],
            DokterPerujukId: "DR01",
            DokterPerujukName: "dr. Strange",
            LayananPerujukId: "LAY01",
            LayananPerujukName: "Poli Penyakit Dalam",
            ClinicalNote: "Demam berdarah tersangka",
            Urgency: 1,
            AllowDuplicateConfirmation: false);

    [Fact]
    public async Task Handle_ValidRequest_SavesAndReturnsEmrAck_WithClinicalContextAndCito()
    {
        LabOrderModel? persisted = null;
        _repo.Setup(r => r.SaveChanges(It.IsAny<LabOrderModel>()))
            .Callback<LabOrderModel>(m => persisted = m);

        var result = await _sut.Handle(ValidCmd(), CancellationToken.None);

        result.EmrOrderId.Should().Be("EMR-ORDER-001");
        result.OrderNo.Should().Be("LAB00000042");
        result.LabOrderStatus.Should().Be((int)LabOrderStatusEnum.Ordered);
        result.OrderId.Should().NotBeNullOrWhiteSpace();
        persisted.Should().NotBeNull();
        result.OrderId.Should().Be(persisted!.OrderId);
        result.CreatedOrders.Should().NotBeNull();
        result.CreatedOrders.Should().HaveCount(1);
        result.CreatedOrders![0].OrderId.Should().Be(persisted.OrderId);
        result.CreatedOrders[0].OrderNo.Should().Be("LAB00000042");
        result.CreatedOrders[0].ServiceType.Should().Be((int)LaboratoryServiceType.ClinicalPathology);
        result.CreatedOrders[0].EmrOrderId.Should().Be("EMR-ORDER-001");
        persisted!.EmrOrderId.Should().Be("EMR-ORDER-001");
        persisted.DokterPerujukId.Should().Be("DR01");
        persisted.DokterPerujukName.Should().Be("dr. Strange");
        persisted.LayananPerujukId.Should().Be("LAY01");
        persisted.LayananPerujukName.Should().Be("Poli Penyakit Dalam");
        persisted.ClinicalNote.Should().Be("Demam berdarah tersangka");
        persisted.Urgency.Should().Be(LabOrderUrgencyEnum.Cito);
        persisted.IsCito.Should().BeTrue();
        persisted.Items.Should().HaveCount(1);
        persisted.Items.First().TestDefinitionId.Should().Be("LTD0001");
        persisted.Items.First().Urgency.Should().Be(LabOrderUrgencyEnum.Cito);
        persisted.Items.First().IsCito.Should().BeTrue();
        persisted.Patient.PatientId.Should().Be("MR0001");
        persisted.Patient.PatientName.Should().Be("Pasien Tes");
        persisted.Patient.BirthDate.Should().Be(new DateTime(1990, 5, 15));
        persisted.Patient.Gender.Should().Be("L");
        persisted.Patient.AgeAtOrder.Should().Be(34);

        _resolution.Verify(r => r.ResolveByTarifItems(It.IsAny<IEnumerable<LabOrderTarifItemInput>>(), It.IsAny<LabPatientDemographics>()), Times.Once);
        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Once);
    }

    [Fact]
    public async Task Handle_RegHasOfficialPatientData_ReconcilesSnapshotWithRegPasienData()
    {
        var officialPasien = new PasienReff(
            "MR-OFFICIAL",
            "Ibu Kartini",
            new DateOnly(1985, 4, 12),
            "P");
        var activeReg = CreateTestReg("REG001", pasien: officialPasien);
        _regRepo.Setup(r => r.LoadEntity(It.IsAny<IRegKey>()))
            .Returns(MayBe.From(activeReg));

        LabOrderModel? persisted = null;
        _repo.Setup(r => r.SaveChanges(It.IsAny<LabOrderModel>()))
            .Callback<LabOrderModel>(m => persisted = m);

        var cmd = ValidCmd() with
        {
            PatientId = "MR-INACCURATE",
            PatientName = "Nama Salah",
            BirthDateYmd = "2000-01-01",
            Gender = "L"
        };

        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.Should().NotBeNull();
        persisted.Should().NotBeNull();
        persisted!.Patient.PatientId.Should().Be("MR-OFFICIAL");
        persisted.Patient.PatientName.Should().Be("Ibu Kartini");
        persisted.Patient.BirthDate.Should().Be(new DateTime(1985, 4, 12));
        persisted.Patient.Gender.Should().Be("P");
        persisted.Patient.AgeAtOrder.Should().Be(40);
    }

    [Fact]
    public async Task Handle_RegNotFound_ThrowsEX01()
    {
        _regRepo.Setup(r => r.LoadEntity(It.IsAny<IRegKey>()))
            .Returns(MayBe<RegModel>.None);

        var act = async () => await _sut.Handle(ValidCmd(), CancellationToken.None);

        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.WithMessage("*EX-01*");
        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_RegDischarged_ThrowsEX01()
    {
        var dischargedReg = CreateTestReg("REG001", isDischarged: true);
        _regRepo.Setup(r => r.LoadEntity(It.IsAny<IRegKey>()))
            .Returns(MayBe.From(dischargedReg));

        var act = async () => await _sut.Handle(ValidCmd(), CancellationToken.None);

        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.WithMessage("*EX-01*");
        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_RegVoided_ThrowsEX01()
    {
        var voidedReg = CreateTestReg("REG001", isVoided: true);
        _regRepo.Setup(r => r.LoadEntity(It.IsAny<IRegKey>()))
            .Returns(MayBe.From(voidedReg));

        var act = async () => await _sut.Handle(ValidCmd(), CancellationToken.None);

        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.WithMessage("*EX-01*");
        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_DokterPerujukNotFound_ThrowsException()
    {
        _ppaRepo.Setup(r => r.LoadEntity(It.IsAny<IPpaKey>()))
            .Returns(MayBe<PpaType>.None);

        var cmd = ValidCmd() with { DokterPerujukId = "DR-UNKNOWN" };
        var act = async () => await _sut.Handle(cmd, CancellationToken.None);

        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.WithMessage("*tidak ditemukan*");
        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_DokterPerujukEmpty_BypassesPpaRepoCheck()
    {
        var cmd = ValidCmd() with { DokterPerujukId = "", DokterPerujukName = "" };

        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.Should().NotBeNull();
        _ppaRepo.Verify(r => r.LoadEntity(It.IsAny<IPpaKey>()), Times.Never);
        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Once);
    }

    [Fact]
    public async Task Handle_DuplicateTestWithin24Hours_WithoutConfirmation_ThrowsEX05()
    {
        _labOrderDal.Setup(d => d.ListActiveTestsByPatientWithinHours("MR0001", 24, It.IsAny<DateTime>()))
            .Returns([
                new LabOrderActiveTestDto(
                    "ORD-PREV-01",
                    "LAB00000001",
                    "LTD0001",
                    "HB",
                    "Hemoglobin",
                    DateTime.Now.AddHours(-3),
                    (int)LabOrderStatusEnum.Ordered)
            ]);

        var cmd = ValidCmd() with { AllowDuplicateConfirmation = false };
        var act = async () => await _sut.Handle(cmd, CancellationToken.None);

        var ex = await act.Should().ThrowAsync<DuplicateLabOrderWarningException>();
        ex.WithMessage("*EX-05*");
        ex.Which.DuplicateTestNames.Should().Contain("Hemoglobin");
        ex.Which.DuplicateTestNames.Should().Contain("Tarif HB");
        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_DuplicateTestWithin24Hours_WithConfirmation_SavesSuccessfully()
    {
        _labOrderDal.Setup(d => d.ListActiveTestsByPatientWithinHours("MR0001", 24, It.IsAny<DateTime>()))
            .Returns([
                new LabOrderActiveTestDto(
                    "ORD-PREV-01",
                    "LAB00000001",
                    "LTD0001",
                    "HB",
                    "Hemoglobin",
                    DateTime.Now.AddHours(-3),
                    (int)LabOrderStatusEnum.Ordered)
            ]);

        var cmd = ValidCmd() with { AllowDuplicateConfirmation = true };
        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.Should().NotBeNull();
        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Once);
    }

    [Fact]
    public async Task Handle_EmptyRegId_ThrowsArgumentException()
    {
        var cmd = ValidCmd() with { RegId = "" };
        var act = async () => await _sut.Handle(cmd, CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>();
        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_EmptyItems_ThrowsArgumentException()
    {
        var cmd = ValidCmd() with { Items = [] };
        var act = async () => await _sut.Handle(cmd, CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Handle_WithRegPasienId_NormalizesPatientIdInSnapshotAndDalCall()
    {
        var regWithPasien = new RegModel(
            "REG001",
            new DateOnly(2026, 1, 1),
            new AuditInfoType("tester", DateTime.Now),
            AuditInfoType.Default,
            AuditInfoType.Default,
            AuditInfoType.Default,
            JenisRegEnum.RegJalan,
            new PasienReff("PASIEN-REG-01", "Pasien Dari Reg", new DateOnly(1990, 1, 1), "L"),
            TipeJaminanType.Default.ToReff(),
            PolisModel.Default.ToReff(),
            KelasType.Default.ToReff(),
            CaraMasukDkType.Default,
            RujukanType.Default.ToReff(),
            PpaType.Default.ToReff(),
            LayananType.Default.ToReff(),
            KarcisType.Default.ToReff(),
            new RegEligibilityType("-", "-", "-"),
            []);
        _regRepo.Setup(r => r.LoadEntity(It.IsAny<IRegKey>()))
            .Returns(MayBe.From(regWithPasien));

        LabOrderModel? persisted = null;
        _repo.Setup(r => r.SaveChanges(It.IsAny<LabOrderModel>()))
            .Callback<LabOrderModel>(m => persisted = m);

        var cmd = ValidCmd() with { PatientId = "FALLBACK-MR" };
        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.Should().NotBeNull();
        persisted.Should().NotBeNull();
        persisted!.Patient.PatientId.Should().Be("PASIEN-REG-01");
        _labOrderDal.Verify(d => d.ListActiveTestsByPatientWithinHours("PASIEN-REG-01", 24, It.IsAny<DateTime>()), Times.Once);
    }

    [Fact]
    public async Task Handle_TarifNotMapped_ThrowsLabTestDefinitionNotFound()
    {
        _resolution
            .Setup(r => r.ResolveByTarifItems(It.IsAny<IEnumerable<LabOrderTarifItemInput>>(), It.IsAny<LabPatientDemographics>()))
            .Throws(new InvalidOperationException("LAB_TEST_DEFINITION_NOT_FOUND: No active LabTestDefinition for TarifId 'TR-UNMAPPED'."));

        var act = async () => await _sut.Handle(ValidCmd(), CancellationToken.None);

        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.WithMessage("*LAB_TEST_DEFINITION_NOT_FOUND*");
        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_EmrOrderIdAlreadyExists_ReturnsExistingOrderWithoutCreatingNew()
    {
        var existingOrder = LabOrderTestSupport.CreateEmrOrder(
            orderNo: "LAB00000010",
            emrOrderId: "EMR-ORDER-001");

        _repo.Setup(r => r.LoadByEmrOrderId("EMR-ORDER-001"))
            .Returns(MayBe.From(existingOrder));

        var sameCmd = ValidCmd() with { Urgency = (int)LabOrderUrgencyEnum.Rutin, ClinicalNote = "" };
        var result = await _sut.Handle(sameCmd, CancellationToken.None);

        result.Should().NotBeNull();
        result.EmrOrderId.Should().Be("EMR-ORDER-001");
        result.OrderNo.Should().Be("LAB00000010");
        result.OrderId.Should().Be(existingOrder.OrderId);
        result.LabOrderStatus.Should().Be((int)LabOrderStatusEnum.Ordered);
        result.CreatedOrders.Should().NotBeNull();
        result.CreatedOrders.Should().HaveCount(1);

        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_MixedCart_AutoSplitsIntoSeparateOrders_WithProperSuffixesAndServiceTypes()
    {
        var pkItem = LabOrderTestSupport.SampleItem(
            testDefinitionId: "LTD0001",
            labTestCode: "HB",
            labTestName: "Hemoglobin",
            tarifId: "TR1") with { ServiceType = LaboratoryServiceType.ClinicalPathology };

        var paItem = LabOrderTestSupport.SampleItem(
            testDefinitionId: "LTD0002",
            labTestCode: "BIOPSI",
            labTestName: "Biopsi Jaringan",
            tarifId: "TR2",
            tubeType: VacutainerTypeEnum.None,
            specimenType: "Jaringan Biopsi",
            requiredTubeCount: 0) with { ServiceType = LaboratoryServiceType.AnatomicalPathology };

        var micItem = LabOrderTestSupport.SampleItem(
            testDefinitionId: "LTD0003",
            labTestCode: "KULTUR",
            labTestName: "Kultur Urin",
            tarifId: "TR3",
            tubeType: VacutainerTypeEnum.None,
            specimenType: "Urin Tampung",
            requiredTubeCount: 0) with { ServiceType = LaboratoryServiceType.Microbiology };

        _resolution
            .Setup(r => r.ResolveByTarifItems(It.IsAny<IEnumerable<LabOrderTarifItemInput>>(), It.IsAny<LabPatientDemographics>()))
            .Returns([
                new ResolvedLabOrderLine(pkItem, [LabOrderTestSupport.SampleComponent()]),
                new ResolvedLabOrderLine(paItem, []),
                new ResolvedLabOrderLine(micItem, [])
            ]);

        var seqCounter = 100;
        _sequencer.Setup(s => s.GetNextNoUrut("LAB")).Returns(() => ++seqCounter);

        var savedOrders = new List<LabOrderModel>();
        _repo.Setup(r => r.SaveChanges(It.IsAny<LabOrderModel>()))
            .Callback<LabOrderModel>(m => savedOrders.Add(m));

        var cmd = ValidCmd() with
        {
            Items = [
                new LabOrderTarifItemInput("TR1", "Tarif HB"),
                new LabOrderTarifItemInput("TR2", "Tarif Biopsi"),
                new LabOrderTarifItemInput("TR3", "Tarif Kultur")
            ]
        };

        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.Should().NotBeNull();
        result.EmrOrderId.Should().Be("EMR-ORDER-001");
        savedOrders.Should().HaveCount(3);
        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Exactly(3));

        // Group 1: PK
        var pkOrder = savedOrders.Single(o => o.ServiceType == LaboratoryServiceType.ClinicalPathology);
        pkOrder.EmrOrderId.Should().Be("EMR-ORDER-001-PK");
        pkOrder.OrderNo.Should().Be("LAB00000101");
        pkOrder.ClinicalNote.Should().Be("Demam berdarah tersangka");
        pkOrder.Items.Should().HaveCount(1);
        pkOrder.Items.First().TestDefinitionId.Should().Be("LTD0001");

        // Group 2: PA
        var paOrder = savedOrders.Single(o => o.ServiceType == LaboratoryServiceType.AnatomicalPathology);
        paOrder.EmrOrderId.Should().Be("EMR-ORDER-001-PA");
        paOrder.OrderNo.Should().Be("LAB00000102");
        paOrder.ClinicalNote.Should().Be("Demam berdarah tersangka");
        paOrder.Items.Should().HaveCount(1);
        paOrder.Items.First().TestDefinitionId.Should().Be("LTD0002");

        // Group 3: Micro
        var micOrder = savedOrders.Single(o => o.ServiceType == LaboratoryServiceType.Microbiology);
        micOrder.EmrOrderId.Should().Be("EMR-ORDER-001-MIC");
        micOrder.OrderNo.Should().Be("LAB00000103");
        micOrder.ClinicalNote.Should().Be("Demam berdarah tersangka");
        micOrder.Items.Should().HaveCount(1);
        micOrder.Items.First().TestDefinitionId.Should().Be("LTD0003");

        // Response validation
        result.CreatedOrders.Should().HaveCount(3);
        result.CreatedOrders!.Select(c => c.EmrOrderId).Should().BeEquivalentTo([
            "EMR-ORDER-001-PK",
            "EMR-ORDER-001-PA",
            "EMR-ORDER-001-MIC"
        ]);
        result.CreatedOrders!.Select(c => c.ServiceType).Should().BeEquivalentTo([1, 2, 3]);
    }

    [Fact]
    public async Task Handle_MixedCart_TransactionalRollback_WhenErrorOccursOnSubOrder()
    {
        var pkItem = LabOrderTestSupport.SampleItem(tarifId: "TR1") with { ServiceType = LaboratoryServiceType.ClinicalPathology };
        var paItem = LabOrderTestSupport.SampleItem(tarifId: "TR2") with { ServiceType = LaboratoryServiceType.AnatomicalPathology };

        _resolution
            .Setup(r => r.ResolveByTarifItems(It.IsAny<IEnumerable<LabOrderTarifItemInput>>(), It.IsAny<LabPatientDemographics>()))
            .Returns([
                new ResolvedLabOrderLine(pkItem, []),
                new ResolvedLabOrderLine(paItem, [])
            ]);

        var saveCallCount = 0;
        _repo.Setup(r => r.SaveChanges(It.IsAny<LabOrderModel>()))
            .Callback<LabOrderModel>(_ =>
            {
                saveCallCount++;
                if (saveCallCount == 2)
                    throw new InvalidOperationException("DB error during saving sub-order");
            });

        var act = async () => await _sut.Handle(ValidCmd(), CancellationToken.None);

        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.WithMessage("*DB error during saving sub-order*");
        saveCallCount.Should().Be(2);
    }

    [Fact]
    public async Task Handle_SplitOrdersAlreadyExist_ReturnsExistingSplitOrdersWithoutDuplicates()
    {
        var pkItem = LabOrderTestSupport.SampleItem(
            testDefinitionId: "LTD0001",
            labTestCode: "HB",
            labTestName: "Hemoglobin",
            tarifId: "TR1",
            tarifName: "Tarif HB") with
        {
            ServiceType = LaboratoryServiceType.ClinicalPathology
        };
        var paItem = LabOrderTestSupport.SampleItem(
            testDefinitionId: "LTD0002",
            labTestCode: "PA01",
            labTestName: "Biopsi PA",
            tarifId: "TR2",
            tarifName: "Tarif PA") with
        {
            ServiceType = LaboratoryServiceType.AnatomicalPathology
        };

        var existingPk = LabOrderTestSupport.CreateEmrOrder(
            orderNo: "LAB00000088",
            emrOrderId: "EMR-ORDER-001-PK",
            lines: [LabOrderTestSupport.ResolvedLine(pkItem)]);
        var existingPa = LabOrderModel.CreateFromEmr(
            "EMR-ORDER-001-PA",
            LabOrderTestSupport.EmrSnapshot(),
            [LabOrderTestSupport.ResolvedLine(paItem)],
            "LAB00000089",
            new AuditInfoType("U1", new DateTime(2026, 5, 18, 10, 0, 0)),
            serviceType: LaboratoryServiceType.AnatomicalPathology);

        _resolution
            .Setup(r => r.ResolveByTarifItems(It.IsAny<IEnumerable<LabOrderTarifItemInput>>(), It.IsAny<LabPatientDemographics>()))
            .Returns([
                new ResolvedLabOrderLine(pkItem, []),
                new ResolvedLabOrderLine(paItem, [])
            ]);

        _repo.Setup(r => r.LoadByEmrOrderId("EMR-ORDER-001"))
            .Returns(MayBe<LabOrderModel>.None);
        _repo.Setup(r => r.ListByEmrOrderIdPrefix("EMR-ORDER-001"))
            .Returns([existingPk, existingPa]);

        var sameCmd = ValidCmd() with
        {
            Items = [new("TR1", "Tarif HB"), new("TR2", "Tarif PA")],
            Urgency = (int)LabOrderUrgencyEnum.Rutin,
            ClinicalNote = ""
        };
        var result = await _sut.Handle(sameCmd, CancellationToken.None);

        result.Should().NotBeNull();
        result.EmrOrderId.Should().Be("EMR-ORDER-001");
        result.OrderNo.Should().Be("LAB00000088");
        result.OrderId.Should().Be(existingPk.OrderId);
        result.CreatedOrders.Should().HaveCount(2);
        result.CreatedOrders![0].EmrOrderId.Should().Be("EMR-ORDER-001-PK");
        result.CreatedOrders[1].EmrOrderId.Should().Be("EMR-ORDER-001-PA");

        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ExistingOrderOrdered_ItemsChanged_UpdatesOrderAndSaves()
    {
        var existingOrder = LabOrderTestSupport.CreateEmrOrder(
            orderNo: "LAB00000010",
            emrOrderId: "EMR-ORDER-001");

        var updatedItem = LabOrderTestSupport.SampleItem(
            testDefinitionId: "LTD0002",
            labTestCode: "GDP",
            labTestName: "Glukosa Puasa",
            tarifId: "TR2",
            tarifName: "Tarif GDP");

        _repo.Setup(r => r.LoadByEmrOrderId("EMR-ORDER-001"))
            .Returns(MayBe.From(existingOrder));
        _resolution
            .Setup(r => r.ResolveByTarifItems(It.IsAny<IEnumerable<LabOrderTarifItemInput>>(), It.IsAny<LabPatientDemographics>()))
            .Returns([new ResolvedLabOrderLine(updatedItem, [LabOrderTestSupport.SampleComponent()])]);

        LabOrderModel? saved = null;
        _repo.Setup(r => r.SaveChanges(It.IsAny<LabOrderModel>()))
            .Callback<LabOrderModel>(m => saved = m);

        var cmd = ValidCmd() with
        {
            Items = [new("TR2", "Tarif GDP")],
            ClinicalNote = "Kontrol gula darah",
            Urgency = (int)LabOrderUrgencyEnum.Cito
        };

        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.OrderId.Should().Be(existingOrder.OrderId);
        result.OrderNo.Should().Be("LAB00000010");
        saved.Should().NotBeNull();
        saved!.Items.Should().ContainSingle(i => i.TarifId == "TR2");
        saved.ClinicalNote.Should().Be("Kontrol gula darah");
        saved.Urgency.Should().Be(LabOrderUrgencyEnum.Cito);
        _repo.Verify(r => r.SaveChanges(existingOrder), Times.Once);
    }

    [Fact]
    public async Task Handle_ExistingOrderOrdered_ItemsChanged_ExcludesSelfFromDuplicateCheck()
    {
        var existingOrder = LabOrderTestSupport.CreateEmrOrder(
            orderNo: "LAB00000010",
            emrOrderId: "EMR-ORDER-001");

        var item1 = LabOrderTestSupport.SampleItem(tarifId: "TR1", testDefinitionId: "LTD0001", labTestCode: "HB");
        var item2 = LabOrderTestSupport.SampleItem(
            testDefinitionId: "LTD0002",
            labTestCode: "GDP",
            labTestName: "Glukosa Puasa",
            tarifId: "TR2",
            tarifName: "Tarif GDP");

        _repo.Setup(r => r.LoadByEmrOrderId("EMR-ORDER-001"))
            .Returns(MayBe.From(existingOrder));
        _resolution
            .Setup(r => r.ResolveByTarifItems(It.IsAny<IEnumerable<LabOrderTarifItemInput>>(), It.IsAny<LabPatientDemographics>()))
            .Returns([
                new ResolvedLabOrderLine(item1, []),
                new ResolvedLabOrderLine(item2, [])
            ]);

        // Active test in DB belongs to the SAME existingOrder.OrderId
        _labOrderDal.Setup(d => d.ListActiveTestsByPatientWithinHours("MR0001", 24, It.IsAny<DateTime>()))
            .Returns([new LabOrderActiveTestDto(
                existingOrder.OrderId,
                "LAB00000010",
                "LTD0001",
                "HB",
                "Hemoglobin",
                DateTime.Now.AddHours(-1),
                (int)LabOrderStatusEnum.Ordered)]);

        var cmd = ValidCmd() with
        {
            Items = [new("TR1", "Tarif HB"), new("TR2", "Tarif GDP")]
        };

        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.OrderId.Should().Be(existingOrder.OrderId);
        _repo.Verify(r => r.SaveChanges(existingOrder), Times.Once);
    }

    [Fact]
    public async Task Handle_ExistingOrderSampleCollected_ItemsSame_ReturnsIdempotentWithoutError()
    {
        var existingOrder = LabOrderTestSupport.CreateEmrOrder(
            orderNo: "LAB00000010",
            emrOrderId: "EMR-ORDER-001");
        existingOrder.LabOrderStatus = LabOrderStatusEnum.Collected;

        _repo.Setup(r => r.LoadByEmrOrderId("EMR-ORDER-001"))
            .Returns(MayBe.From(existingOrder));

        var sameCmd = ValidCmd() with { Urgency = (int)LabOrderUrgencyEnum.Rutin, ClinicalNote = "" };
        var result = await _sut.Handle(sameCmd, CancellationToken.None);

        result.OrderId.Should().Be(existingOrder.OrderId);
        result.LabOrderStatus.Should().Be((int)LabOrderStatusEnum.Collected);
        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ExistingOrderSampleCollected_ItemsChanged_ThrowsInvalidOperationException()
    {
        var existingOrder = LabOrderTestSupport.CreateEmrOrder(
            orderNo: "LAB00000010",
            emrOrderId: "EMR-ORDER-001");
        existingOrder.LabOrderStatus = LabOrderStatusEnum.Collected;

        var newItem = LabOrderTestSupport.SampleItem(
            testDefinitionId: "LTD0002",
            labTestCode: "GDP",
            labTestName: "Glukosa Puasa",
            tarifId: "TR2",
            tarifName: "Tarif GDP");

        _repo.Setup(r => r.LoadByEmrOrderId("EMR-ORDER-001"))
            .Returns(MayBe.From(existingOrder));
        _resolution
            .Setup(r => r.ResolveByTarifItems(It.IsAny<IEnumerable<LabOrderTarifItemInput>>(), It.IsAny<LabPatientDemographics>()))
            .Returns([new ResolvedLabOrderLine(newItem, [])]);

        var cmd = ValidCmd() with { Items = [new("TR2", "Tarif GDP")] };

        var act = async () => await _sut.Handle(cmd, CancellationToken.None);

        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.WithMessage("*LAB00000010*perubahan item tidak diizinkan*");
        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ExistingOrderOrdered_AddNewServiceType_CreatesSubOrderAndUpdatesExisting()
    {
        var existingPk = LabOrderTestSupport.CreateEmrOrder(
            orderNo: "LAB00000010",
            emrOrderId: "EMR-ORDER-001");
        var pkItem = LabOrderTestSupport.SampleItem(tarifId: "TR1") with { ServiceType = LaboratoryServiceType.ClinicalPathology };
        var paItem = LabOrderTestSupport.SampleItem(
            testDefinitionId: "LTD0002",
            labTestCode: "PA01",
            labTestName: "Biopsi PA",
            tarifId: "TR2",
            tarifName: "Tarif PA") with
        {
            ServiceType = LaboratoryServiceType.AnatomicalPathology
        };

        _repo.Setup(r => r.LoadByEmrOrderId("EMR-ORDER-001"))
            .Returns(MayBe.From(existingPk));
        _resolution
            .Setup(r => r.ResolveByTarifItems(It.IsAny<IEnumerable<LabOrderTarifItemInput>>(), It.IsAny<LabPatientDemographics>()))
            .Returns([
                new ResolvedLabOrderLine(pkItem, []),
                new ResolvedLabOrderLine(paItem, [])
            ]);

        var savedOrders = new List<LabOrderModel>();
        _repo.Setup(r => r.SaveChanges(It.IsAny<LabOrderModel>()))
            .Callback<LabOrderModel>(m => savedOrders.Add(m));

        var cmd = ValidCmd() with
        {
            Items = [new("TR1", "Tarif HB"), new("TR2", "Tarif PA")]
        };

        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.CreatedOrders.Should().HaveCount(2);
        savedOrders.Should().HaveCount(2);
        savedOrders.Should().Contain(o => o.OrderId == existingPk.OrderId && o.ServiceType == LaboratoryServiceType.ClinicalPathology);
        savedOrders.Should().Contain(o => o.EmrOrderId == "EMR-ORDER-001-PA" && o.ServiceType == LaboratoryServiceType.AnatomicalPathology);
    }

    [Fact]
    public async Task Handle_ExistingSplitOrdersOrdered_RemoveOneServiceType_CancelsRemovedSubOrder()
    {
        var pkItem = LabOrderTestSupport.SampleItem(tarifId: "TR1") with { ServiceType = LaboratoryServiceType.ClinicalPathology };
        var paItem = LabOrderTestSupport.SampleItem(
            testDefinitionId: "LTD0002",
            labTestCode: "PA01",
            labTestName: "Biopsi PA",
            tarifId: "TR2",
            tarifName: "Tarif PA") with
        {
            ServiceType = LaboratoryServiceType.AnatomicalPathology
        };

        var existingPk = LabOrderTestSupport.CreateEmrOrder(
            orderNo: "LAB00000088",
            emrOrderId: "EMR-ORDER-001-PK",
            lines: [LabOrderTestSupport.ResolvedLine(pkItem)]);
        var existingPa = LabOrderModel.CreateFromEmr(
            "EMR-ORDER-001-PA",
            LabOrderTestSupport.EmrSnapshot(),
            [LabOrderTestSupport.ResolvedLine(paItem)],
            "LAB00000089",
            new AuditInfoType("U1", new DateTime(2026, 5, 18, 10, 0, 0)),
            serviceType: LaboratoryServiceType.AnatomicalPathology);

        _repo.Setup(r => r.LoadByEmrOrderId("EMR-ORDER-001"))
            .Returns(MayBe<LabOrderModel>.None);
        _repo.Setup(r => r.ListByEmrOrderIdPrefix("EMR-ORDER-001"))
            .Returns([existingPk, existingPa]);
        _resolution
            .Setup(r => r.ResolveByTarifItems(It.IsAny<IEnumerable<LabOrderTarifItemInput>>(), It.IsAny<LabPatientDemographics>()))
            .Returns([new ResolvedLabOrderLine(pkItem, [])]);

        var cmd = ValidCmd() with { Items = [new("TR1", "Tarif HB")] };
        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.CreatedOrders.Should().HaveCount(1);
        result.CreatedOrders![0].OrderId.Should().Be(existingPk.OrderId);
        existingPa.LabOrderStatus.Should().Be(LabOrderStatusEnum.Cancelled);
        _repo.Verify(r => r.SaveChanges(existingPk), Times.Once);
        _repo.Verify(r => r.SaveChanges(existingPa), Times.Once);
    }
}
