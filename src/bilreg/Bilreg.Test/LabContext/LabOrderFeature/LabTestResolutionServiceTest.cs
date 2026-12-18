using Bilreg.Application.LabContext.LabComponentMasterFeature;
using Bilreg.Application.LabContext.LabMasterFeature;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Application.LabContext.LabTestDefinitionFeature;
using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabMasterFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Domain.LabContext.LabTestDefinitionFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Infrastructure.LabContext.LabOrderFeature;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.LabContext.LabOrderFeature;

public class LabTestResolutionServiceTest
{
    private readonly Mock<ILabTestDefinitionRepo> _definitionRepo = new();
    private readonly Mock<ILabComponentMasterRepo> _componentMasterRepo = new();
    private readonly Mock<ILabDisciplineRepo> _disciplineRepo = new();
    private readonly Mock<ILabTestGroupRepo> _testGroupRepo = new();
    private readonly LabTestResolutionService _sut;

    public LabTestResolutionServiceTest()
    {
        _sut = new LabTestResolutionService(
            _definitionRepo.Object,
            _componentMasterRepo.Object,
            _disciplineRepo.Object,
            _testGroupRepo.Object);
    }

    [Fact]
    public void ResolveByTarifItems_ActiveDefinition_ReturnsItemAndComponents()
    {
        var definition = new LabTestDefinitionModel(
            "LTD0001",
            "TR1",
            "T-HB",
            "Tarif HB",
            "HB",
            "Hemoglobin",
            "Blood",
            VacutainerTypeEnum.Edta,
            true,
            AuditTrailType.Create("U1", DateTime.Now),
            [new LabTestComponentModel(1, "MLC0001", "12-16", false, true)],
            LaboratoryServiceType.ClinicalPathology,
            "DISC-HEM",
            "GRP-RUT");

        _definitionRepo.Setup(r => r.LoadActiveByTarifId("TR1")).Returns(MayBe.From(definition));
        _componentMasterRepo
            .Setup(r => r.LoadEntity(It.IsAny<ILabComponentMasterKey>()))
            .Returns(MayBe.From(new LabComponentMasterModel(
                "MLC0001", null, "HB", "Hemoglobin", LabResultTypeEnum.Numeric, "g/dL", true, true)));
        _disciplineRepo
            .Setup(r => r.LoadEntity(It.Is<ILabDisciplineKey>(k => k.DisciplineId == "DISC-HEM")))
            .Returns(MayBe.From(LabDisciplineModel.Create("DISC-HEM", "Hematologi", "U1")));
        _testGroupRepo
            .Setup(r => r.LoadEntity(It.Is<ILabTestGroupKey>(k => k.TestGroupId == "GRP-RUT")))
            .Returns(MayBe.From(LabTestGroupModel.Create("GRP-RUT", "Darah Rutin", "U1")));

        var lines = _sut.ResolveByTarifItems([new LabOrderTarifItemInput("TR1", null)]);

        lines.Should().HaveCount(1);
        lines[0].Item.TestDefinitionId.Should().Be("LTD0001");
        lines[0].Item.LabTestCode.Should().Be("HB");
        lines[0].Item.ServiceType.Should().Be(LaboratoryServiceType.ClinicalPathology);
        lines[0].Item.DisciplineId.Should().Be("DISC-HEM");
        lines[0].Item.DisciplineName.Should().Be("Hematologi");
        lines[0].Item.TestGroupId.Should().Be("GRP-RUT");
        lines[0].Item.TestGroupName.Should().Be("Darah Rutin");
        lines[0].Item.RequiredTubeCount.Should().Be(1);
        lines[0].Components.Should().HaveCount(1);
        lines[0].Components[0].ComponentId.Should().Be("MLC0001");
    }

    [Fact]
    public void ResolveByTarifItems_NonBloodVacutainerNone_SetsRequiredTubeCountZero()
    {
        var definition = new LabTestDefinitionModel(
            "LTD0002",
            "TR-PA",
            "T-PA",
            "Tarif Biopsi",
            "PA-BIO",
            "Biopsi Jaringan Kecil",
            "Jaringan",
            VacutainerTypeEnum.None,
            true,
            AuditTrailType.Create("U1", DateTime.Now),
            [new LabTestComponentModel(1, "MLC0001", "", false, true)],
            LaboratoryServiceType.AnatomicalPathology,
            "DISC-PAH",
            "GRP-BIO");

        _definitionRepo.Setup(r => r.LoadActiveByTarifId("TR-PA")).Returns(MayBe.From(definition));
        _componentMasterRepo
            .Setup(r => r.LoadEntity(It.IsAny<ILabComponentMasterKey>()))
            .Returns(MayBe.From(new LabComponentMasterModel(
                "MLC0001", null, "BIO", "Biopsi", LabResultTypeEnum.Narrative, "", true, true)));
        _disciplineRepo
            .Setup(r => r.LoadEntity(It.Is<ILabDisciplineKey>(k => k.DisciplineId == "DISC-PAH")))
            .Returns(MayBe.From(LabDisciplineModel.Create("DISC-PAH", "Histopatologi", "U1")));
        _testGroupRepo
            .Setup(r => r.LoadEntity(It.Is<ILabTestGroupKey>(k => k.TestGroupId == "GRP-BIO")))
            .Returns(MayBe.From(LabTestGroupModel.Create("GRP-BIO", "Biopsi Jaringan", "U1")));

        var lines = _sut.ResolveByTarifItems([new LabOrderTarifItemInput("TR-PA", null)]);

        lines.Should().HaveCount(1);
        lines[0].Item.RequiredTubeCount.Should().Be(0);
        lines[0].Item.ServiceType.Should().Be(LaboratoryServiceType.AnatomicalPathology);
        lines[0].Item.DisciplineId.Should().Be("DISC-PAH");
        lines[0].Item.DisciplineName.Should().Be("Histopatologi");
        lines[0].Item.TestGroupId.Should().Be("GRP-BIO");
        lines[0].Item.TestGroupName.Should().Be("Biopsi Jaringan");
    }

    [Fact]
    public void ResolveByTarifItems_WhenClassificationMasterNotFound_LeavesNamesEmpty()
    {
        var definition = new LabTestDefinitionModel(
            "LTD0003",
            "TR-MIC",
            "T-MIC",
            "Tarif Kultur",
            "MIC-KLT",
            "Kultur Urin",
            "Urin",
            VacutainerTypeEnum.None,
            true,
            AuditTrailType.Create("U1", DateTime.Now),
            [new LabTestComponentModel(1, "MLC0001", "", false, true)],
            LaboratoryServiceType.Microbiology,
            "DISC-UNKNOWN",
            "GRP-UNKNOWN");

        _definitionRepo.Setup(r => r.LoadActiveByTarifId("TR-MIC")).Returns(MayBe.From(definition));
        _componentMasterRepo
            .Setup(r => r.LoadEntity(It.IsAny<ILabComponentMasterKey>()))
            .Returns(MayBe.From(new LabComponentMasterModel(
                "MLC0001", null, "KLT", "Kultur", LabResultTypeEnum.Narrative, "", true, true)));
        _disciplineRepo
            .Setup(r => r.LoadEntity(It.IsAny<ILabDisciplineKey>()))
            .Returns(MayBe<LabDisciplineModel>.None);
        _testGroupRepo
            .Setup(r => r.LoadEntity(It.IsAny<ILabTestGroupKey>()))
            .Returns(MayBe<LabTestGroupModel>.None);

        var lines = _sut.ResolveByTarifItems([new LabOrderTarifItemInput("TR-MIC", null)]);

        lines.Should().HaveCount(1);
        lines[0].Item.RequiredTubeCount.Should().Be(0);
        lines[0].Item.ServiceType.Should().Be(LaboratoryServiceType.Microbiology);
        lines[0].Item.DisciplineId.Should().Be("DISC-UNKNOWN");
        lines[0].Item.DisciplineName.Should().BeEmpty();
        lines[0].Item.TestGroupId.Should().Be("GRP-UNKNOWN");
        lines[0].Item.TestGroupName.Should().BeEmpty();
    }

    [Fact]
    public void ResolveByTarifItems_NoDefinition_ThrowsNotFound()
    {
        _definitionRepo.Setup(r => r.LoadActiveByTarifId("TR-MISS")).Returns(MayBe<LabTestDefinitionModel>.None);
        _definitionRepo
            .Setup(r => r.ListData(It.IsAny<LabTestDefinitionListFilter>()))
            .Returns([]);

        var act = () => _sut.ResolveByTarifItems([new LabOrderTarifItemInput("TR-MISS", null)]);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*LAB_TEST_DEFINITION_NOT_FOUND*");
    }

    [Fact]
    public void ResolveByTarifItems_InactiveComponent_Throws()
    {
        var definition = new LabTestDefinitionModel(
            "LTD0001",
            "TR1",
            "T-HB",
            "Tarif HB",
            "HB",
            "Hemoglobin",
            "Blood",
            VacutainerTypeEnum.Edta,
            true,
            AuditTrailType.Create("U1", DateTime.Now),
            [new LabTestComponentModel(1, "MLC0001", "", false, true)]);

        _definitionRepo.Setup(r => r.LoadActiveByTarifId("TR1")).Returns(MayBe.From(definition));
        _componentMasterRepo
            .Setup(r => r.LoadEntity(It.IsAny<ILabComponentMasterKey>()))
            .Returns(MayBe.From(new LabComponentMasterModel(
                "MLC0001", null, "HB", "Hemoglobin", LabResultTypeEnum.Numeric, "g/dL", true, false)));

        var act = () => _sut.ResolveByTarifItems([new LabOrderTarifItemInput("TR1", null)]);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*LAB_COMPONENT_INACTIVE*");
    }

    [Fact]
    public void ResolveByTarifItems_SnapshotsLoincAndSnomedSpecimenFromDefinitionAndMaster()
    {
        var definition = new LabTestDefinitionModel(
            "LTD0001",
            "TR1",
            "T-HB",
            "Tarif HB",
            "HB",
            "Hemoglobin",
            "Blood",
            VacutainerTypeEnum.Edta,
            true,
            AuditTrailType.Create("U1", DateTime.Now),
            [new LabTestComponentModel(1, "MLC0001", "12-16", false, true)],
            LaboratoryServiceType.ClinicalPathology,
            "DISC-HEM",
            "GRP-RUT",
            specimenId: "SPC001",
            snomedSpecimenCode: "119297000");

        _definitionRepo.Setup(r => r.LoadActiveByTarifId("TR1")).Returns(MayBe.From(definition));
        _componentMasterRepo
            .Setup(r => r.LoadEntity(It.IsAny<ILabComponentMasterKey>()))
            .Returns(MayBe.From(new LabComponentMasterModel(
                "MLC0001",
                "718-7",
                "HB",
                "Hemoglobin",
                LabResultTypeEnum.Numeric,
                "g/dL",
                true,
                true,
                loincScale: LoincScaleEnum.Quantitative)));

        var lines = _sut.ResolveByTarifItems([new LabOrderTarifItemInput("TR1", null)]);

        lines.Should().HaveCount(1);
        lines[0].Item.SpecimenId.Should().Be("SPC001");
        lines[0].Item.SnomedSpecimenCode.Should().Be("119297000");
        lines[0].Components.Should().HaveCount(1);
        lines[0].Components[0].LoincCode.Should().Be("718-7");
        lines[0].Components[0].LoincScale.Should().Be(LoincScaleEnum.Quantitative);
    }

    [Fact]
    public void ResolveByTarifItems_WhenDefinitionHasSpecimenIdWithoutSnomed_ResolvesFromSpecimenMasterRepo()
    {
        var specimenMasterRepo = new Mock<ILabSpecimenMasterRepo>();
        specimenMasterRepo
            .Setup(r => r.LoadEntity(It.Is<ILabSpecimenKey>(k => k.SpecimenId == "SPC002")))
            .Returns(MayBe.From(LabSpecimenMasterModel.Create("SPC002", "SERUM", "Serum", "119364003", true, "U1", DateTime.Now)));

        var sut = new LabTestResolutionService(
            _definitionRepo.Object,
            _componentMasterRepo.Object,
            _disciplineRepo.Object,
            _testGroupRepo.Object,
            specimenMasterRepo.Object);

        var definition = new LabTestDefinitionModel(
            "LTD0003",
            "TR-GLU",
            "T-GLU",
            "Tarif Glukosa",
            "GLU",
            "Glukosa",
            "Serum",
            VacutainerTypeEnum.Edta,
            true,
            AuditTrailType.Create("U1", DateTime.Now),
            [new LabTestComponentModel(1, "MLC0002", "70-100", false, true)],
            specimenId: "SPC002",
            snomedSpecimenCode: null);

        _definitionRepo.Setup(r => r.LoadActiveByTarifId("TR-GLU")).Returns(MayBe.From(definition));
        _componentMasterRepo
            .Setup(r => r.LoadEntity(It.IsAny<ILabComponentMasterKey>()))
            .Returns(MayBe.From(new LabComponentMasterModel(
                "MLC0002",
                "2345-7",
                "GLU",
                "Glukosa",
                LabResultTypeEnum.Numeric,
                "mg/dL",
                true,
                true,
                loincScale: LoincScaleEnum.Quantitative)));

        var lines = sut.ResolveByTarifItems([new LabOrderTarifItemInput("TR-GLU", null)]);

        lines.Should().HaveCount(1);
        lines[0].Item.SpecimenId.Should().Be("SPC002");
        lines[0].Item.SnomedSpecimenCode.Should().Be("119364003");
        lines[0].Components[0].LoincCode.Should().Be("2345-7");
        lines[0].Components[0].LoincScale.Should().Be(LoincScaleEnum.Quantitative);
    }

    [Fact]
    public void ResolveByTarifItems_WithDemographics_ResolvesGenderAndAgeSpecificReferenceRangeAndCriticalBounds()
    {
        var definition = new LabTestDefinitionModel(
            "LTD0001",
            "TR1",
            "T-HB",
            "Tarif HB",
            "HB",
            "Hemoglobin",
            "Blood",
            VacutainerTypeEnum.Edta,
            true,
            AuditTrailType.Create("U1", DateTime.Now),
            [new LabTestComponentModel(1, "MLC0001", "", false, true)]);

        var master = new LabComponentMasterModel(
            "MLC0001",
            "718-7",
            "HB",
            "Hemoglobin",
            LabResultTypeEnum.Numeric,
            "g/dL",
            true,
            true,
            referenceRanges:
            [
                new LabReferenceRangeRuleModel(1, LabReferenceGenderEnum.Any, LabAgeUnitEnum.Day, 0m, 28m, 14.0m, 24.0m, 10.0m, 26.0m, "14.0 - 24.0"),
                new LabReferenceRangeRuleModel(2, LabReferenceGenderEnum.Male, LabAgeUnitEnum.Year, 12m, null, 13.0m, 17.0m, 7.0m, 20.0m, "13.0 - 17.0"),
                new LabReferenceRangeRuleModel(3, LabReferenceGenderEnum.Female, LabAgeUnitEnum.Year, 12m, null, 12.0m, 15.0m, 7.0m, 20.0m, "12.0 - 15.0")
            ]);

        _definitionRepo.Setup(r => r.LoadActiveByTarifId("TR1")).Returns(MayBe.From(definition));
        _componentMasterRepo.Setup(r => r.LoadEntity(It.IsAny<ILabComponentMasterKey>())).Returns(MayBe.From(master));

        var orderTs = new DateTime(2026, 6, 1, 10, 0, 0);

        var maleAdult = _sut.ResolveByTarifItems(
            [new LabOrderTarifItemInput("TR1", null)],
            new LabPatientDemographics("L", new DateTime(1995, 1, 1), orderTs));
        maleAdult[0].Components[0].ReferenceRangeText.Should().Be("13.0 - 17.0");
        maleAdult[0].Components[0].RefRangeLow.Should().Be(13.0m);
        maleAdult[0].Components[0].RefRangeHigh.Should().Be(17.0m);
        maleAdult[0].Components[0].CritLow.Should().Be(7.0m);
        maleAdult[0].Components[0].CritHigh.Should().Be(20.0m);

        var femaleAdult = _sut.ResolveByTarifItems(
            [new LabOrderTarifItemInput("TR1", null)],
            new LabPatientDemographics("P", new DateTime(1995, 1, 1), orderTs));
        femaleAdult[0].Components[0].ReferenceRangeText.Should().Be("12.0 - 15.0");
        femaleAdult[0].Components[0].RefRangeLow.Should().Be(12.0m);
        femaleAdult[0].Components[0].RefRangeHigh.Should().Be(15.0m);

        var newborn = _sut.ResolveByTarifItems(
            [new LabOrderTarifItemInput("TR1", null)],
            new LabPatientDemographics("L", orderTs.Date, orderTs));
        newborn[0].Components[0].ReferenceRangeText.Should().Be("14.0 - 24.0");
        newborn[0].Components[0].RefRangeLow.Should().Be(14.0m);
        newborn[0].Components[0].RefRangeHigh.Should().Be(24.0m);
        newborn[0].Components[0].CritLow.Should().Be(10.0m);
        newborn[0].Components[0].CritHigh.Should().Be(26.0m);
    }
}
