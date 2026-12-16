using System.Text.Json;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Application.LabContext.LabResultFeature.UseCases;
using Bilreg.Application.Shared;
using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Test.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Domain.Shared.EmrLabelFeature;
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
    public async Task Handle_UtcVerifiedDate_NormalizesToLocalTime()
    {
        var order = RecordedLabOrder();
        var doc = RecordedResultDocument(order.OrderId);
        var utcVerifiedAt = new DateTime(2026, 5, 18, 9, 0, 0, DateTimeKind.Utc);
        var expectedLocal = utcVerifiedAt.ToLocalTime();

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));

        await _sut.Handle(new LabResultVerifyCmd(order.OrderId, "PATH1", utcVerifiedAt), CancellationToken.None);

        _resultRepo.Verify(x => x.SaveChanges(It.Is<LabResultDocumentModel>(r =>
            r.ResultStatus == LabResultStatusEnum.Verified
            && r.VerifiedDate == expectedLocal
            && r.VerifiedDate.Kind != DateTimeKind.Utc)), Times.Once);
    }

    [Theory]
    [InlineData("LAB-SPV")]
    [InlineData("LabSupervisor")]
    [InlineData("admin")]
    [InlineData("administrator")]
    public async Task Handle_SupervisorOrAdminRole_AllowsVerifyAndRecordsActorInAuditTrail(string role)
    {
        var order = RecordedLabOrder();
        var doc = RecordedResultDocument(order.OrderId);
        var verifiedAt = new DateTime(2026, 5, 18, 16, 0, 0);

        _currentUserMock.Setup(x => x.GetRoles()).Returns([role]);
        _currentUserMock.Setup(x => x.GetActorUserId()).Returns("SPV-USER-01");
        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));

        await _sut.Handle(new LabResultVerifyCmd(order.OrderId, "DR-MARIA-SPPK", verifiedAt), CancellationToken.None);

        _orderRepo.Verify(x => x.SaveChanges(It.Is<LabOrderModel>(o =>
            o.LabOrderStatus == LabOrderStatusEnum.Verified
            && o.AuditTrail.Modified.UserId == "SPV-USER-01")), Times.Once);
        _resultRepo.Verify(x => x.SaveChanges(It.Is<LabResultDocumentModel>(r =>
            r.ResultStatus == LabResultStatusEnum.Verified
            && r.VerifiedUserId == "DR-MARIA-SPPK"
            && r.AuditTrail.Modified.UserId == "SPV-USER-01")), Times.Once);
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

    private LabResultVerifyHandler CreateSutWithEmrQueue(Mock<IEmrLabelOutboundEnqueueService> enqueueService)
        => new(
            _orderRepo.Object,
            _resultRepo.Object,
            _currentUserMock.Object,
            enqueueService.Object,
            new LabEmrLabelPayloadBuilder());

    private static LabEmrLabelSyncPayload ExtractSyncPayload(string payloadJson)
    {
        using var doc = JsonDocument.Parse(payloadJson);
        var valueEl = doc.RootElement.GetProperty("content").GetProperty("value");
        var payload = JsonSerializer.Deserialize<LabEmrLabelSyncPayload>(
            valueEl.GetRawText(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        payload.Should().NotBeNull();
        return payload!;
    }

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
        var enqueueService = new Mock<IEmrLabelOutboundEnqueueService>();
        string? capturedJson = null;
        enqueueService.Setup(x => x.EnqueueOrUpdate(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<DateTime>()))
            .Callback<string, string, string, string, string, string?, DateTime>((_, _, _, _, json, _, _) => capturedJson = json)
            .Returns("ELQ-PK-001");

        var order = RecordedLabOrderWithDiscipline(LaboratoryServiceType.ClinicalPathology, billingTindakanId: "TU-PK-001");
        var doc = RecordedResultDocument(order.OrderId);
        var verifiedAt = new DateTime(2026, 5, 18, 16, 0, 0);

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));

        var sut = CreateSutWithEmrQueue(enqueueService);
        await sut.Handle(new LabResultVerifyCmd(order.OrderId, "PATH1", verifiedAt, "Normal"), CancellationToken.None);

        enqueueService.Verify(x => x.EnqueueOrUpdate(
            order.Patient.RegId,
            "TU-PK-001",
            "06",
            LabResultVerifyHandler.EmrLabelSourceContext,
            It.IsAny<string>(),
            EmrLabelOutboundQueueModel.DefaultTargetEndpoint,
            verifiedAt), Times.Once);

        var payload = ExtractSyncPayload(capturedJson!);
        payload.ReffId.Should().Be("TU-PK-001");
        payload.Discipline.Should().Be("PK");
        payload.IsVerified.Should().BeTrue();
        payload.PkItems.Should().ContainSingle();
    }

    [Fact]
    public async Task Handle_WhenEligibleAnatomicalPathology_EnqueuesEmrLabelOutbox()
    {
        var enqueueService = new Mock<IEmrLabelOutboundEnqueueService>();
        string? capturedJson = null;
        enqueueService.Setup(x => x.EnqueueOrUpdate(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<DateTime>()))
            .Callback<string, string, string, string, string, string?, DateTime>((_, _, _, _, json, _, _) => capturedJson = json)
            .Returns("ELQ-PA-001");

        var order = RecordedLabOrderWithDiscipline(LaboratoryServiceType.AnatomicalPathology, billingTindakanId: "TU-PA-001");
        var doc = LabResultDocumentModel.CreateInitial(order.OrderId, new AuditInfoType("U1", DateTime.Now));
        doc.RecordResult(LabResultSourceEnum.Manual, [
            new LabResultItemCapture("PA_CONCLUSION", "LTD0001", "Biopsi", "PA_CONCLUSION", "Kesimpulan / Diagnosis Patologi", 1, LabResultTypeEnum.Narrative, 0m, "", "", "Fibroadenoma mammae", "", "", false)
        ], "U1");
        doc.MarkRecorded("U2");

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));

        var sut = CreateSutWithEmrQueue(enqueueService);
        var verifiedAt = new DateTime(2026, 5, 18, 16, 0, 0);
        await sut.Handle(new LabResultVerifyCmd(order.OrderId, "PATH-PA", verifiedAt), CancellationToken.None);

        enqueueService.Verify(x => x.EnqueueOrUpdate(
            order.Patient.RegId,
            "TU-PA-001",
            "11",
            LabResultVerifyHandler.EmrLabelSourceContext,
            It.IsAny<string>(),
            EmrLabelOutboundQueueModel.DefaultTargetEndpoint,
            verifiedAt), Times.Once);

        var payload = ExtractSyncPayload(capturedJson!);
        payload.Discipline.Should().Be("PA");
        payload.PaPayload.Should().NotBeNull();
        payload.PaPayload!.Conclusion.Should().Be("Fibroadenoma mammae");
    }

    [Fact]
    public async Task Handle_WhenEligibleMicrobiology_EnqueuesEmrLabelOutbox()
    {
        var enqueueService = new Mock<IEmrLabelOutboundEnqueueService>();
        string? capturedJson = null;
        enqueueService.Setup(x => x.EnqueueOrUpdate(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<DateTime>()))
            .Callback<string, string, string, string, string, string?, DateTime>((_, _, _, _, json, _, _) => capturedJson = json)
            .Returns("ELQ-MIC-001");

        var order = RecordedLabOrderWithDiscipline(LaboratoryServiceType.Microbiology, billingTindakanId: "TU-MIC-001");
        var doc = LabResultDocumentModel.CreateInitial(order.OrderId, new AuditInfoType("U1", DateTime.Now));
        doc.RecordResult(LabResultSourceEnum.Manual, [
            new LabResultItemCapture("MIC_GROWTH_STATUS", "LTD0001", "Kultur", "MIC_GROWTH_STATUS", "Pertumbuhan Kuman", 1, LabResultTypeEnum.Option, 0m, "", "Ada Pertumbuhan", "", "", "", false),
            new LabResultItemCapture("MIC_ISOLATED_ORGANISM", "LTD0001", "Kultur", "MIC_ISOLATED_ORGANISM", "Organisme yang Ditemukan", 2, LabResultTypeEnum.Text, 0m, "Escherichia coli", "", "", "", "", false)
        ], "U1");
        doc.MarkRecorded("U2");

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));

        var sut = CreateSutWithEmrQueue(enqueueService);
        var verifiedAt = new DateTime(2026, 5, 18, 16, 0, 0);
        await sut.Handle(new LabResultVerifyCmd(order.OrderId, "PATH-MIC", verifiedAt), CancellationToken.None);

        enqueueService.Verify(x => x.EnqueueOrUpdate(
            order.Patient.RegId,
            "TU-MIC-001",
            "22",
            LabResultVerifyHandler.EmrLabelSourceContext,
            It.IsAny<string>(),
            EmrLabelOutboundQueueModel.DefaultTargetEndpoint,
            verifiedAt), Times.Once);

        var payload = ExtractSyncPayload(capturedJson!);
        payload.Discipline.Should().Be("MICRO");
        payload.MicroPayload.Should().NotBeNull();
        payload.MicroPayload!.Culture!.GrowthStatus.Should().Be("Growth");
    }

    [Fact]
    public async Task Handle_WhenReVerifiedAfterAmendment_EnqueuesNewOutboxVersion()
    {
        var enqueueService = new Mock<IEmrLabelOutboundEnqueueService>();
        var capturedJsons = new List<string>();
        enqueueService.Setup(x => x.EnqueueOrUpdate(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<DateTime>()))
            .Callback<string, string, string, string, string, string?, DateTime>((_, _, _, _, json, _, _) => capturedJsons.Add(json))
            .Returns("ELQ-AMD-001");

        var order = RecordedLabOrderWithDiscipline(LaboratoryServiceType.ClinicalPathology, billingTindakanId: "TU-AMD-001");
        var docV1 = RecordedResultDocument(order.OrderId);
        var sut = CreateSutWithEmrQueue(enqueueService);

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

        capturedJsons.Should().HaveCount(2);
        var v1Payload = ExtractSyncPayload(capturedJsons[0]);
        var v2Payload = ExtractSyncPayload(capturedJsons[1]);
        v1Payload.VersionNo.Should().Be(1);
        v1Payload.ResultDocumentId.Should().Be(docV1.ResultDocumentId);
        v2Payload.VersionNo.Should().Be(2);
        v2Payload.ResultDocumentId.Should().Be(docV2.ResultDocumentId);
        v2Payload.PkItems[0].ResultValue.Should().Be("14.5");
    }

    [Fact]
    public async Task Handle_WhenResultSourceIsExternalLis_SkipsEmrLabelEnqueueGracefully()
    {
        var enqueueService = new Mock<IEmrLabelOutboundEnqueueService>();
        var order = RecordedLabOrderWithDiscipline(LaboratoryServiceType.ClinicalPathology, billingTindakanId: "TU-LIS-001");
        var doc = LabResultDocumentModel.CreateInitial(order.OrderId, new AuditInfoType("U1", DateTime.Now));
        doc.RecordResult(LabResultSourceEnum.ExternalLis, [LabResultTestSupport.Capture(numeric: 13.5m)], "LIS");
        doc.MarkRecorded("LIS");

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));

        var sut = CreateSutWithEmrQueue(enqueueService);
        await sut.Handle(new LabResultVerifyCmd(order.OrderId, "PATH1", new DateTime(2026, 5, 18, 16, 0, 0)), CancellationToken.None);

        _orderRepo.Verify(x => x.SaveChanges(It.Is<LabOrderModel>(o => o.LabOrderStatus == LabOrderStatusEnum.Verified)), Times.Once);
        _resultRepo.Verify(x => x.SaveChanges(It.Is<LabResultDocumentModel>(r => r.ResultStatus == LabResultStatusEnum.Verified)), Times.Once);
        enqueueService.Verify(x => x.EnqueueOrUpdate(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenOrderSourceIsExternalPatient_SkipsEmrLabelEnqueueGracefully()
    {
        var enqueueService = new Mock<IEmrLabelOutboundEnqueueService>();
        var order = RecordedLabOrderWithDiscipline(
            LaboratoryServiceType.ClinicalPathology,
            orderSource: LabOrderSourceEnum.ExternalPatient,
            billingTindakanId: "TU-EXT-001");
        var doc = RecordedResultDocument(order.OrderId);

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));

        var sut = CreateSutWithEmrQueue(enqueueService);
        await sut.Handle(new LabResultVerifyCmd(order.OrderId, "PATH1", new DateTime(2026, 5, 18, 16, 0, 0)), CancellationToken.None);

        _orderRepo.Verify(x => x.SaveChanges(It.Is<LabOrderModel>(o => o.LabOrderStatus == LabOrderStatusEnum.Verified)), Times.Once);
        _resultRepo.Verify(x => x.SaveChanges(It.Is<LabResultDocumentModel>(r => r.ResultStatus == LabResultStatusEnum.Verified)), Times.Once);
        enqueueService.Verify(x => x.EnqueueOrUpdate(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenBillingTindakanIdIsEmpty_SkipsEmrLabelEnqueueGracefully()
    {
        var enqueueService = new Mock<IEmrLabelOutboundEnqueueService>();
        var order = RecordedLabOrderWithDiscipline(
            LaboratoryServiceType.ClinicalPathology,
            orderSource: LabOrderSourceEnum.Emr,
            billingTindakanId: "   ");
        var doc = RecordedResultDocument(order.OrderId);

        _orderRepo.Setup(x => x.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _resultRepo.Setup(x => x.LoadByOrderId(order.OrderId)).Returns(MayBe.From(doc));

        var sut = CreateSutWithEmrQueue(enqueueService);
        await sut.Handle(new LabResultVerifyCmd(order.OrderId, "PATH1", new DateTime(2026, 5, 18, 16, 0, 0)), CancellationToken.None);

        _orderRepo.Verify(x => x.SaveChanges(It.Is<LabOrderModel>(o => o.LabOrderStatus == LabOrderStatusEnum.Verified)), Times.Once);
        _resultRepo.Verify(x => x.SaveChanges(It.Is<LabResultDocumentModel>(r => r.ResultStatus == LabResultStatusEnum.Verified)), Times.Once);
        enqueueService.Verify(x => x.EnqueueOrUpdate(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<DateTime>()), Times.Never);
    }
}
