using Bilreg.Application.LabContext.LabComponentMasterFeature;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Application.LabContext.LabResultFeature.UseCases;
using Bilreg.Application.Shared;
using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Infrastructure.LabContext.LabResultFeature;
using Bilreg.Test.LabContext.LabOrderFeature;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.LabContext.LabResultFeature;

public class LabResultTerminologyTest
{
    [Theory]
    [InlineData(LabResultFlagEnum.Normal, 14.0, "12-16", "N")]
    [InlineData(LabResultFlagEnum.Low, 10.0, "12-16", "L")]
    [InlineData(LabResultFlagEnum.High, 18.0, "12-16", "H")]
    [InlineData(LabResultFlagEnum.Critical, 5.0, "12-16", "LL")]
    [InlineData(LabResultFlagEnum.Critical, 25.0, "12-16", "HH")]
    [InlineData(LabResultFlagEnum.Critical, 10.0, "< 5", "HH")]
    [InlineData(LabResultFlagEnum.Critical, 5.0, "> 10", "LL")]
    public void Mapper_ToHl7ObservationInterpretation_MapsDeterministically(
        LabResultFlagEnum flag,
        decimal numericValue,
        string refRange,
        string expected)
    {
        var code = LabResultTerminologyMapper.ToHl7ObservationInterpretation(flag, numericValue, refRange);
        code.Should().Be(expected);
    }

    [Fact]
    public void Mapper_ResolveResultTerminologyCode_LeavesNarrativeNullUnlessOverridden()
    {
        LabResultTerminologyMapper.ResolveResultTerminologyCode(
                LoincScaleEnum.Narrative, LabResultFlagEnum.Normal, null, 0m, "")
            .Should().BeNull();

        LabResultTerminologyMapper.ResolveResultTerminologyCode(
                LoincScaleEnum.Quantitative, LabResultFlagEnum.High, "HH", 18m, "12-16")
            .Should().Be("HH");
    }

    [Fact]
    public void ScaffoldService_AutoMaps_Loinc_SnomedSpecimen_And_OptionTerminology_ForPk()
    {
        var componentRepo = new Mock<ILabComponentMasterRepo>();
        var masterOpt = LabComponentMasterModel.Create(
            "MLC0010",
            "5778-6",
            "URI_COLOR",
            "Warna Urin",
            LabResultTypeEnum.Option,
            "",
            false,
            true,
            loincScale: LoincScaleEnum.Nominal,
            options:
            [
                new LabComponentOptionModel(1, "Kuning Jernih", "Kuning Jernih", "LA21080-4", "http://loinc.org", true)
            ]);
        componentRepo.Setup(x => x.LoadEntity(It.Is<ILabComponentMasterKey>(k => k.ComponentId == "MLC0010")))
            .Returns(MayBe.From(masterOpt));
        componentRepo.Setup(x => x.LoadEntity(It.Is<ILabComponentMasterKey>(k => k.ComponentId == "MLC0001")))
            .Returns(MayBe<LabComponentMasterModel>.None);
        componentRepo.Setup(x => x.LoadByComponentCode(It.IsAny<string>()))
            .Returns(MayBe<LabComponentMasterModel>.None);

        var orderItem = LabOrderItemModel.Create(
            "LTD0001", "LAB01", "Darah & Urin", "TR1", "T1", "Darah & Urin",
            VacutainerTypeEnum.None, "Whole Blood", 1,
            specimenId: "SPEC-WB", snomedSpecimenCode: "119297000");

        var quantComp = new LabOrderItemComponentModel(
            1, 1, "MLC0001", "HB", "Hemoglobin", (int)LabResultTypeEnum.Numeric,
            "g/dL", "12-16", 1, true, "718-7", LoincScaleEnum.Quantitative);
        var nomComp = new LabOrderItemComponentModel(
            1, 2, "MLC0010", "URI_COLOR", "Warna Urin", (int)LabResultTypeEnum.Option,
            "", "Kuning Jernih", 2, false, "5778-6", LoincScaleEnum.Nominal);

        var order = LabOrderTestSupport.CreateEmrOrder(lines:
            [LabOrderTestSupport.ResolvedLine(orderItem, components: [quantComp, nomComp])]);

        var sut = new LabResultScaffoldService(componentRepo.Object);
        var scaffold = sut.BuildFromOrder(order);

        scaffold.Should().HaveCount(2);
        scaffold[0].LoincCode.Should().Be("718-7");
        scaffold[0].LoincScale.Should().Be(LoincScaleEnum.Quantitative);
        scaffold[0].SnomedSpecimenCode.Should().Be("119297000");

        scaffold[1].LoincCode.Should().Be("5778-6");
        scaffold[1].LoincScale.Should().Be(LoincScaleEnum.Nominal);
        scaffold[1].Options.Should().ContainSingle(o => o.TerminologyCode == "LA21080-4");

        var captures = sut.BuildCaptures(scaffold,
        [
            new LabResultRecordValueDto("MLC0001", "18.0"),
            new LabResultRecordValueDto("MLC0010", "Kuning Jernih")
        ]);

        var doc = LabResultDocumentModel.CreateInitial(order.OrderId, new AuditInfoType("U1", DateTime.Now), "119297000");
        doc.RecordResult(LabResultSourceEnum.Manual, captures, "U1", DateTime.Now);

        doc.SnomedSpecimenCode.Should().Be("119297000");
        doc.Items[0].LoincCode.Should().Be("718-7");
        doc.Items[0].LoincScale.Should().Be(LoincScaleEnum.Quantitative);
        doc.Items[0].ResultTerminologyCode.Should().Be("H");

        doc.Items[1].LoincCode.Should().Be("5778-6");
        doc.Items[1].LoincScale.Should().Be(LoincScaleEnum.Nominal);
        doc.Items[1].ResultTerminologyCode.Should().Be("LA21080-4");
    }

    [Fact]
    public void ScaffoldService_AutoMaps_PaAndMicrobiology_IncludingSnomedSpecimenAndNarrativeNull()
    {
        var paItem = LabOrderItemModel.Create(
            "LTD-PA", "LABPA", "Biopsi Jaringan", "TR-PA", "TPA", "Biopsi Jaringan",
            VacutainerTypeEnum.None, "Tissue", 1,
            serviceType: LaboratoryServiceType.AnatomicalPathology,
            disciplineId: "DISC-PA",
            specimenId: "SPEC-TIS",
            snomedSpecimenCode: "119376003");
        var paOrder = LabOrderTestSupport.CreateEmrOrder(
            lines: [LabOrderTestSupport.ResolvedLine(paItem, components: [])]);

        var sut = new LabResultScaffoldService();
        var paScaffold = sut.BuildFromOrder(paOrder);

        paScaffold.Should().Contain(x => x.ComponentCode == "PA_SNOMED" && x.SnomedSpecimenCode == "119376003");
        paScaffold.Should().Contain(x => x.ComponentCode == "PA_CONCLUSION" && x.SnomedSpecimenCode == "119376003");

        var microItem = LabOrderItemModel.Create(
            "LTD-MIC", "LABMIC", "Kultur Sputum", "TR-MIC", "TMIC", "Kultur Sputum",
            VacutainerTypeEnum.None, "Sputum", 1,
            serviceType: LaboratoryServiceType.Microbiology,
            disciplineId: "DISC-MIK",
            specimenId: "SPEC-SPT",
            snomedSpecimenCode: "119334006");
        var microOrder = LabOrderTestSupport.CreateEmrOrder(
            lines: [LabOrderTestSupport.ResolvedLine(microItem, components: [])]);

        var microScaffold = sut.BuildFromOrder(microOrder);
        microScaffold.Should().Contain(x => x.ComponentCode == "MIC_GROWTH_STATUS" && x.SnomedSpecimenCode == "119334006");
    }

    [Fact]
    public async Task RecordAndVerify_AllowsMissingTerminology_AndSupportsManualOverride()
    {
        var orderRepo = new Mock<ILabOrderRepo>();
        var resultRepo = new Mock<ILabResultDocumentRepo>();

        var orderItem = LabOrderItemModel.Create(
            "LTD0001", "LAB01", "Hemoglobin", "TR1", "T1", "Hemoglobin",
            VacutainerTypeEnum.None, "Whole Blood", 1,
            specimenId: "SPEC-WB", snomedSpecimenCode: "119297000");
        var comp = new LabOrderItemComponentModel(
            1, 1, "MLC0001", "HB", "Hemoglobin", (int)LabResultTypeEnum.Numeric,
            "g/dL", "12-16", 1, true, LoincCode: null, LoincScale: LoincScaleEnum.Quantitative);

        var order = LabOrderTestSupport.CreateEmrOrder(
            "LBO-TERM-1",
            lines: [LabOrderTestSupport.ResolvedLine(orderItem, components: [comp])]);
        order.Charge("U1");
        order.MarkCharged("TDK1", "U1");

        LabResultDocumentModel? savedDoc = null;
        orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        resultRepo.Setup(x => x.LoadByOrderId(order.OrderId))
            .Returns(() => savedDoc is null ? MayBe<LabResultDocumentModel>.None : MayBe.From(savedDoc));
        resultRepo.Setup(x => x.SaveChanges(It.IsAny<LabResultDocumentModel>()))
            .Callback<LabResultDocumentModel>(d => savedDoc = d);

        var recordHandler = new LabResultRecordHandler(
            orderRepo.Object, resultRepo.Object, new LabResultScaffoldService(), TestTglJamProvider.Instance);

        await recordHandler.Handle(new LabResultRecordCmd(
            order.OrderId,
            "U1",
            (int)LabResultSourceEnum.Manual,
            [new LabResultRecordValueDto("MLC0001", "10.5", LoincCode: "718-7", ResultTerminologyCode: "LL")],
            SnomedSpecimenCode: "258580003"), CancellationToken.None);

        savedDoc.Should().NotBeNull();
        savedDoc!.SnomedSpecimenCode.Should().Be("258580003");
        savedDoc.Items.Single().LoincCode.Should().Be("718-7");
        savedDoc.Items.Single().ResultTerminologyCode.Should().Be("LL");

        var currentUserMock = new Mock<ICurrentUserContext>();
        currentUserMock.Setup(x => x.GetRoles()).Returns(["doktersppk"]);
        var verifyHandler = new LabResultVerifyHandler(orderRepo.Object, resultRepo.Object, currentUserMock.Object);
        await verifyHandler.Handle(new LabResultVerifyCmd(order.OrderId, "DOC1", DateTime.Now), CancellationToken.None);
        savedDoc.ResultStatus.Should().Be(LabResultStatusEnum.Verified);

        // Also verify when all terminology codes are completely missing
        var noTermItem = LabOrderItemModel.Create(
            "LTD0002", "LAB02", "Glukosa", "TR2", "T2", "Glukosa",
            VacutainerTypeEnum.None, "Serum", 1);
        var noTermComp = new LabOrderItemComponentModel(
            1, 1, "MLC0002", "GLU", "Glukosa", (int)LabResultTypeEnum.Numeric,
            "mg/dL", "70-110", 1, true);
        var noTermOrder = LabOrderTestSupport.CreateEmrOrder(
            "LBO-NOTERM",
            lines: [LabOrderTestSupport.ResolvedLine(noTermItem, components: [noTermComp])]);
        noTermOrder.Charge("U1");
        noTermOrder.MarkCharged("TDK2", "U1");

        LabResultDocumentModel? noTermDoc = null;
        orderRepo.Setup(x => x.LoadEntity(It.Is<ILabOrderKey>(k => k.OrderId == noTermOrder.OrderId))).Returns(MayBe.From(noTermOrder));
        resultRepo.Setup(x => x.LoadByOrderId(noTermOrder.OrderId))
            .Returns(() => noTermDoc is null ? MayBe<LabResultDocumentModel>.None : MayBe.From(noTermDoc));
        resultRepo.Setup(x => x.SaveChanges(It.IsAny<LabResultDocumentModel>()))
            .Callback<LabResultDocumentModel>(d => noTermDoc = d);

        await recordHandler.Handle(new LabResultRecordCmd(
            noTermOrder.OrderId, "U1", (int)LabResultSourceEnum.Manual,
            [new LabResultRecordValueDto("MLC0002", "90")]), CancellationToken.None);
        await verifyHandler.Handle(new LabResultVerifyCmd(noTermOrder.OrderId, "DOC1", DateTime.Now), CancellationToken.None);
        noTermDoc.Should().NotBeNull();
        noTermDoc!.ResultStatus.Should().Be(LabResultStatusEnum.Verified);
        noTermDoc.SnomedSpecimenCode.Should().BeNull();
        noTermDoc.Items.Single().LoincCode.Should().BeNull();
        noTermDoc.Items.Single().ResultTerminologyCode.Should().BeNull();
    }

    [Fact]
    public async Task IngestFromLis_PrioritizesValidLisCodesOverMasterSnapshot()
    {
        var orderRepo = new Mock<ILabOrderRepo>();
        var resultRepo = new Mock<ILabResultDocumentRepo>();

        var orderItem = LabOrderItemModel.Create(
            "LTD0001", "LAB01", "Hemoglobin", "TR1", "T1", "Hemoglobin",
            VacutainerTypeEnum.None, "Whole Blood", 1,
            specimenId: "SPEC-WB", snomedSpecimenCode: "119297000");
        var comp = new LabOrderItemComponentModel(
            1, 1, "MLC0001", "HB", "Hemoglobin", (int)LabResultTypeEnum.Numeric,
            "g/dL", "12-16", 1, true, LoincCode: "718-7", LoincScale: LoincScaleEnum.Quantitative);

        var order = LabOrderTestSupport.CreateEmrOrder(
            "LBO-LIS-1",
            lines: [LabOrderTestSupport.ResolvedLine(orderItem, components: [comp])]);
        order.Charge("U1");
        order.MarkCharged("TDK1", "U1");

        LabResultDocumentModel? savedDoc = null;
        orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe<LabResultDocumentModel>.None);
        resultRepo.Setup(x => x.SaveChanges(It.IsAny<LabResultDocumentModel>()))
            .Callback<LabResultDocumentModel>(d => savedDoc = d);

        var handler = new LabResultIngestFromLisHandler(
            orderRepo.Object, resultRepo.Object, new LabResultScaffoldService(), TestTglJamProvider.Instance);

        await handler.Handle(new LabResultIngestFromLisCmd(
            order.OrderId,
            "LIS-001",
            "VAL-1",
            DateTime.Now,
            [new LabResultIngestItemDto("HB", "19.0", "g/dL", "12-16", "H", LoincCode: "20509-6", ResultTerminologyCode: "HH")],
            SnomedSpecimenCode: "258580003"), CancellationToken.None);

        savedDoc.Should().NotBeNull();
        savedDoc!.SnomedSpecimenCode.Should().Be("258580003");
        savedDoc.Items.Single().LoincCode.Should().Be("20509-6");
        savedDoc.Items.Single().LoincScale.Should().Be(LoincScaleEnum.Quantitative);
        savedDoc.Items.Single().ResultTerminologyCode.Should().Be("HH");
    }

    [Fact]
    public async Task AmendHandler_InheritsAndAllowsOverrideOfTerminology()
    {
        var orderRepo = new Mock<ILabOrderRepo>();
        var resultRepo = new Mock<ILabResultDocumentRepo>();

        var orderItem = LabOrderItemModel.Create(
            "LTD0001", "LAB01", "Hemoglobin", "TR1", "T1", "Hemoglobin",
            VacutainerTypeEnum.None, "Whole Blood", 1,
            specimenId: "SPEC-WB", snomedSpecimenCode: "119297000");
        var comp = new LabOrderItemComponentModel(
            1, 1, "MLC0001", "HB", "Hemoglobin", (int)LabResultTypeEnum.Numeric,
            "g/dL", "12-16", 1, true, LoincCode: "718-7", LoincScale: LoincScaleEnum.Quantitative);

        var order = LabOrderTestSupport.CreateEmrOrder(
            "LBO-AMD-1",
            lines: [LabOrderTestSupport.ResolvedLine(orderItem, components: [comp])]);
        order.Charge("U1");
        order.MarkCharged("TDK1", "U1");
        order.MarkRecorded("U1");
        order.MarkVerified("DOC1");

        var verifiedDoc = LabResultDocumentModel.Load(
            "LRD0001",
            order.OrderId,
            1,
            true,
            LabResultSourceEnum.Manual,
            LabResultStatusEnum.Verified,
            DateTime.Now,
            "U1",
            DateTime.Now,
            "DOC1",
            "",
            new DateTime(3000, 1, 1),
            "",
            "",
            AuditTrailType.Create("U1", DateTime.Now),
            [new LabResultItemModel(1, "MLC0001", "LTD0001", "Hemoglobin", "HB", "Hemoglobin", 1,
                LabResultTypeEnum.Numeric, 14m, "", "", "", "g/dL", "12-16", true, LabResultFlagEnum.Normal, true,
                "718-7", LoincScaleEnum.Quantitative, "N")],
            snomedSpecimenCode: "119297000",
            satuSehatStagingStatus: "Staged");

        var savedDocs = new List<LabResultDocumentModel>();
        orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(verifiedDoc));
        resultRepo.Setup(x => x.SaveChanges(It.IsAny<LabResultDocumentModel>()))
            .Callback<LabResultDocumentModel>(d => savedDocs.Add(d));

        var handler = new LabResultAmendHandler(
            orderRepo.Object, resultRepo.Object, new LabResultScaffoldService(), TestTglJamProvider.Instance);

        await handler.Handle(new LabResultAmendCmd(
            order.OrderId,
            "Koreksi kode LOINC dan spesimen",
            "DOC1",
            SnomedSpecimenCode: "258580003",
            TerminologyOverrides: [new LabResultAmendTerminologyOverrideDto("MLC0001", LoincCode: "20509-6")]),
            CancellationToken.None);

        savedDocs.Should().HaveCount(2);
        var newVersion = savedDocs.Single(d => d.IsCurrentVersion);
        newVersion.SnomedSpecimenCode.Should().Be("258580003");
        newVersion.SatuSehatStagingStatus.Should().BeNull();
        newVersion.Items.Single().LoincCode.Should().Be("20509-6");
        newVersion.Items.Single().LoincScale.Should().Be(LoincScaleEnum.Quantitative);
        newVersion.Items.Single().ResultTerminologyCode.Should().Be("N");
    }

    [Fact]
    public void DtoMapping_SupportsHistoricalRowsWithNullTerminology()
    {
        var docDto = new LabResultDocumentDto(
            "LRD-OLD", "LBO-OLD", 1, true, 1, 3,
            DateTime.Now, "U1", DateTime.Now, "DOC1",
            "", new DateTime(3000, 1, 1), "", "", "", "",
            "U1", DateTime.Now, "U1", DateTime.Now, "", new DateTime(3000, 1, 1));
        var itemDto = new LabResultItemDto(
            "LRD-OLD", 1, "MLC0001", "LTD0001", "Hemoglobin", "HB", "Hemoglobin", 1,
            1, 14m, "", "", "", "g/dL", "12-16", true, 1);

        var model = docDto.ToModel([itemDto.ToModel()]);
        model.SnomedSpecimenCode.Should().BeNull();
        model.SatuSehatStagingStatus.Should().BeNull();
        model.Items.Single().LoincCode.Should().BeNull();
        model.Items.Single().LoincScale.Should().BeNull();
        model.Items.Single().ResultTerminologyCode.Should().BeNull();
    }
}
