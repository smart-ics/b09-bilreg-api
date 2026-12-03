using System.Text.Json;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Application.LabContext.LabResultFeature.UseCases;
using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Test.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Domain.Shared.EmrLabelFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Infrastructure.LabContext.LabResultFeature;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.LabContext.LabResultFeature;

public class LabResultRecordHandlerTest
{
    private readonly Mock<ILabOrderRepo> _orderRepo = new();
    private readonly Mock<ILabResultDocumentRepo> _resultRepo = new();
    private readonly LabResultRecordHandler _sut;

    public LabResultRecordHandlerTest()
    {
        _sut = new LabResultRecordHandler(
            _orderRepo.Object,
            _resultRepo.Object,
            new LabResultScaffoldService(), TestTglJamProvider.Instance);
    }

    private static LabOrderModel ChargedLabOrder()
    {
        var snapshot = new PatientSnapshotType(
            "REG1", "MR1", "Pasien", new DateTime(1990, 1, 1), "L", 35);
        var order = LabOrderTestSupport.CreateEmrOrder(
            "LAB00000001",
            lines: [LabOrderTestSupport.ResolvedLine()],
            snapshot: snapshot,
            audit: new AuditInfoType("U1", DateTime.Now));
        order.Charge("U1");
        order.MarkCharged("TDK1", "U1");
        return order;
    }

    [Fact]
    public async Task Handle_FirstRecord_CreatesDocumentAndSavesBoth()
    {
        var order = ChargedLabOrder();
        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId))
            .Returns(MayBe<LabResultDocumentModel>.None);

        var cmd = new LabResultRecordCmd(
            order.OrderId,
            "UR1",
            (int)LabResultSourceEnum.Manual,
            [new LabResultRecordValueDto("MLC0001", "13.2")]);

        await _sut.Handle(cmd, CancellationToken.None);

        _orderRepo.Verify(x => x.SaveChanges(It.Is<LabOrderModel>(o => o.LabOrderStatus == LabOrderStatusEnum.Recorded)), Times.Once);
        _resultRepo.Verify(x => x.SaveChanges(It.Is<LabResultDocumentModel>(r =>
            r.OrderId == order.OrderId
            && r.ResultStatus == LabResultStatusEnum.Recorded
            && r.Items.Single().ComponentId == "MLC0001"
            && r.Items.Single().NumericValue == 13.2m
            && r.CriticalNote == "")), Times.Once);
    }

    [Fact]
    public async Task Handle_FirstRecord_WithCriticalNote_SavesCriticalNoteOnDocument()
    {
        var order = ChargedLabOrder();
        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId))
            .Returns(MayBe<LabResultDocumentModel>.None);

        var criticalNote = "Kalium kritis 6.8 mEq/L, konfirmasi ulang ke perawat ruangan";
        var cmd = new LabResultRecordCmd(
            order.OrderId,
            "UR1",
            (int)LabResultSourceEnum.Manual,
            [new LabResultRecordValueDto("MLC0001", "6.8")],
            CriticalNote: criticalNote);

        await _sut.Handle(cmd, CancellationToken.None);

        _orderRepo.Verify(x => x.SaveChanges(It.Is<LabOrderModel>(o => o.LabOrderStatus == LabOrderStatusEnum.Recorded)), Times.Once);
        _resultRepo.Verify(x => x.SaveChanges(It.Is<LabResultDocumentModel>(r =>
            r.OrderId == order.OrderId
            && r.ResultStatus == LabResultStatusEnum.Recorded
            && r.Items.Single().ComponentId == "MLC0001"
            && r.Items.Single().NumericValue == 6.8m
            && r.CriticalNote == criticalNote)), Times.Once);
    }

    [Fact]
    public async Task Handle_SubsequentRecord_UpdatesExistingDocumentAndCriticalNote()
    {
        var order = ChargedLabOrder();
        order.MarkRecorded("U1");
        var existingDoc = LabResultDocumentModel.CreateInitial(order.OrderId, new AuditInfoType("U1", DateTime.Now));
        existingDoc.RecordResult(LabResultSourceEnum.Manual, [LabResultTestSupport.Capture()], "U1");
        existingDoc.SetCriticalNote("Catatan awal");
        existingDoc.MarkRecorded("U1");

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId))
            .Returns(MayBe.From(existingDoc));

        var updatedCriticalNote = "Catatan revisi nilai kritis analitik";
        var cmd = new LabResultRecordCmd(
            order.OrderId,
            "UR2",
            (int)LabResultSourceEnum.Manual,
            [new LabResultRecordValueDto("MLC0001", "14.5")],
            CriticalNote: updatedCriticalNote);

        await _sut.Handle(cmd, CancellationToken.None);

        _resultRepo.Verify(x => x.SaveChanges(It.Is<LabResultDocumentModel>(r =>
            r.OrderId == order.OrderId
            && r.ResultStatus == LabResultStatusEnum.Recorded
            && r.Items.Single().NumericValue == 14.5m
            && r.CriticalNote == updatedCriticalNote)), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenOrderNotFound_Throws()
    {
        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>()))
            .Returns(MayBe<LabOrderModel>.None);

        var cmd = new LabResultRecordCmd(
            "MISSING",
            "U1",
            1,
            [new LabResultRecordValueDto("MLC0001", "1")]);

        var act = async () => await _sut.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<Exception>();
    }

    [Fact]
    public async Task Handle_PartialRecordForClinicalPathology_SavesWithIsValueFilledAndNormalFlag()
    {
        var compHb = LabOrderTestSupport.SampleComponent("MLC0001", "HB", "Hemoglobin", LabResultTypeEnum.Numeric, isMandatory: true);
        var compWbc = LabOrderTestSupport.SampleComponent("MLC0002", "WBC", "Leukosit", LabResultTypeEnum.Numeric, isMandatory: true);
        var order = LabOrderTestSupport.CreateEmrOrder(
            "LAB00000002",
            lines: [LabOrderTestSupport.ResolvedLine(components: [compHb, compWbc])]);
        order.Charge("U1");
        order.MarkCharged("TDK1", "U1");

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId))
            .Returns(MayBe<LabResultDocumentModel>.None);

        var cmd = new LabResultRecordCmd(
            order.OrderId,
            "UR1",
            (int)LabResultSourceEnum.Manual,
            [new LabResultRecordValueDto("MLC0001", "13.5")]);

        await _sut.Handle(cmd, CancellationToken.None);

        _resultRepo.Verify(x => x.SaveChanges(It.Is<LabResultDocumentModel>(r =>
            r.ResultStatus == LabResultStatusEnum.Recorded
            && r.TotalItemCount == 2
            && r.FilledItemCount == 1
            && r.HasPendingMandatory
            && r.Items[0].IsValueFilled
            && !r.Items[1].IsValueFilled
            && r.Items[1].FlagStatus == LabResultFlagEnum.Normal)), Times.Once);
    }

    private LabResultRecordHandler CreateHandlerWithOutbox(
        Mock<IEmrLabelOutboundEnqueueService> enqueueService,
        out ILabEmrLabelPayloadBuilder payloadBuilder)
    {
        payloadBuilder = new LabEmrLabelPayloadBuilder();
        return new LabResultRecordHandler(
            _orderRepo.Object,
            _resultRepo.Object,
            new LabResultScaffoldService(),
            TestTglJamProvider.Instance,
            enqueueService.Object,
            payloadBuilder);
    }

    [Fact]
    public async Task Handle_ClinicalPathologyInternalEmrOrder_EnqueuesEmrLabelWithIsVerifiedFalse()
    {
        var enqueueService = new Mock<IEmrLabelOutboundEnqueueService>();
        string? capturedPayloadJson = null;
        enqueueService.Setup(x => x.EnqueueOrUpdate(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string?>(),
                It.IsAny<DateTime>()))
            .Callback<string, string, string, string, string, string?, DateTime>((_, _, _, _, json, _, _) => capturedPayloadJson = json)
            .Returns("ELQ-001");

        var handler = CreateHandlerWithOutbox(enqueueService, out _);

        var order = ChargedLabOrder();
        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId))
            .Returns(MayBe<LabResultDocumentModel>.None);

        var cmd = new LabResultRecordCmd(
            order.OrderId,
            "UR1",
            (int)LabResultSourceEnum.Manual,
            [new LabResultRecordValueDto("MLC0001", "13.2")]);

        await handler.Handle(cmd, CancellationToken.None);

        enqueueService.Verify(x => x.EnqueueOrUpdate(
            order.Patient.RegId,
            "TDK1",
            EmrLabelTypeEnum.LabResult.ToCode(),
            LabResultRecordHandler.EmrLabelSourceContext,
            It.IsAny<string>(),
            EmrLabelOutboundQueueModel.DefaultTargetEndpoint,
            It.IsAny<DateTime>()), Times.Once);

        capturedPayloadJson.Should().NotBeNullOrWhiteSpace();
        using var doc = JsonDocument.Parse(capturedPayloadJson!);
        doc.RootElement.GetProperty("labelTypeId").GetString().Should().Be("06");
        doc.RootElement.GetProperty("content").GetProperty("contentType").GetString().Should().Be("json");
        doc.RootElement.GetProperty("content").GetProperty("value").GetProperty("isVerified").GetBoolean().Should().BeFalse();
    }

    [Theory]
    [InlineData(LaboratoryServiceType.AnatomicalPathology)]
    [InlineData(LaboratoryServiceType.Microbiology)]
    public async Task Handle_NonPkDiscipline_DoesNotEnqueueEmrLabelOnRecord(LaboratoryServiceType serviceType)
    {
        var enqueueService = new Mock<IEmrLabelOutboundEnqueueService>();
        var handler = CreateHandlerWithOutbox(enqueueService, out _);

        var orderItem = LabOrderItemModel.Create(
            "LTD0001",
            "TEST",
            "Test Non-PK",
            "TR1",
            "T-1",
            "Tarif",
            VacutainerTypeEnum.Edta,
            "Sample",
            1,
            serviceType: serviceType);
        var order = LabOrderModel.CreateFromEmr(
            "EMR-NONPK-1",
            LabOrderTestSupport.EmrSnapshot(),
            [LabOrderTestSupport.ResolvedLine(orderItem)],
            "LAB00000010",
            new AuditInfoType("U1", DateTime.Now),
            serviceType: serviceType);
        order.Charge("U1");
        order.MarkCharged("TDK10", "U1");

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId))
            .Returns(MayBe<LabResultDocumentModel>.None);

        var cmd = new LabResultRecordCmd(
            order.OrderId,
            "UR1",
            (int)LabResultSourceEnum.Manual,
            [new LabResultRecordValueDto("MLC0001", "13.2")]);

        await handler.Handle(cmd, CancellationToken.None);

        enqueueService.Verify(x => x.EnqueueOrUpdate(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ExternalLisSource_DoesNotEnqueueEmrLabelOnRecord()
    {
        var enqueueService = new Mock<IEmrLabelOutboundEnqueueService>();
        var handler = CreateHandlerWithOutbox(enqueueService, out _);

        var order = ChargedLabOrder();
        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId))
            .Returns(MayBe<LabResultDocumentModel>.None);

        var cmd = new LabResultRecordCmd(
            order.OrderId,
            "UR1",
            (int)LabResultSourceEnum.ExternalLis,
            [new LabResultRecordValueDto("MLC0001", "13.2")]);

        await handler.Handle(cmd, CancellationToken.None);

        enqueueService.Verify(x => x.EnqueueOrUpdate(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ExternalPatientOrder_DoesNotEnqueueEmrLabelOnRecord()
    {
        var enqueueService = new Mock<IEmrLabelOutboundEnqueueService>();
        var handler = CreateHandlerWithOutbox(enqueueService, out _);

        var order = LabOrderModel.CreateExternal(
            null,
            LabOrderTestSupport.EmrSnapshot(),
            [LabOrderTestSupport.ResolvedLine()],
            "LAB-EXT-01",
            new AuditInfoType("U1", DateTime.Now),
            serviceType: LaboratoryServiceType.ClinicalPathology);
        order.Charge("U1");
        order.MarkCharged("TDK11", "U1");

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId))
            .Returns(MayBe<LabResultDocumentModel>.None);

        var cmd = new LabResultRecordCmd(
            order.OrderId,
            "UR1",
            (int)LabResultSourceEnum.Manual,
            [new LabResultRecordValueDto("MLC0001", "13.2")]);

        await handler.Handle(cmd, CancellationToken.None);

        enqueueService.Verify(x => x.EnqueueOrUpdate(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task Handle_EmptyBillingTindakanId_DoesNotEnqueueEmrLabelOnRecord()
    {
        var enqueueService = new Mock<IEmrLabelOutboundEnqueueService>();
        var handler = CreateHandlerWithOutbox(enqueueService, out _);

        var order = LabOrderTestSupport.CreateEmrOrder(
            "LAB00000012",
            lines: [LabOrderTestSupport.ResolvedLine()]);
        order.Charge("U1");
        order.MarkCharged("TDK12", "U1");
        order.BillingTindakanId = "";

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId))
            .Returns(MayBe<LabResultDocumentModel>.None);

        var cmd = new LabResultRecordCmd(
            order.OrderId,
            "UR1",
            (int)LabResultSourceEnum.Manual,
            [new LabResultRecordValueDto("MLC0001", "13.2")]);

        await handler.Handle(cmd, CancellationToken.None);

        enqueueService.Verify(x => x.EnqueueOrUpdate(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<DateTime>()), Times.Never);
    }
}
