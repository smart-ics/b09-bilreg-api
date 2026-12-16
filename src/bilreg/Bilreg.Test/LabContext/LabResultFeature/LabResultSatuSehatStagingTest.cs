using Bilreg.Api.Controllers.LabContext.LabResultFeature;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Application.LabContext.LabResultFeature.UseCases;
using Bilreg.Application.Shared;
using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Infrastructure.LabContext.LabResultFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Bilreg.Test.LabContext.LabOrderFeature;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.LabContext.LabResultFeature;

public class LabResultSatuSehatStagingTest
{
    private static LabOrderModel RecordedLabOrder(string orderId = "LAB00000010", string? billingTindakanId = "TDK10")
    {
        var snapshot = new PatientSnapshotType(
            "REG1", "MR1", "Pasien", new DateTime(1990, 1, 1), "L", 35);
        var item = LabOrderTestSupport.SampleItem();
        var order = LabOrderTestSupport.CreateEmrOrder(
            orderId,
            lines: [LabOrderTestSupport.ResolvedLine(item)],
            snapshot: snapshot,
            audit: new AuditInfoType("U1", DateTime.Now));
        order.Charge("U1");
        if (!string.IsNullOrWhiteSpace(billingTindakanId))
            order.MarkCharged(billingTindakanId, "U1");
        order.MarkRecorded("UR1");
        return order;
    }

    private static LabResultDocumentModel CompleteRecordedDocument(string orderId)
    {
        var doc = LabResultDocumentModel.CreateInitial(
            orderId,
            new AuditInfoType("U1", DateTime.Now),
            snomedSpecimenCode: "119297000");
        var cap = new LabResultItemCapture(
            "C1", "T1", "Darah Lengkap", "HB", "Hemoglobin", 1,
            LabResultTypeEnum.Numeric, 13.5m, "", "", "", "g/dL", "12-16",
            IsMandatory: true,
            IsValueFilled: true,
            LoincCode: "718-7",
            LoincScale: LoincScaleEnum.Quantitative);
        doc.RecordResult(LabResultSourceEnum.Manual, [cap], "U1");
        doc.MarkRecorded("U2");
        return doc;
    }

    private static LabResultDocumentModel IncompleteRecordedDocument(string orderId)
    {
        var doc = LabResultDocumentModel.CreateInitial(
            orderId,
            new AuditInfoType("U1", DateTime.Now),
            snomedSpecimenCode: null);
        var cap = new LabResultItemCapture(
            "C1", "T1", "Darah Lengkap", "HB", "Hemoglobin", 1,
            LabResultTypeEnum.Numeric, 13.5m, "", "", "", "g/dL", "12-16",
            IsMandatory: true,
            IsValueFilled: true,
            LoincCode: null,
            LoincScale: LoincScaleEnum.Quantitative);
        doc.RecordResult(LabResultSourceEnum.Manual, [cap], "U1");
        doc.MarkRecorded("U2");
        return doc;
    }

    [Fact]
    public void DocumentModel_IsTerminologyComplete_ValidatesSnomedLoincAndNominalOrdinalCodes()
    {
        var completeQuant = CompleteRecordedDocument("ORD-1");
        completeQuant.IsTerminologyComplete().Should().BeTrue();

        var missingSpecimen = IncompleteRecordedDocument("ORD-2");
        missingSpecimen.IsTerminologyComplete().Should().BeFalse();

        var docNominalMissingResultCode = LabResultDocumentModel.CreateInitial(
            "ORD-3", new AuditInfoType("U1", DateTime.Now), snomedSpecimenCode: "122575003");
        docNominalMissingResultCode.RecordResult(LabResultSourceEnum.Manual,
        [
            new LabResultItemCapture(
                "C2", "T2", "Urinalisa", "URI_COLOR", "Warna Urin", 1,
                LabResultTypeEnum.Option, 0m, "", "Kuning", "", "", "",
                IsMandatory: true, IsValueFilled: true,
                LoincCode: "5778-6", LoincScale: LoincScaleEnum.Nominal, ResultTerminologyCode: null)
        ], "U1");
        docNominalMissingResultCode.IsTerminologyComplete().Should().BeFalse();

        docNominalMissingResultCode.RecordResult(LabResultSourceEnum.Manual,
        [
            new LabResultItemCapture(
                "C2", "T2", "Urinalisa", "URI_COLOR", "Warna Urin", 1,
                LabResultTypeEnum.Option, 0m, "", "Kuning", "", "", "",
                IsMandatory: true, IsValueFilled: true,
                LoincCode: "5778-6", LoincScale: LoincScaleEnum.Nominal, ResultTerminologyCode: "LA21080-4")
        ], "U1");
        docNominalMissingResultCode.IsTerminologyComplete().Should().BeTrue();
    }

    [Fact]
    public async Task SasetOutboundService_WhenBaseUrlEmpty_ReturnsFailureWithoutThrowing()
    {
        var sut = new SasetResultLabOutboundService(
            Options.Create(new SasetOptions { BaseApiUrl = "" }),
            new RestClientFactory());

        var result = await sut.StageLabResultAsync("TDK10", CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("BaseApiUrl");
    }

    [Fact]
    public async Task VerifyHandler_WhenTerminologyComplete_StagesAndMarksStaged()
    {
        var orderRepo = new Mock<ILabOrderRepo>();
        var resultRepo = new Mock<ILabResultDocumentRepo>();
        var currentUser = new Mock<ICurrentUserContext>();
        var sasetService = new Mock<ISasetResultLabOutboundService>();

        currentUser.Setup(x => x.GetRoles()).Returns(["doktersppk"]);
        var order = RecordedLabOrder("LAB00000010", "TDK-999");
        var doc = CompleteRecordedDocument(order.OrderId);

        orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));
        sasetService.Setup(x => x.StageLabResultAsync("TDK-999", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SasetStageResult(true));

        var sut = new LabResultVerifyHandler(
            orderRepo.Object, resultRepo.Object, currentUser.Object, null, null, sasetService.Object);

        await sut.Handle(new LabResultVerifyCmd(order.OrderId, "PATH1", new DateTime(2026, 5, 18, 16, 0, 0)), CancellationToken.None);

        sasetService.Verify(x => x.StageLabResultAsync("TDK-999", It.IsAny<CancellationToken>()), Times.Once);
        doc.ResultStatus.Should().Be(LabResultStatusEnum.Verified);
        doc.SatuSehatStagingStatus.Should().Be(LabResultDocumentModel.StagingStaged);
        resultRepo.Verify(x => x.SaveChanges(It.Is<LabResultDocumentModel>(d =>
            d.ResultStatus == LabResultStatusEnum.Verified &&
            d.SatuSehatStagingStatus == LabResultDocumentModel.StagingStaged)), Times.Once);
    }

    [Fact]
    public async Task VerifyHandler_WhenTerminologyIncomplete_MarksPendingMappingAndDoesNotCallSaset()
    {
        var orderRepo = new Mock<ILabOrderRepo>();
        var resultRepo = new Mock<ILabResultDocumentRepo>();
        var currentUser = new Mock<ICurrentUserContext>();
        var sasetService = new Mock<ISasetResultLabOutboundService>();

        currentUser.Setup(x => x.GetRoles()).Returns(["doktersppk"]);
        var order = RecordedLabOrder("LAB00000011", "TDK-111");
        var doc = IncompleteRecordedDocument(order.OrderId);

        orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));

        var sut = new LabResultVerifyHandler(
            orderRepo.Object, resultRepo.Object, currentUser.Object, null, null, sasetService.Object);

        await sut.Handle(new LabResultVerifyCmd(order.OrderId, "PATH1", new DateTime(2026, 5, 18, 16, 0, 0)), CancellationToken.None);

        sasetService.Verify(x => x.StageLabResultAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        doc.ResultStatus.Should().Be(LabResultStatusEnum.Verified);
        doc.SatuSehatStagingStatus.Should().Be(LabResultDocumentModel.StagingPendingMapping);
    }

    [Fact]
    public async Task VerifyHandler_WhenSasetFailsOrThrows_MarksStagingFailedWithoutBlockingVerification()
    {
        var orderRepo = new Mock<ILabOrderRepo>();
        var resultRepo = new Mock<ILabResultDocumentRepo>();
        var currentUser = new Mock<ICurrentUserContext>();
        var sasetService = new Mock<ISasetResultLabOutboundService>();

        currentUser.Setup(x => x.GetRoles()).Returns(["doktersppk"]);
        var order = RecordedLabOrder("LAB00000012", "TDK-112");
        var doc = CompleteRecordedDocument(order.OrderId);

        orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));
        sasetService.Setup(x => x.StageLabResultAsync("TDK-112", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Connection refused"));

        var sut = new LabResultVerifyHandler(
            orderRepo.Object, resultRepo.Object, currentUser.Object, null, null, sasetService.Object);

        await sut.Handle(new LabResultVerifyCmd(order.OrderId, "PATH1", new DateTime(2026, 5, 18, 16, 0, 0)), CancellationToken.None);

        sasetService.Verify(x => x.StageLabResultAsync("TDK-112", It.IsAny<CancellationToken>()), Times.Once);
        doc.ResultStatus.Should().Be(LabResultStatusEnum.Verified);
        doc.SatuSehatStagingStatus.Should().Be(LabResultDocumentModel.StagingFailed);
        orderRepo.Verify(x => x.SaveChanges(It.Is<LabOrderModel>(o => o.LabOrderStatus == LabOrderStatusEnum.Verified)), Times.Once);
    }

    [Fact]
    public async Task StageSatuSehatHandler_ReTriggersStagingForVerifiedDocument()
    {
        var orderRepo = new Mock<ILabOrderRepo>();
        var resultRepo = new Mock<ILabResultDocumentRepo>();
        var sasetService = new Mock<ISasetResultLabOutboundService>();

        var order = RecordedLabOrder("LAB00000013", "TDK-888");
        var doc = CompleteRecordedDocument(order.OrderId);
        doc.Verify("PATH1", new DateTime(2026, 5, 18, 16, 0, 0));
        doc.MarkSatuSehatStagingFailed();

        orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));
        sasetService.Setup(x => x.StageLabResultAsync("TDK-888", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SasetStageResult(true));

        var sut = new LabResultStageSatuSehatHandler(orderRepo.Object, resultRepo.Object, sasetService.Object);
        var response = await sut.Handle(new LabResultStageSatuSehatCmd(order.OrderId), CancellationToken.None);

        response.SatuSehatStagingStatus.Should().Be(LabResultDocumentModel.StagingStaged);
        doc.SatuSehatStagingStatus.Should().Be(LabResultDocumentModel.StagingStaged);
        resultRepo.Verify(x => x.SaveChanges(doc), Times.Once);
    }

    [Fact]
    public async Task StageSatuSehatHandler_WhenNotVerified_ThrowsInvalidOperationException()
    {
        var orderRepo = new Mock<ILabOrderRepo>();
        var resultRepo = new Mock<ILabResultDocumentRepo>();
        var sasetService = new Mock<ISasetResultLabOutboundService>();

        var order = RecordedLabOrder("LAB00000014", "TDK-777");
        var doc = CompleteRecordedDocument(order.OrderId);

        orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));

        var sut = new LabResultStageSatuSehatHandler(orderRepo.Object, resultRepo.Object, sasetService.Object);
        var act = async () => await sut.Handle(new LabResultStageSatuSehatCmd(order.OrderId), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Controller_StageSatuSehat_SendsCommandAndReturnsOk()
    {
        var mediator = new Mock<IMediator>();
        var expected = new LabResultStageSatuSehatResponse("ORD-1", "LRD-1", "Staged", "Staging SatuSehat berhasil.");
        mediator.Setup(m => m.Send(It.Is<LabResultStageSatuSehatCmd>(c => c.OrderId == "ORD-1"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var controller = new LabResultController(mediator.Object);
        var result = await controller.StageSatuSehat(new LabResultStageSatuSehatRequest("ORD-1"));

        result.Should().BeOfType<OkObjectResult>();
    }
}
