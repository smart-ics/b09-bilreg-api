using System.Text.Json;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Application.LabContext.LabResultFeature.UseCases;
using Bilreg.Application.Shared;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Test.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.LabContext.LabResultFeature;

public class LabResultVerifyHandlerTest
{
    private readonly Mock<ILabOrderRepo> _orderRepo = new();
    private readonly Mock<ILabResultDocumentRepo> _resultRepo = new();
    private readonly Mock<ICurrentUserContext> _currentUserMock = new();
    private readonly LabResultVerifyHandler _sut;

    public LabResultVerifyHandlerTest()
    {
        _currentUserMock.Setup(x => x.GetRoles()).Returns(["doktersppk"]);
        _sut = new LabResultVerifyHandler(_orderRepo.Object, _resultRepo.Object, _currentUserMock.Object);
    }

    private static LabOrderModel RecordedLabOrder()
    {
        var snapshot = new PatientSnapshotType(
            "REG1", "MR1", "Pasien", new DateTime(1990, 1, 1), "L", 35);
        var item = LabOrderTestSupport.SampleItem();
        var order = LabOrderTestSupport.CreateEmrOrder("LAB00000001", lines: [LabOrderTestSupport.ResolvedLine(item)], snapshot: snapshot, audit: new AuditInfoType("U1", DateTime.Now));
        order.Charge("U1");
        order.MarkCharged("TDK1", "U1");
        order.MarkRecorded("UR1");
        return order;
    }

    private static LabResultDocumentModel RecordedResultDocument(string orderId)
    {
        var doc = LabResultDocumentModel.CreateInitial(orderId, new AuditInfoType("U1", DateTime.Now));
        var cap = LabResultTestSupport.Capture(numeric: 13m);
        doc.RecordResult(LabResultSourceEnum.Manual, [cap], "U1");
        doc.MarkRecorded("U2");
        return doc;
    }

    private static LabResultDocumentModel RecordedResultDocumentWithMissingMandatory(string orderId)
    {
        var doc = LabResultDocumentModel.CreateInitial(orderId, new AuditInfoType("U1", DateTime.Now));
        var cap = new LabResultItemCapture(
            "C1", "T1", "Darah Lengkap", "HB", "Hemoglobin", 1,
            LabResultTypeEnum.Numeric, 0m, "", "", "", "g/dL", "12-16", IsMandatory: true, IsValueFilled: false);
        doc.RecordResult(LabResultSourceEnum.Manual, [cap], "U1");
        doc.MarkRecorded("U2");
        return doc;
    }

    [Fact]
    public async Task Handle_Success_SavesOrderVerifiedAndDocumentVerified()
    {
        var order = RecordedLabOrder();
        var doc = RecordedResultDocument(order.OrderId);
        var verifiedAt = new DateTime(2026, 5, 18, 16, 0, 0);

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));

        await _sut.Handle(new LabResultVerifyCmd(order.OrderId, "PATH1", verifiedAt), CancellationToken.None);

        _orderRepo.Verify(x => x.SaveChanges(It.Is<LabOrderModel>(o => o.LabOrderStatus == LabOrderStatusEnum.Verified)), Times.Once);
        _resultRepo.Verify(x => x.SaveChanges(It.Is<LabResultDocumentModel>(r =>
            r.ResultStatus == LabResultStatusEnum.Verified
            && r.VerifiedUserId == "PATH1"
            && r.VerifiedDate == verifiedAt)), Times.Once);
    }

    [Fact]
    public async Task Handle_Success_SavesExpertiseNoteWhenProvided()
    {
        var order = RecordedLabOrder();
        var doc = RecordedResultDocument(order.OrderId);
        var verifiedAt = new DateTime(2026, 5, 18, 16, 0, 0);
        const string expertise = "Kesan: Anemia ringan normositik normokromik.";

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));

        await _sut.Handle(new LabResultVerifyCmd(order.OrderId, "PATH1", verifiedAt, expertise), CancellationToken.None);

        _resultRepo.Verify(x => x.SaveChanges(It.Is<LabResultDocumentModel>(r =>
            r.ResultStatus == LabResultStatusEnum.Verified
            && r.ExpertiseNote == expertise)), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenUserNotAuthorized_ThrowsUnauthorizedAccessException()
    {
        var order = RecordedLabOrder();
        _currentUserMock.Setup(x => x.GetRoles()).Returns(["analis"]);

        var act = async () => await _sut.Handle(
            new LabResultVerifyCmd(order.OrderId, "PATH1", new DateTime(2026, 5, 18, 12, 0, 0)),
            CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAccessException>()
            .WithMessage("*doktersppk*");
        _orderRepo.Verify(x => x.SaveChanges(It.IsAny<LabOrderModel>()), Times.Never);
        _resultRepo.Verify(x => x.SaveChanges(It.IsAny<LabResultDocumentModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenUserHasPermissionClaim_Succeeds()
    {
        var order = RecordedLabOrder();
        var doc = RecordedResultDocument(order.OrderId);
        var verifiedAt = new DateTime(2026, 5, 18, 16, 0, 0);

        _currentUserMock.Setup(x => x.GetRoles()).Returns(["lab.result.verify"]);
        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));

        await _sut.Handle(new LabResultVerifyCmd(order.OrderId, "PATH1", verifiedAt), CancellationToken.None);

        _resultRepo.Verify(x => x.SaveChanges(It.Is<LabResultDocumentModel>(r =>
            r.ResultStatus == LabResultStatusEnum.Verified)), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenMandatoryComponentNotFilled_ThrowsAndDoesNotSave()
    {
        var order = RecordedLabOrder();
        var doc = RecordedResultDocumentWithMissingMandatory(order.OrderId);
        var verifiedAt = new DateTime(2026, 5, 18, 16, 0, 0);

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));

        var act = async () => await _sut.Handle(
            new LabResultVerifyCmd(order.OrderId, "PATH1", verifiedAt),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Komponen mandatori belum terisi*");
        _orderRepo.Verify(x => x.SaveChanges(It.IsAny<LabOrderModel>()), Times.Never);
        _resultRepo.Verify(x => x.SaveChanges(It.IsAny<LabResultDocumentModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenOrderNotRecorded_Throws()
    {
        var snapshot = new PatientSnapshotType(
            "REG1", "MR1", "Pasien", new DateTime(1990, 1, 1), "L", 35);
        var item = LabOrderTestSupport.SampleItem();
        var order = LabOrderTestSupport.CreateEmrOrder("LAB00000002", lines: [LabOrderTestSupport.ResolvedLine(item)], snapshot: snapshot, audit: new AuditInfoType("U1", DateTime.Now));
        order.Charge("U1");
        order.MarkCharged("TDK1", "U1");

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));

        var act = async () => await _sut.Handle(
            new LabResultVerifyCmd(order.OrderId, "PATH1", new DateTime(2026, 5, 18, 12, 0, 0)),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Recorded*");
        _resultRepo.Verify(x => x.SaveChanges(It.IsAny<LabResultDocumentModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenDocumentMissing_Throws()
    {
        var order = RecordedLabOrder();
        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe<LabResultDocumentModel>.None);

        var act = async () => await _sut.Handle(
            new LabResultVerifyCmd(order.OrderId, "PATH1", new DateTime(2026, 5, 18, 12, 0, 0)),
            CancellationToken.None);

        await act.Should().ThrowAsync<Exception>();
        _orderRepo.Verify(x => x.SaveChanges(It.IsAny<LabOrderModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenAlreadyVerified_Throws()
    {
        var order = RecordedLabOrder();
        var doc = RecordedResultDocument(order.OrderId);
        doc.Verify("PATH0", new DateTime(2026, 5, 18, 10, 0, 0));

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));

        var act = async () => await _sut.Handle(
            new LabResultVerifyCmd(order.OrderId, "PATH1", new DateTime(2026, 5, 18, 12, 0, 0)),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*diverifikasi*");
    }

    private LabResultVerifyHandler CreateSutWithEmrQueue(Mock<ILabEmrLabelOutboundQueueRepo> queueRepo)
        => new(
            _orderRepo.Object,
            _resultRepo.Object,
            _currentUserMock.Object,
            queueRepo.Object,
            new LabEmrLabelPayloadBuilder());

    private static LabOrderModel RecordedLabOrderWithDiscipline(
        LaboratoryServiceType serviceType,
        LabOrderSourceEnum orderSource = LabOrderSourceEnum.Emr,
        string billingTindakanId = "TDK1")
    {
        var snapshot = new PatientSnapshotType(
            "REG1", "MR1", "Pasien", new DateTime(1990, 1, 1), "L", 35);
        var item = LabOrderItemModel.Create(
            "LTD0001", "TST", "Pemeriksaan", "TR1", "T-1", "Tarif",
            VacutainerTypeEnum.Edta, "Specimen", 1, serviceType: serviceType);
        var line = LabOrderTestSupport.ResolvedLine(item);
        var audit = new AuditInfoType("U1", new DateTime(2026, 5, 18, 10, 0, 0));

        var order = orderSource == LabOrderSourceEnum.ExternalPatient
            ? LabOrderModel.CreateExternal(null, snapshot, [line], "LAB00000001", audit, serviceType: serviceType)
            : LabOrderModel.CreateFromEmr("EMR-ORDER-001", snapshot, [line], "LAB00000001", audit, serviceType: serviceType);

        order.Charge("U1");
        order.MarkCharged(string.IsNullOrWhiteSpace(billingTindakanId) ? "TEMP" : billingTindakanId, "U1");
        order.BillingTindakanId = billingTindakanId;
        order.MarkRecorded("UR1");
        return order;
    }

    [Fact]
    public async Task Handle_WhenEligibleClinicalPathology_EnqueuesEmrLabelOutbox()
    {
        var queueRepo = new Mock<ILabEmrLabelOutboundQueueRepo>();
        LabEmrLabelOutboundQueueModel? savedQueue = null;
        queueRepo.Setup(x => x.SaveChanges(It.IsAny<LabEmrLabelOutboundQueueModel>()))
            .Callback<LabEmrLabelOutboundQueueModel>(q => savedQueue = q);

        var order = RecordedLabOrderWithDiscipline(LaboratoryServiceType.ClinicalPathology, billingTindakanId: "TU-PK-001");
        var doc = RecordedResultDocument(order.OrderId);
        var verifiedAt = new DateTime(2026, 5, 18, 16, 0, 0);

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));

        var sut = CreateSutWithEmrQueue(queueRepo);
        await sut.Handle(new LabResultVerifyCmd(order.OrderId, "PATH1", verifiedAt, "Normal"), CancellationToken.None);

        queueRepo.Verify(x => x.SaveChanges(It.IsAny<LabEmrLabelOutboundQueueModel>()), Times.Once);
        savedQueue.Should().NotBeNull();
        savedQueue!.OrderId.Should().Be(order.OrderId);
        savedQueue.ResultDocumentId.Should().Be(doc.ResultDocumentId);
        savedQueue.VersionNo.Should().Be(1);
        savedQueue.BillingTindakanId.Should().Be("TU-PK-001");
        savedQueue.Discipline.Should().Be("PK");
        savedQueue.Status.Should().Be(LabEmrLabelQueueStatusEnum.Pending);
        savedQueue.RetryCount.Should().Be(0);

        var payload = JsonSerializer.Deserialize<LabEmrLabelSyncPayload>(
            savedQueue.PayloadJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        payload.Should().NotBeNull();
        payload!.ReffId.Should().Be("TU-PK-001");
        payload.Discipline.Should().Be("PK");
        payload.PkItems.Should().ContainSingle();
    }

    [Fact]
    public async Task Handle_WhenEligibleAnatomicalPathology_EnqueuesEmrLabelOutbox()
    {
        var queueRepo = new Mock<ILabEmrLabelOutboundQueueRepo>();
        LabEmrLabelOutboundQueueModel? savedQueue = null;
        queueRepo.Setup(x => x.SaveChanges(It.IsAny<LabEmrLabelOutboundQueueModel>()))
            .Callback<LabEmrLabelOutboundQueueModel>(q => savedQueue = q);

        var order = RecordedLabOrderWithDiscipline(LaboratoryServiceType.AnatomicalPathology, billingTindakanId: "TU-PA-001");
        var doc = LabResultDocumentModel.CreateInitial(order.OrderId, new AuditInfoType("U1", DateTime.Now));
        doc.RecordResult(LabResultSourceEnum.Manual, [
            new LabResultItemCapture("PA_CONCLUSION", "LTD0001", "Biopsi", "PA_CONCLUSION", "Kesimpulan / Diagnosis Patologi", 1, LabResultTypeEnum.Narrative, 0m, "", "", "Fibroadenoma mammae", "", "", false)
        ], "U1");
        doc.MarkRecorded("U2");

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));

        var sut = CreateSutWithEmrQueue(queueRepo);
        await sut.Handle(new LabResultVerifyCmd(order.OrderId, "PATH-PA", new DateTime(2026, 5, 18, 16, 0, 0)), CancellationToken.None);

        queueRepo.Verify(x => x.SaveChanges(It.IsAny<LabEmrLabelOutboundQueueModel>()), Times.Once);
        savedQueue.Should().NotBeNull();
        savedQueue!.Discipline.Should().Be("PA");
        savedQueue.BillingTindakanId.Should().Be("TU-PA-001");

        var payload = JsonSerializer.Deserialize<LabEmrLabelSyncPayload>(
            savedQueue.PayloadJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        payload.Should().NotBeNull();
        payload!.Discipline.Should().Be("PA");
        payload.PaPayload.Should().NotBeNull();
        payload.PaPayload!.Conclusion.Should().Be("Fibroadenoma mammae");
    }

    [Fact]
    public async Task Handle_WhenEligibleMicrobiology_EnqueuesEmrLabelOutbox()
    {
        var queueRepo = new Mock<ILabEmrLabelOutboundQueueRepo>();
        LabEmrLabelOutboundQueueModel? savedQueue = null;
        queueRepo.Setup(x => x.SaveChanges(It.IsAny<LabEmrLabelOutboundQueueModel>()))
            .Callback<LabEmrLabelOutboundQueueModel>(q => savedQueue = q);

        var order = RecordedLabOrderWithDiscipline(LaboratoryServiceType.Microbiology, billingTindakanId: "TU-MIC-001");
        var doc = LabResultDocumentModel.CreateInitial(order.OrderId, new AuditInfoType("U1", DateTime.Now));
        doc.RecordResult(LabResultSourceEnum.Manual, [
            new LabResultItemCapture("MIC_GROWTH_STATUS", "LTD0001", "Kultur", "MIC_GROWTH_STATUS", "Pertumbuhan Kuman", 1, LabResultTypeEnum.Option, 0m, "", "Ada Pertumbuhan", "", "", "", false),
            new LabResultItemCapture("MIC_ISOLATED_ORGANISM", "LTD0001", "Kultur", "MIC_ISOLATED_ORGANISM", "Organisme yang Ditemukan", 2, LabResultTypeEnum.Text, 0m, "Escherichia coli", "", "", "", "", false)
        ], "U1");
        doc.MarkRecorded("U2");

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));

        var sut = CreateSutWithEmrQueue(queueRepo);
        await sut.Handle(new LabResultVerifyCmd(order.OrderId, "PATH-MIC", new DateTime(2026, 5, 18, 16, 0, 0)), CancellationToken.None);

        queueRepo.Verify(x => x.SaveChanges(It.IsAny<LabEmrLabelOutboundQueueModel>()), Times.Once);
        savedQueue.Should().NotBeNull();
        savedQueue!.Discipline.Should().Be("MICRO");
        savedQueue.BillingTindakanId.Should().Be("TU-MIC-001");

        var payload = JsonSerializer.Deserialize<LabEmrLabelSyncPayload>(
            savedQueue.PayloadJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        payload.Should().NotBeNull();
        payload!.Discipline.Should().Be("MICRO");
        payload.MicroPayload.Should().NotBeNull();
        payload.MicroPayload!.Culture!.GrowthStatus.Should().Be("Growth");
    }

    [Fact]
    public async Task Handle_WhenReVerifiedAfterAmendment_EnqueuesNewOutboxVersion()
    {
        var queueRepo = new Mock<ILabEmrLabelOutboundQueueRepo>();
        var savedQueues = new List<LabEmrLabelOutboundQueueModel>();
        queueRepo.Setup(x => x.SaveChanges(It.IsAny<LabEmrLabelOutboundQueueModel>()))
            .Callback<LabEmrLabelOutboundQueueModel>(savedQueues.Add);

        var order = RecordedLabOrderWithDiscipline(LaboratoryServiceType.ClinicalPathology, billingTindakanId: "TU-AMD-001");
        var docV1 = RecordedResultDocument(order.OrderId);
        var sut = CreateSutWithEmrQueue(queueRepo);

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(docV1));

        await sut.Handle(new LabResultVerifyCmd(order.OrderId, "PATH1", new DateTime(2026, 5, 18, 16, 0, 0)), CancellationToken.None);

        // Amend verified result to v2 and return order to Recorded
        var (_, docV2) = docV1.AmendVerifiedToNewVersion(
            docV1.Items, "Koreksi hasil kalibrasi ulang", "U1", new DateTime(2026, 5, 18, 17, 0, 0));
        order.ReturnToRecordedAfterResultAmendment("U1", new DateTime(2026, 5, 18, 17, 0, 0));
        docV2.RecordResult(LabResultSourceEnum.Manual, [LabResultTestSupport.Capture(numeric: 14.5m)], "U1", new DateTime(2026, 5, 18, 17, 10, 0));
        docV2.MarkRecorded("U1", new DateTime(2026, 5, 18, 17, 10, 0));

        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(docV2));

        await sut.Handle(new LabResultVerifyCmd(order.OrderId, "PATH1", new DateTime(2026, 5, 18, 17, 30, 0)), CancellationToken.None);

        savedQueues.Should().HaveCount(2);
        savedQueues[0].VersionNo.Should().Be(1);
        savedQueues[0].ResultDocumentId.Should().Be(docV1.ResultDocumentId);
        savedQueues[1].VersionNo.Should().Be(2);
        savedQueues[1].ResultDocumentId.Should().Be(docV2.ResultDocumentId);
        savedQueues[1].BillingTindakanId.Should().Be("TU-AMD-001");

        var v2Payload = JsonSerializer.Deserialize<LabEmrLabelSyncPayload>(
            savedQueues[1].PayloadJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        v2Payload!.VersionNo.Should().Be(2);
        v2Payload.PkItems[0].ResultValue.Should().Be("14.5");
    }

    [Fact]
    public async Task Handle_WhenResultSourceIsExternalLis_SkipsEmrLabelEnqueueGracefully()
    {
        var queueRepo = new Mock<ILabEmrLabelOutboundQueueRepo>();
        var order = RecordedLabOrderWithDiscipline(LaboratoryServiceType.ClinicalPathology, billingTindakanId: "TU-LIS-001");
        var doc = LabResultDocumentModel.CreateInitial(order.OrderId, new AuditInfoType("U1", DateTime.Now));
        doc.RecordResult(LabResultSourceEnum.ExternalLis, [LabResultTestSupport.Capture(numeric: 13.5m)], "LIS");
        doc.MarkRecorded("LIS");

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));

        var sut = CreateSutWithEmrQueue(queueRepo);
        await sut.Handle(new LabResultVerifyCmd(order.OrderId, "PATH1", new DateTime(2026, 5, 18, 16, 0, 0)), CancellationToken.None);

        _orderRepo.Verify(x => x.SaveChanges(It.Is<LabOrderModel>(o => o.LabOrderStatus == LabOrderStatusEnum.Verified)), Times.Once);
        _resultRepo.Verify(x => x.SaveChanges(It.Is<LabResultDocumentModel>(r => r.ResultStatus == LabResultStatusEnum.Verified)), Times.Once);
        queueRepo.Verify(x => x.SaveChanges(It.IsAny<LabEmrLabelOutboundQueueModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenOrderSourceIsExternalPatient_SkipsEmrLabelEnqueueGracefully()
    {
        var queueRepo = new Mock<ILabEmrLabelOutboundQueueRepo>();
        var order = RecordedLabOrderWithDiscipline(
            LaboratoryServiceType.ClinicalPathology,
            orderSource: LabOrderSourceEnum.ExternalPatient,
            billingTindakanId: "TU-EXT-001");
        var doc = RecordedResultDocument(order.OrderId);

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));

        var sut = CreateSutWithEmrQueue(queueRepo);
        await sut.Handle(new LabResultVerifyCmd(order.OrderId, "PATH1", new DateTime(2026, 5, 18, 16, 0, 0)), CancellationToken.None);

        _orderRepo.Verify(x => x.SaveChanges(It.Is<LabOrderModel>(o => o.LabOrderStatus == LabOrderStatusEnum.Verified)), Times.Once);
        _resultRepo.Verify(x => x.SaveChanges(It.Is<LabResultDocumentModel>(r => r.ResultStatus == LabResultStatusEnum.Verified)), Times.Once);
        queueRepo.Verify(x => x.SaveChanges(It.IsAny<LabEmrLabelOutboundQueueModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenBillingTindakanIdIsEmpty_SkipsEmrLabelEnqueueGracefully()
    {
        var queueRepo = new Mock<ILabEmrLabelOutboundQueueRepo>();
        var order = RecordedLabOrderWithDiscipline(
            LaboratoryServiceType.ClinicalPathology,
            orderSource: LabOrderSourceEnum.Emr,
            billingTindakanId: "   ");
        var doc = RecordedResultDocument(order.OrderId);

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));

        var sut = CreateSutWithEmrQueue(queueRepo);
        await sut.Handle(new LabResultVerifyCmd(order.OrderId, "PATH1", new DateTime(2026, 5, 18, 16, 0, 0)), CancellationToken.None);

        _orderRepo.Verify(x => x.SaveChanges(It.Is<LabOrderModel>(o => o.LabOrderStatus == LabOrderStatusEnum.Verified)), Times.Once);
        _resultRepo.Verify(x => x.SaveChanges(It.Is<LabResultDocumentModel>(r => r.ResultStatus == LabResultStatusEnum.Verified)), Times.Once);
        queueRepo.Verify(x => x.SaveChanges(It.IsAny<LabEmrLabelOutboundQueueModel>()), Times.Never);
    }
}
