using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Infrastructure.LabContext.LabResultFeature;
using Bilreg.Test.LabContext.LabOrderFeature;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.LabContext.LabResultFeature;

public class LabResultScaffoldServiceTest
{
    private readonly LabResultScaffoldService _sut = new();

    [Fact]
    public void BuildFromOrder_UsesOrderComponentSnapshots()
    {
        var component = LabOrderTestSupport.SampleComponent("MLC0002", "WBC", "Leukosit");
        var order = LabOrderTestSupport.CreateEmrOrder(lines:
            [LabOrderTestSupport.ResolvedLine(components: [component])]);

        var scaffold = _sut.BuildFromOrder(order);

        scaffold.Should().ContainSingle();
        scaffold[0].ComponentId.Should().Be("MLC0002");
        scaffold[0].ComponentCode.Should().Be("WBC");
        scaffold[0].TestDefinitionId.Should().Be("LTD0001");
    }

    [Fact]
    public void BuildCaptures_RejectsUnknownComponent()
    {
        var order = LabOrderTestSupport.CreateEmrOrder();
        var scaffold = _sut.BuildFromOrder(order);

        var act = () => _sut.BuildCaptures(scaffold, [new LabResultRecordValueDto("MLC9999", "1")]);

        act.Should().Throw<InvalidOperationException>().WithMessage("*LAB_RESULT_UNKNOWN_LINE*");
    }

    [Fact]
    public void BuildCaptures_RejectsExtraLine()
    {
        var order = LabOrderTestSupport.CreateEmrOrder();
        var scaffold = _sut.BuildFromOrder(order);

        var act = () => _sut.BuildCaptures(scaffold,
        [
            new LabResultRecordValueDto("MLC0001", "13"),
            new LabResultRecordValueDto("MLC0001", "14")
        ]);

        act.Should().Throw<InvalidOperationException>().WithMessage("*LAB_RESULT_EXTRA_LINE*");
    }

    [Fact]
    public void BuildCaptures_ForClinicalPathology_WhenZeroValuesFilled_ThrowsMinOneRequired()
    {
        var order = LabOrderTestSupport.CreateEmrOrder();
        var scaffold = _sut.BuildFromOrder(order);

        var act = () => _sut.BuildCaptures(scaffold, [new LabResultRecordValueDto("MLC0001", "")]);

        act.Should().Throw<InvalidOperationException>().WithMessage("*LAB_PARTIAL_MIN_ONE_VALUE_REQUIRED*");
    }

    [Fact]
    public void BuildCaptures_ForPa_RejectsMissingMandatoryValue()
    {
        var paItem = LabOrderItemModel.Create(
            "LTD004E", "LAB0216001", "PAP SMEAR", "TR4", "T-PAP", "PAP SMEAR",
            VacutainerTypeEnum.None, "Cytology", 1,
            serviceType: LaboratoryServiceType.AnatomicalPathology,
            disciplineId: "DISC-PAS");
        var paLine = LabOrderTestSupport.ResolvedLine(paItem, components: [LabOrderTestSupport.SampleComponent("MLC0001", "PA_COMP", "PA Comp", LabResultTypeEnum.Text, isMandatory: true)]);
        var order = LabOrderTestSupport.CreateEmrOrder(lines: [paLine]);
        var scaffold = _sut.BuildFromOrder(order);

        var act = () => _sut.BuildCaptures(
            scaffold,
            [new LabResultRecordValueDto("MLC0001", "")],
            serviceType: LaboratoryServiceType.AnatomicalPathology);

        act.Should().Throw<InvalidOperationException>().WithMessage("*LAB_MANDATORY_COMPONENT_MISSING*");
    }

    [Fact]
    public void BuildCaptures_AppliesValidValuesToFullScaffold()
    {
        var order = LabOrderTestSupport.CreateEmrOrder();
        var scaffold = _sut.BuildFromOrder(order);

        var captures = _sut.BuildCaptures(scaffold, [new LabResultRecordValueDto("MLC0001", "13.2")]);

        captures.Should().ContainSingle();
        captures[0].ComponentId.Should().Be("MLC0001");
        captures[0].NumericValue.Should().Be(13.2m);
        captures[0].ComponentName.Should().Be("Hemoglobin");
    }

    [Fact]
    public void BuildCaptures_ResolvesByComponentCodeWhenComponentIdMatchesCode()
    {
        var order = LabOrderTestSupport.CreateEmrOrder();
        var scaffold = _sut.BuildFromOrder(order);

        var captures = _sut.BuildCaptures(scaffold, [new LabResultRecordValueDto("HB", "14.5")]);

        captures.Should().ContainSingle();
        captures[0].ComponentId.Should().Be("MLC0001");
        captures[0].ComponentCode.Should().Be("HB");
        captures[0].NumericValue.Should().Be(14.5m);
    }

    [Fact]
    public void BuildFromOrder_ForAnatomicalPathology_SynthesizesPaScaffold()
    {
        var paItem = LabOrderItemModel.Create(
            "LTD004E", "LAB0216001", "PAP SMEAR", "TR4", "T-PAP", "PAP SMEAR",
            VacutainerTypeEnum.None, "Cytology", 1,
            serviceType: LaboratoryServiceType.AnatomicalPathology,
            disciplineId: "DISC-PAS");
        var paLine = LabOrderTestSupport.ResolvedLine(paItem, components: [LabOrderTestSupport.SampleComponent("MLC000C", "REMARK", "Remark", LabResultTypeEnum.Narrative)]);
        var order = LabOrderTestSupport.CreateEmrOrder(lines: [paLine]);

        var scaffold = _sut.BuildFromOrder(order);

        scaffold.Select(s => s.ComponentCode).Should().Contain([
            "PA_REG_NO",
            "PA_SLIDE_NO",
            "PA_SPECIMEN_SITE",
            "PA_MACROSCOPIC",
            "PA_SPECIMEN_ADEQUACY",
            "PA_MICROSCOPIC",
            "PA_CONCLUSION",
            "PA_RECOMMENDATION",
            "PA_SNOMED",
            "REMARK"
        ]);
    }

    [Fact]
    public void BuildFromOrder_ForMicrobiology_SynthesizesMicroScaffold()
    {
        var microItem = LabOrderItemModel.Create(
            "LTD003C", "LAB0116002", "SEKRET 1X", "TR3", "T-MIK", "SEKRET 1X",
            VacutainerTypeEnum.None, "Swab", 1,
            serviceType: LaboratoryServiceType.Microbiology,
            disciplineId: "DISC-MIK");
        var microLine = LabOrderTestSupport.ResolvedLine(microItem, components: [LabOrderTestSupport.SampleComponent("MLC00A2", "GRAM_STN", "Gram Stain Result", LabResultTypeEnum.Text)]);
        var order = LabOrderTestSupport.CreateEmrOrder(lines: [microLine]);

        var scaffold = _sut.BuildFromOrder(order);

        scaffold.Select(s => s.ComponentCode).Should().Contain([
            "MIC_DIRECT_SMEAR",
            "MIC_GROWTH_STATUS",
            "MIC_COLONY_COUNT",
            "MIC_ISOLATED_ORGANISM",
            "GRAM_STN"
        ]);
    }

    [Fact]
    public void BuildCaptures_WithExplicitItems_ForPa_CapturesSubmittedFieldsOnly()
    {
        var paItem = LabOrderItemModel.Create(
            "LTD004E", "LAB0216001", "PAP SMEAR", "TR4", "T-PAP", "PAP SMEAR",
            VacutainerTypeEnum.None, "Cytology", 1,
            serviceType: LaboratoryServiceType.AnatomicalPathology,
            disciplineId: "DISC-PAS");
        var paLine = LabOrderTestSupport.ResolvedLine(paItem, components: [LabOrderTestSupport.SampleComponent("MLC000C", "REMARK", "Remark", LabResultTypeEnum.Narrative)]);
        var order = LabOrderTestSupport.CreateEmrOrder(lines: [paLine]);
        var scaffold = _sut.BuildFromOrder(order);

        var explicitItems = new List<LabResultRecordItemInputDto>
        {
            new(TestId: "LTD004E", TestName: "PAP SMEAR", ComponentCode: "PA_REG_NO", ComponentName: "Nomor Registrasi PA", ResultType: 2, TextValue: "S.26.0052"),
            new(TestId: "LTD004E", TestName: "PAP SMEAR", ComponentCode: "PA_SLIDE_NO", ComponentName: "Nomor Sediaan / Slide", ResultType: 2, TextValue: "A1, A2, B1"),
            new(TestId: "LTD004E", TestName: "PAP SMEAR", ComponentCode: "PA_SPECIMEN_SITE", ComponentName: "Asal / Lokasi Jaringan", ResultType: 2, TextValue: "Darah"),
            new(TestId: "LTD004E", TestName: "PAP SMEAR", ComponentCode: "PA_SPECIMEN_ADEQUACY", ComponentName: "Kecukupan Sediaan (Adekuasi)", ResultType: 4, NarrativeValue: "Sediaan adekuat."),
            new(TestId: "LTD004E", TestName: "PAP SMEAR", ComponentCode: "PA_MICROSCOPIC", ComponentName: "Pemeriksaan Mikroskopis", ResultType: 4, NarrativeValue: "Sel epitel skuamosa berinti normal."),
            new(TestId: "LTD004E", TestName: "PAP SMEAR", ComponentCode: "PA_CONCLUSION", ComponentName: "Kesimpulan / Diagnosis Patologi", ResultType: 4, NarrativeValue: "FIBROADENOMA MAMMAE (FAM)."),
            new(TestId: "LTD004E", TestName: "PAP SMEAR", ComponentCode: "PA_SNOMED", ComponentName: "Kode Morfologi (ICD-O / SNOMED)", ResultType: 2, TextValue: "M-9010/0")
        };

        var captures = _sut.BuildCaptures(scaffold, [], explicitItems);

        captures.Should().HaveCount(7);
        captures.Select(c => c.ComponentCode).Should().Equal([
            "PA_REG_NO",
            "PA_SLIDE_NO",
            "PA_SPECIMEN_SITE",
            "PA_SPECIMEN_ADEQUACY",
            "PA_MICROSCOPIC",
            "PA_CONCLUSION",
            "PA_SNOMED"
        ]);
        captures.First(c => c.ComponentCode == "PA_REG_NO").TextValue.Should().Be("S.26.0052");
        captures.First(c => c.ComponentCode == "PA_SLIDE_NO").TextValue.Should().Be("A1, A2, B1");
        captures.First(c => c.ComponentCode == "PA_CONCLUSION").NarrativeValue.Should().Be("FIBROADENOMA MAMMAE (FAM).");
    }

    [Fact]
    public void BuildCaptures_WithExplicitItems_ForMicrobiology_SupportsDynamicAstRows()
    {
        var microItem = LabOrderItemModel.Create(
            "LTD003C", "LAB0116002", "SEKRET 1X", "TR3", "T-MIK", "SEKRET 1X",
            VacutainerTypeEnum.None, "Swab", 1,
            serviceType: LaboratoryServiceType.Microbiology,
            disciplineId: "DISC-MIK");
        var microLine = LabOrderTestSupport.ResolvedLine(microItem, components: [LabOrderTestSupport.SampleComponent("MLC00A2", "GRAM_STN", "Gram Stain Result", LabResultTypeEnum.Text)]);
        var order = LabOrderTestSupport.CreateEmrOrder(lines: [microLine]);
        var scaffold = _sut.BuildFromOrder(order);

        var explicitItems = new List<LabResultRecordItemInputDto>
        {
            new(TestId: "LTD003C", TestName: "SEKRET 1X", ComponentCode: "MIC_DIRECT_SMEAR", ComponentName: "Pemeriksaan Mikroskopis Langsung", ResultType: 2, TextValue: "Bacil gram negatif"),
            new(TestId: "LTD003C", TestName: "SEKRET 1X", ComponentCode: "MIC_GROWTH_STATUS", ComponentName: "Pertumbuhan Kuman", ResultType: 3, OptionValue: "Ada Pertumbuhan", NumericValue: 1),
            new(TestId: "LTD003C", TestName: "SEKRET 1X", ComponentCode: "AST_1", ComponentName: "AST: Amikacin", ResultType: 3, OptionValue: "S", TextValue: "MIC: <= 1"),
            new(TestId: "LTD003C", TestName: "SEKRET 1X", ComponentCode: "AST_2", ComponentName: "AST: Meropenem", ResultType: 3, OptionValue: "S", TextValue: "MIC: <= 0.25")
        };

        var captures = _sut.BuildCaptures(scaffold, [], explicitItems);

        captures.Should().HaveCount(4);
        captures.Select(c => c.ComponentCode).Should().Contain(["MIC_DIRECT_SMEAR", "MIC_GROWTH_STATUS", "AST_1", "AST_2"]);
        var ast1 = captures.First(c => c.ComponentCode == "AST_1");
        ast1.ComponentName.Should().Be("AST: Amikacin");
        ast1.OptionValue.Should().Be("S");
        ast1.TextValue.Should().Be("MIC: <= 1");
    }

    [Fact]
    public void BuildCaptures_WithExplicitItems_WhenOrderHasMultipleTestsSharingComponent_CapturesCorrectValuesWithoutDuplicateKeyException()
    {
        // Test 1: Hemoglobin standalone (LTD0016)
        var itemHb = LabOrderItemModel.Create(
            "LTD0016", "LAB0103002", "HEMOGLOBIN (Hb.)", "TR1", "T-HB", "HEMOGLOBIN (Hb.)",
            VacutainerTypeEnum.Edta, "Darah", 1);
        var lineHb = LabOrderTestSupport.ResolvedLine(itemHb, components:
            [LabOrderTestSupport.SampleComponent("MLC0001", "HB", "Hemoglobin", LabResultTypeEnum.Numeric)]);

        // Test 2: CBC panel which also contains Hemoglobin (LTD004B)
        var itemCbc = LabOrderItemModel.Create(
            "LTD004B", "LAB0221005", "CBC", "TR2", "T-CBC", "CBC",
            VacutainerTypeEnum.Edta, "Darah", 1);
        var lineCbc = LabOrderTestSupport.ResolvedLine(itemCbc, components:
        [
            LabOrderTestSupport.SampleComponent("MLC0001", "HB", "Hemoglobin", LabResultTypeEnum.Numeric),
            LabOrderTestSupport.SampleComponent("MLC000D", "HCT", "Hematocrit", LabResultTypeEnum.Numeric),
            LabOrderTestSupport.SampleComponent("MLC0004", "PLT", "Platelet", LabResultTypeEnum.Numeric)
        ]);

        var order = LabOrderTestSupport.CreateEmrOrder(lines: [lineHb, lineCbc]);
        var scaffold = _sut.BuildFromOrder(order);

        // Scaffold should have 4 lines, two of which have ComponentId MLC0001 / Code HB
        scaffold.Should().HaveCount(4);
        scaffold.Count(s => s.ComponentId == "MLC0001").Should().Be(2);

        var explicitItems = new List<LabResultRecordItemInputDto>
        {
            new(TestId: "LTD0016", TestName: "HEMOGLOBIN (Hb.)", ComponentCode: "HB", ComponentName: "Hemoglobin", ResultType: 1, NumericValue: 18m),
            new(TestId: "LTD004B", TestName: "CBC", ComponentCode: "HB", ComponentName: "Hemoglobin", ResultType: 1, NumericValue: 16m),
            new(TestId: "LTD004B", TestName: "CBC", ComponentCode: "HCT", ComponentName: "Hematocrit", ResultType: 1, NumericValue: 41m),
            new(TestId: "LTD004B", TestName: "CBC", ComponentCode: "PLT", ComponentName: "Platelet", ResultType: 1, NumericValue: 200m)
        };

        var captures = _sut.BuildCaptures(scaffold, [], explicitItems);

        captures.Should().HaveCount(4);
        var hbStandalone = captures.First(c => c.TestId == "LTD0016" && c.ComponentCode == "HB");
        hbStandalone.NumericValue.Should().Be(18m);

        var hbCbc = captures.First(c => c.TestId == "LTD004B" && c.ComponentCode == "HB");
        hbCbc.NumericValue.Should().Be(16m);

        var hctCbc = captures.First(c => c.TestId == "LTD004B" && c.ComponentCode == "HCT");
        hctCbc.NumericValue.Should().Be(41m);
    }

    [Fact]
    public void BuildCaptures_ForClinicalPathology_AllowsPartialValuesAndMarksEmptyItemsAsNotFilled()
    {
        var compHb = LabOrderTestSupport.SampleComponent("MLC0001", "HB", "Hemoglobin", LabResultTypeEnum.Numeric, isMandatory: true);
        var compWbc = LabOrderTestSupport.SampleComponent("MLC0002", "WBC", "Leukosit", LabResultTypeEnum.Numeric, isMandatory: true);
        var order = LabOrderTestSupport.CreateEmrOrder(lines:
            [LabOrderTestSupport.ResolvedLine(components: [compHb, compWbc])]);
        var scaffold = _sut.BuildFromOrder(order);

        var captures = _sut.BuildCaptures(
            scaffold,
            [new LabResultRecordValueDto("MLC0001", "13.5")],
            serviceType: LaboratoryServiceType.ClinicalPathology);

        captures.Should().HaveCount(2);
        captures[0].ComponentId.Should().Be("MLC0001");
        captures[0].IsValueFilled.Should().BeTrue();
        captures[0].NumericValue.Should().Be(13.5m);

        captures[1].ComponentId.Should().Be("MLC0002");
        captures[1].IsValueFilled.Should().BeFalse();
        captures[1].NumericValue.Should().Be(0m);
    }

    [Fact]
    public void BuildCaptures_ForClinicalPathology_NumericZeroIsMarkedAsFilled()
    {
        var order = LabOrderTestSupport.CreateEmrOrder();
        var scaffold = _sut.BuildFromOrder(order);

        var captures = _sut.BuildCaptures(
            scaffold,
            [new LabResultRecordValueDto("MLC0001", "0")],
            serviceType: LaboratoryServiceType.ClinicalPathology);

        captures.Should().ContainSingle();
        captures[0].IsValueFilled.Should().BeTrue();
        captures[0].NumericValue.Should().Be(0m);
    }

    [Fact]
    public void BuildCaptures_WithExplicitItems_ForClinicalPathology_AllowsPartialAndTreatsZeroAsFilled()
    {
        var compHb = LabOrderTestSupport.SampleComponent("MLC0001", "HB", "Hemoglobin", LabResultTypeEnum.Numeric, isMandatory: true);
        var compWbc = LabOrderTestSupport.SampleComponent("MLC0002", "WBC", "Leukosit", LabResultTypeEnum.Numeric, isMandatory: true);
        var order = LabOrderTestSupport.CreateEmrOrder(lines:
            [LabOrderTestSupport.ResolvedLine(components: [compHb, compWbc])]);
        var scaffold = _sut.BuildFromOrder(order);

        var explicitItems = new List<LabResultRecordItemInputDto>
        {
            new(TestId: "LTD0001", ComponentCode: "HB", ResultType: 1, NumericValue: 0m)
        };

        var captures = _sut.BuildCaptures(
            scaffold,
            [],
            explicitItems,
            LaboratoryServiceType.ClinicalPathology);

        captures.Should().HaveCount(2);
        captures[0].ComponentId.Should().Be("MLC0001");
        captures[0].IsValueFilled.Should().BeTrue();
        captures[0].NumericValue.Should().Be(0m);

        captures[1].ComponentId.Should().Be("MLC0002");
        captures[1].IsValueFilled.Should().BeFalse();
    }

    [Fact]
    public void BuildFromOrder_And_BuildCaptures_PropagateStructuredReferenceRangeBounds()
    {
        var item = LabOrderTestSupport.SampleItem("LTD001", "HB", "Hemoglobin");
        var comp = new LabOrderItemComponentModel(
            1, 1, "MLC0001", "HB", "Hemoglobin", (int)LabResultTypeEnum.Numeric,
            "g/dL", "13.0 - 17.0", 1, true,
            RefRangeLow: 13.0m, RefRangeHigh: 17.0m, CritLow: 7.0m, CritHigh: 20.0m);
        var order = LabOrderTestSupport.CreateEmrOrder(lines: [LabOrderTestSupport.ResolvedLine(item, [comp])]);

        var scaffold = _sut.BuildFromOrder(order);

        scaffold.Should().ContainSingle();
        scaffold[0].RefRangeLow.Should().Be(13.0m);
        scaffold[0].RefRangeHigh.Should().Be(17.0m);
        scaffold[0].CritLow.Should().Be(7.0m);
        scaffold[0].CritHigh.Should().Be(20.0m);

        var captures = _sut.BuildCaptures(
            scaffold,
            [new LabResultRecordValueDto("MLC0001", "6.5")]);

        captures.Should().ContainSingle();
        captures[0].RefRangeLow.Should().Be(13.0m);
        captures[0].RefRangeHigh.Should().Be(17.0m);
        captures[0].CritLow.Should().Be(7.0m);
        captures[0].CritHigh.Should().Be(20.0m);
    }
}
