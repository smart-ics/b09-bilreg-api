using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Application.LabContext.LabOrderFeature.Integration;
using Bilreg.Application.LabContext.LabOrderFeature.UseCases;
using Bilreg.Application.LabContext.LabOwareFeature;
using Bilreg.Application.LabContext.LabOwareFeature.Integration;
using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.LabContext.LabOwareFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.Shared.EmrLabelFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.LabContext.LabOrderFeature;

public class LabOrderChargeHandlerTest
{
    private readonly Mock<ILabOrderRepo> _repo = new();
    private readonly Mock<ILabBillingIntegration> _billingIntegration = new();
    private readonly Mock<ILabOwareOutboundQueueRepo> _queueRepo = new();
    private readonly IOptions<LabOptions> _labOptions = Options.Create(new LabOptions { LayananLabId = "4LB01" });
    private readonly LabOrderChargeHandler _sut;

    public LabOrderChargeHandlerTest()
    {
        _sut = new LabOrderChargeHandler(
            _repo.Object,
            _billingIntegration.Object,
            TestTglJamProvider.Instance,
            _queueRepo.Object,
            labOptions: _labOptions);
    }

    private static LabOrderModel OrderedOrder()
    {
        var snapshot = new PatientSnapshotType(
            "REG001", "MR0001", "Pasien", new DateTime(1990, 1, 1), "L", 36);
        var item = LabOrderTestSupport.SampleItem();
        return LabOrderTestSupport.CreateEmrOrder(
            "LAB00000001",
            lines: [LabOrderTestSupport.ResolvedLine(item)],
            snapshot: snapshot,
            audit: new AuditInfoType("U1", DateTime.Now));
    }

    private static LabOrderModel ExternalOrderedOrder()
    {
        var snapshot = new PatientSnapshotType(
            "LX26A14B8C", "EX-202610-00001", "Pasien Luar", new DateTime(1995, 5, 20), "P", 31);
        var item = LabOrderTestSupport.SampleItem();
        return LabOrderModel.CreateExternal(
            null,
            snapshot,
            [LabOrderTestSupport.ResolvedLine(item)],
            "LAB00000002",
            new AuditInfoType("U1", DateTime.Now));
    }

    private static LabOrderModel DeferredOrder()
    {
        var order = OrderedOrder();
        order.Defer("Puasa", new DateTime(2026, 5, 20), "U2");
        return order;
    }

    [Fact]
    public async Task Handle_ValidRequest_ChargedAndSaved()
    {
        var order = OrderedOrder();
        _repo.Setup(r => r.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _billingIntegration
            .Setup(i => i.ChargeOrder(order, "U3", It.IsAny<DateTime>(), "4LB01"))
            .Returns("TDK-REF-0001");
        LabOrderModel? persisted = null;
        _repo.Setup(r => r.SaveChanges(It.IsAny<LabOrderModel>()))
            .Callback<LabOrderModel>(m => persisted = m);

        var result = await _sut.Handle(
            new LabOrderChargeCmd(order.OrderId, "U3"),
            CancellationToken.None);

        result.Success.Should().BeTrue();
        result.BillingTindakanId.Should().Be("TDK-REF-0001");
        result.BillingLastError.Should().BeNull();
        persisted.Should().NotBeNull();
        persisted!.LabOrderStatus.Should().Be(LabOrderStatusEnum.Charged);
        persisted.BillingTindakanId.Should().Be("TDK-REF-0001");
        _billingIntegration.Verify(
            i => i.ChargeOrder(order, "U3", It.IsAny<DateTime>(), "4LB01"),
            Times.Once);
        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ExternalPatient_DelegatesToBillingIntegration_AndSaves()
    {
        var order = ExternalOrderedOrder();
        _repo.Setup(r => r.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _billingIntegration
            .Setup(i => i.ChargeOrder(order, "U3", It.IsAny<DateTime>(), "4LB01"))
            .Returns("TDK-EXT-0001");
        LabOrderModel? persisted = null;
        _repo.Setup(r => r.SaveChanges(It.IsAny<LabOrderModel>()))
            .Callback<LabOrderModel>(m => persisted = m);

        var result = await _sut.Handle(
            new LabOrderChargeCmd(order.OrderId, "U3"),
            CancellationToken.None);

        result.Success.Should().BeTrue();
        result.BillingTindakanId.Should().Be("TDK-EXT-0001");
        result.BillingLastError.Should().BeNull();
        persisted.Should().NotBeNull();
        persisted!.LabOrderStatus.Should().Be(LabOrderStatusEnum.Charged);
        persisted.BillingTindakanId.Should().Be("TDK-EXT-0001");
        persisted.Patient.RegId.Should().Be("LX26A14B8C");
        persisted.Patient.RegId.Length.Should().Be(10);
        _billingIntegration.Verify(
            i => i.ChargeOrder(order, "U3", It.IsAny<DateTime>(), "4LB01"),
            Times.Once);
        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Once);
    }

    [Fact]
    public async Task Handle_DeferredOrder_ThrowsBeforeSave()
    {
        var order = DeferredOrder();
        _repo.Setup(r => r.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));

        var act = async () => await _sut.Handle(
            new LabOrderChargeCmd(order.OrderId, "U3"),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _billingIntegration.Verify(
            i => i.ChargeOrder(It.IsAny<LabOrderModel>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string?>()),
            Times.Never);
        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_AlreadyChargedOrder_ThrowsBeforeBilling()
    {
        var order = OrderedOrder();
        order.MarkCharged("TDK-PREV", "U1");
        _repo.Setup(r => r.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));

        var act = async () => await _sut.Handle(
            new LabOrderChargeCmd(order.OrderId, "U3"),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _billingIntegration.Verify(
            i => i.ChargeOrder(It.IsAny<LabOrderModel>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string?>()),
            Times.Never);
        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_BillingFailure_RecordsErrorWithoutAdvancingState()
    {
        var order = OrderedOrder();
        _repo.Setup(r => r.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _billingIntegration
            .Setup(i => i.ChargeOrder(order, "U3", It.IsAny<DateTime>(), "4LB01"))
            .Throws(new LabBillingChargeException("Tarif tidak aktif"));
        LabOrderModel? persisted = null;
        _repo.Setup(r => r.SaveChanges(It.IsAny<LabOrderModel>()))
            .Callback<LabOrderModel>(m => persisted = m);

        var result = await _sut.Handle(
            new LabOrderChargeCmd(order.OrderId, "U3"),
            CancellationToken.None);

        result.Success.Should().BeFalse();
        result.BillingTindakanId.Should().BeNull();
        result.BillingLastError.Should().Be("Tarif tidak aktif");
        persisted.Should().NotBeNull();
        persisted!.LabOrderStatus.Should().Be(LabOrderStatusEnum.Ordered);
        persisted.BillingLastError.Should().Be("Tarif tidak aktif");
        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Once);
    }

    [Fact]
    public async Task Handle_OrderNotFound_Throws()
    {
        _repo.Setup(r => r.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe<LabOrderModel>.None);

        var act = async () => await _sut.Handle(
            new LabOrderChargeCmd("LBO000000999", "U3"),
            CancellationToken.None);

        await act.Should().ThrowAsync<Exception>();
        _billingIntegration.Verify(
            i => i.ChargeOrder(It.IsAny<LabOrderModel>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string?>()),
            Times.Never);
        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_InvalidInputs_Throws()
    {
        var act1 = async () => await _sut.Handle(
            new LabOrderChargeCmd("", "U1"),
            CancellationToken.None);
        var act2 = async () => await _sut.Handle(
            new LabOrderChargeCmd("LBO1", ""),
            CancellationToken.None);

        await act1.Should().ThrowAsync<ArgumentException>();
        await act2.Should().ThrowAsync<ArgumentException>();
        _billingIntegration.Verify(
            i => i.ChargeOrder(It.IsAny<LabOrderModel>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string?>()),
            Times.Never);
        _repo.Verify(r => r.SaveChanges(It.IsAny<LabOrderModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ChargeSuccess_CreatesOwareQueueAndSetsOwarePending()
    {
        var order = OrderedOrder();
        _repo.Setup(r => r.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _billingIntegration.Setup(i => i.ChargeOrder(order, "U1", It.IsAny<DateTime>(), "4LB01")).Returns("TDK-999");

        var response = await _sut.Handle(new LabOrderChargeCmd(order.OrderId, "U1"), CancellationToken.None);

        response.Success.Should().BeTrue();
        order.OwareStatus.Should().Be(OwareStatusEnum.Pending);
        _queueRepo.Verify(q => q.SaveChanges(It.Is<LabOwareOutboundQueueModel>(m =>
            m.OrderId == order.OrderId &&
            m.QueueStatus == LabOwareQueueStatusEnum.Pending &&
            m.MessageType == LabOwareOutboundQueueModel.DefaultMessageType &&
            m.PayloadJson.Contains(order.OrderId))), Times.Once);
    }

    [Fact]
    public async Task Handle_ChargeFailure_DoesNotCreateOwareQueue()
    {
        var order = OrderedOrder();
        _repo.Setup(r => r.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _billingIntegration.Setup(i => i.ChargeOrder(order, "U1", It.IsAny<DateTime>(), "4LB01"))
            .Throws(new LabBillingChargeException("Simulated error"));

        var response = await _sut.Handle(new LabOrderChargeCmd(order.OrderId, "U1"), CancellationToken.None);

        response.Success.Should().BeFalse();
        _queueRepo.Verify(q => q.SaveChanges(It.IsAny<LabOwareOutboundQueueModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ChargeSuccess_WhenOwareInactive_DoesNotCreateOwareQueue()
    {
        var mockOware = new Mock<ILabOwareIntegration>();
        mockOware.Setup(o => o.IsActive).Returns(false);

        var handler = new LabOrderChargeHandler(
            _repo.Object,
            _billingIntegration.Object,
            TestTglJamProvider.Instance,
            _queueRepo.Object,
            mockOware.Object,
            labOptions: _labOptions);

        var order = OrderedOrder();
        _repo.Setup(r => r.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _billingIntegration.Setup(i => i.ChargeOrder(order, "U1", It.IsAny<DateTime>(), "4LB01")).Returns("TDK-999");

        var response = await handler.Handle(new LabOrderChargeCmd(order.OrderId, "U1"), CancellationToken.None);

        response.Success.Should().BeTrue();
        _queueRepo.Verify(q => q.SaveChanges(It.IsAny<LabOwareOutboundQueueModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_BomSufficient_DeductsAndChargesAtomically()
    {
        var mockBom = new Mock<ILabOrderBomProcessor>();
        var order = OrderedOrder();
        _repo.Setup(r => r.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        mockBom.Setup(b => b.ValidateAndDeductOnCharge(order, "4LB01", "U3", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LabOrderBomValidationResult(true, string.Empty, "PKB-001", []));
        _billingIntegration.Setup(i => i.ChargeOrder(order, "U3", It.IsAny<DateTime>(), "4LB01")).Returns("TDK-BOM-001");

        var handler = new LabOrderChargeHandler(
            _repo.Object,
            _billingIntegration.Object,
            TestTglJamProvider.Instance,
            _queueRepo.Object,
            labOrderBomProcessor: mockBom.Object,
            labOptions: _labOptions);

        var response = await handler.Handle(new LabOrderChargeCmd(order.OrderId, "U3"), CancellationToken.None);

        response.Success.Should().BeTrue();
        response.BillingTindakanId.Should().Be("TDK-BOM-001");
        response.BillingLastError.Should().BeNull();
        order.LabOrderStatus.Should().Be(LabOrderStatusEnum.Charged);
        mockBom.Verify(b => b.ValidateAndDeductOnCharge(order, "4LB01", "U3", It.IsAny<CancellationToken>()), Times.Once);
        _billingIntegration.Verify(i => i.ChargeOrder(order, "U3", It.IsAny<DateTime>(), "4LB01"), Times.Once);
        _repo.Verify(r => r.SaveChanges(order), Times.Once);
    }

    [Fact]
    public async Task Handle_BomInsufficient_SoftFailureWithoutBilling()
    {
        var mockBom = new Mock<ILabOrderBomProcessor>();
        var order = OrderedOrder();
        _repo.Setup(r => r.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        mockBom.Setup(b => b.ValidateAndDeductOnCharge(order, "4LB01", "U3", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LabOrderBomValidationResult(false, "Stok Reagen A kurang", string.Empty, []));

        var handler = new LabOrderChargeHandler(
            _repo.Object,
            _billingIntegration.Object,
            TestTglJamProvider.Instance,
            _queueRepo.Object,
            labOrderBomProcessor: mockBom.Object,
            labOptions: _labOptions);

        var response = await handler.Handle(new LabOrderChargeCmd(order.OrderId, "U3"), CancellationToken.None);

        response.Success.Should().BeFalse();
        response.BillingTindakanId.Should().BeNull();
        response.BillingLastError.Should().Be("Stok Reagen A kurang");
        order.LabOrderStatus.Should().Be(LabOrderStatusEnum.Ordered);
        order.BillingLastError.Should().Be("Stok Reagen A kurang");
        _billingIntegration.Verify(i => i.ChargeOrder(It.IsAny<LabOrderModel>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string?>()), Times.Never);
        _queueRepo.Verify(q => q.SaveChanges(It.IsAny<LabOwareOutboundQueueModel>()), Times.Never);
        _repo.Verify(r => r.SaveChanges(order), Times.Once);
    }

    [Fact]
    public async Task Handle_BomRaceConditionThrows_SoftFailureWithoutBilling()
    {
        var mockBom = new Mock<ILabOrderBomProcessor>();
        var order = OrderedOrder();
        _repo.Setup(r => r.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        mockBom.Setup(b => b.ValidateAndDeductOnCharge(order, "4LB01", "U3", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Stok habis saat race condition"));

        var handler = new LabOrderChargeHandler(
            _repo.Object,
            _billingIntegration.Object,
            TestTglJamProvider.Instance,
            _queueRepo.Object,
            labOrderBomProcessor: mockBom.Object,
            labOptions: _labOptions);

        var response = await handler.Handle(new LabOrderChargeCmd(order.OrderId, "U3"), CancellationToken.None);

        response.Success.Should().BeFalse();
        response.BillingTindakanId.Should().BeNull();
        response.BillingLastError.Should().Be("Stok habis saat race condition");
        order.LabOrderStatus.Should().Be(LabOrderStatusEnum.Ordered);
        order.BillingLastError.Should().Be("Stok habis saat race condition");
        _billingIntegration.Verify(i => i.ChargeOrder(It.IsAny<LabOrderModel>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string?>()), Times.Never);
        _repo.Verify(r => r.SaveChanges(order), Times.Once);
    }

    private static LabOrderModel MultiItemInternalOrder(string regId = "REG001")
    {
        var snapshot = new PatientSnapshotType(
            regId, "MR0001", "Pasien Multi", new DateTime(1990, 1, 1), "L", 36);
        var item1 = LabOrderTestSupport.SampleItem(
            testDefinitionId: "LTD0001", labTestCode: "HB", labTestName: "Hemoglobin",
            tarifId: "TR1", tarifCode: "T-HB", tarifName: "Tarif HB");
        var item2 = LabOrderTestSupport.SampleItem(
            testDefinitionId: "LTD0002", labTestCode: "LEU", labTestName: "Leukosit",
            tarifId: "TR2", tarifCode: "T-LEU", tarifName: "Tarif Leukosit");
        return LabOrderTestSupport.CreateEmrOrder(
            "LAB00000010",
            lines: [LabOrderTestSupport.ResolvedLine(item1), LabOrderTestSupport.ResolvedLine(item2)],
            snapshot: snapshot,
            audit: new AuditInfoType("U1", DateTime.Now));
    }

    [Fact]
    public async Task Handle_InternalMultiItemOrder_OwareActive_EnqueuesEmrLabelPerItem()
    {
        var mockEnqueue = new Mock<IEmrLabelOutboundEnqueueService>();
        var builder = new LabOrderEmrLabelPayloadBuilder();
        var order = MultiItemInternalOrder();
        _repo.Setup(r => r.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _billingIntegration.Setup(i => i.ChargeOrder(order, "U3", It.IsAny<DateTime>(), "4LB01")).Returns("TDK-MULTI-01");

        var handler = new LabOrderChargeHandler(
            _repo.Object,
            _billingIntegration.Object,
            TestTglJamProvider.Instance,
            _queueRepo.Object,
            emrLabelEnqueueService: mockEnqueue.Object,
            emrLabelPayloadBuilder: builder,
            labOptions: _labOptions);

        var response = await handler.Handle(new LabOrderChargeCmd(order.OrderId, "U3"), CancellationToken.None);

        response.Success.Should().BeTrue();
        var expectedReff1 = $"{order.OrderId}-01";
        var expectedReff2 = $"{order.OrderId}-02";
        mockEnqueue.Verify(e => e.EnqueueOrUpdate(
            "REG001",
            expectedReff1,
            "09",
            "Lab.OrderCharge",
            It.Is<string>(p => p.Contains("\"labelTypeId\":\"09\"") && p.Contains($"\"tindakanId\":\"{expectedReff1}\"") && p.Contains("\"layananId\":\"4LB01\"") && p.Contains("\"layananName\":\"Laboratorium\"")),
            "api/Label/genLabelFromBilreg",
            TestTglJamProvider.Instance.Now), Times.Once);
        mockEnqueue.Verify(e => e.EnqueueOrUpdate(
            "REG001",
            expectedReff2,
            "09",
            "Lab.OrderCharge",
            It.Is<string>(p => p.Contains("\"labelTypeId\":\"09\"") && p.Contains($"\"tindakanId\":\"{expectedReff2}\"") && p.Contains("\"layananId\":\"4LB01\"") && p.Contains("\"layananName\":\"Laboratorium\"")),
            "api/Label/genLabelFromBilreg",
            TestTglJamProvider.Instance.Now), Times.Once);
        mockEnqueue.Verify(e => e.EnqueueOrUpdate(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<DateTime>()), Times.Exactly(2));
    }

    [Fact]
    public async Task Handle_InternalMultiItemOrder_OwareInactive_StillEnqueuesEmrLabelPerItem()
    {
        var mockOware = new Mock<ILabOwareIntegration>();
        mockOware.Setup(o => o.IsActive).Returns(false);
        var mockEnqueue = new Mock<IEmrLabelOutboundEnqueueService>();
        var builder = new LabOrderEmrLabelPayloadBuilder();
        var order = MultiItemInternalOrder();
        _repo.Setup(r => r.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _billingIntegration.Setup(i => i.ChargeOrder(order, "U3", It.IsAny<DateTime>(), "4LB01")).Returns("TDK-MULTI-02");

        var handler = new LabOrderChargeHandler(
            _repo.Object,
            _billingIntegration.Object,
            TestTglJamProvider.Instance,
            _queueRepo.Object,
            owareIntegration: mockOware.Object,
            emrLabelEnqueueService: mockEnqueue.Object,
            emrLabelPayloadBuilder: builder,
            labOptions: _labOptions);

        var response = await handler.Handle(new LabOrderChargeCmd(order.OrderId, "U3"), CancellationToken.None);

        response.Success.Should().BeTrue();
        var expectedReff1 = $"{order.OrderId}-01";
        var expectedReff2 = $"{order.OrderId}-02";
        _queueRepo.Verify(q => q.SaveChanges(It.IsAny<LabOwareOutboundQueueModel>()), Times.Never);
        mockEnqueue.Verify(e => e.EnqueueOrUpdate(
            "REG001",
            expectedReff1,
            "09",
            "Lab.OrderCharge",
            It.IsAny<string>(),
            "api/Label/genLabelFromBilreg",
            TestTglJamProvider.Instance.Now), Times.Once);
        mockEnqueue.Verify(e => e.EnqueueOrUpdate(
            "REG001",
            expectedReff2,
            "09",
            "Lab.OrderCharge",
            It.IsAny<string>(),
            "api/Label/genLabelFromBilreg",
            TestTglJamProvider.Instance.Now), Times.Once);
        mockEnqueue.Verify(e => e.EnqueueOrUpdate(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<DateTime>()), Times.Exactly(2));
    }

    [Fact]
    public async Task Handle_ExternalPatient_SkipsEmrLabelEnqueue()
    {
        var mockEnqueue = new Mock<IEmrLabelOutboundEnqueueService>();
        var builder = new LabOrderEmrLabelPayloadBuilder();
        var order = ExternalOrderedOrder();
        _repo.Setup(r => r.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _billingIntegration.Setup(i => i.ChargeOrder(order, "U3", It.IsAny<DateTime>(), "4LB01")).Returns("TDK-EXT-002");

        var handler = new LabOrderChargeHandler(
            _repo.Object,
            _billingIntegration.Object,
            TestTglJamProvider.Instance,
            _queueRepo.Object,
            emrLabelEnqueueService: mockEnqueue.Object,
            emrLabelPayloadBuilder: builder,
            labOptions: _labOptions);

        var response = await handler.Handle(new LabOrderChargeCmd(order.OrderId, "U3"), CancellationToken.None);

        response.Success.Should().BeTrue();
        mockEnqueue.Verify(e => e.EnqueueOrUpdate(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task Handle_InternalOrderWithEmptyRegId_SkipsEmrLabelEnqueue()
    {
        var mockEnqueue = new Mock<IEmrLabelOutboundEnqueueService>();
        var builder = new LabOrderEmrLabelPayloadBuilder();
        var item = LabOrderTestSupport.SampleItem();
        var order = LabOrderModel.Load(
            orderId: "LBO00000099",
            emrOrderId: "EMR0001",
            orderNo: "LAB00000099",
            orderSource: LabOrderSourceEnum.Emr,
            labOrderStatus: LabOrderStatusEnum.Ordered,
            lastBillingReleaseStatus: BillingReleaseValidationStatusEnum.NotChecked,
            owareStatus: OwareStatusEnum.Pending,
            patient: new PatientSnapshotType("", "MR0001", "Pasien Tanpa Reg", new DateTime(1990, 1, 1), "L", 36),
            executionRegId: "",
            deferredInfo: DeferredInfoType.Default,
            billingTindakanId: "",
            billingLastError: "",
            collectionInfo: CollectionInfoType.Default,
            lastBillingReleaseCheckAt: LabOrderModel.EmptyDate,
            lastBillingReleaseCheckUserId: "",
            lastBillingReleaseMessage: "",
            releasedDate: LabOrderModel.EmptyDate,
            releasedUserId: "",
            releaseNote: "",
            cancelledReason: "",
            cancelledDate: LabOrderModel.EmptyDate,
            cancelledUserId: "",
            terminationReason: "",
            terminationDate: LabOrderModel.EmptyDate,
            terminationUserId: "",
            auditTrail: AuditTrailType.Create("U1", new DateTime(2026, 5, 18, 10, 0, 0)),
            items: [item with { ItemNo = 1 }],
            itemComponents: []);
        _repo.Setup(r => r.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _billingIntegration.Setup(i => i.ChargeOrder(order, "U3", It.IsAny<DateTime>(), "4LB01")).Returns("TDK-NOREG-01");

        var handler = new LabOrderChargeHandler(
            _repo.Object,
            _billingIntegration.Object,
            TestTglJamProvider.Instance,
            _queueRepo.Object,
            emrLabelEnqueueService: mockEnqueue.Object,
            emrLabelPayloadBuilder: builder,
            labOptions: _labOptions);

        var response = await handler.Handle(new LabOrderChargeCmd(order.OrderId, "U3"), CancellationToken.None);

        response.Success.Should().BeTrue();
        mockEnqueue.Verify(e => e.EnqueueOrUpdate(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task Handle_BillingFailure_SkipsEmrLabelEnqueue()
    {
        var mockEnqueue = new Mock<IEmrLabelOutboundEnqueueService>();
        var builder = new LabOrderEmrLabelPayloadBuilder();
        var order = MultiItemInternalOrder();
        _repo.Setup(r => r.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        _billingIntegration.Setup(i => i.ChargeOrder(order, "U3", It.IsAny<DateTime>(), "4LB01"))
            .Throws(new LabBillingChargeException("Tarif tidak aktif"));

        var handler = new LabOrderChargeHandler(
            _repo.Object,
            _billingIntegration.Object,
            TestTglJamProvider.Instance,
            _queueRepo.Object,
            emrLabelEnqueueService: mockEnqueue.Object,
            emrLabelPayloadBuilder: builder,
            labOptions: _labOptions);

        var response = await handler.Handle(new LabOrderChargeCmd(order.OrderId, "U3"), CancellationToken.None);

        response.Success.Should().BeFalse();
        mockEnqueue.Verify(e => e.EnqueueOrUpdate(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task Handle_BomShortfall_SkipsEmrLabelEnqueue()
    {
        var mockBom = new Mock<ILabOrderBomProcessor>();
        var mockEnqueue = new Mock<IEmrLabelOutboundEnqueueService>();
        var builder = new LabOrderEmrLabelPayloadBuilder();
        var order = MultiItemInternalOrder();
        _repo.Setup(r => r.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        mockBom.Setup(b => b.ValidateAndDeductOnCharge(order, "4LB01", "U3", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LabOrderBomValidationResult(false, "Stok Reagen A kurang", string.Empty, []));

        var handler = new LabOrderChargeHandler(
            _repo.Object,
            _billingIntegration.Object,
            TestTglJamProvider.Instance,
            _queueRepo.Object,
            labOrderBomProcessor: mockBom.Object,
            emrLabelEnqueueService: mockEnqueue.Object,
            emrLabelPayloadBuilder: builder,
            labOptions: _labOptions);

        var response = await handler.Handle(new LabOrderChargeCmd(order.OrderId, "U3"), CancellationToken.None);

        response.Success.Should().BeFalse();
        mockEnqueue.Verify(e => e.EnqueueOrUpdate(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WithRequestLayananLabId_OverridesLabOptionsForBomAndBilling()
    {
        var mockBom = new Mock<ILabOrderBomProcessor>();
        var order = OrderedOrder();
        _repo.Setup(r => r.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));
        mockBom.Setup(b => b.ValidateAndDeductOnCharge(order, "4LB02", "U3", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LabOrderBomValidationResult(true, string.Empty, "PKB-002", []));
        _billingIntegration.Setup(i => i.ChargeOrder(order, "U3", It.IsAny<DateTime>(), "4LB02"))
            .Returns("TDK-OVR-001");

        var handler = new LabOrderChargeHandler(
            _repo.Object,
            _billingIntegration.Object,
            TestTglJamProvider.Instance,
            _queueRepo.Object,
            labOrderBomProcessor: mockBom.Object,
            labOptions: _labOptions);

        var response = await handler.Handle(new LabOrderChargeCmd(order.OrderId, "U3", " 4LB02 "), CancellationToken.None);

        response.Success.Should().BeTrue();
        response.BillingTindakanId.Should().Be("TDK-OVR-001");
        mockBom.Verify(b => b.ValidateAndDeductOnCharge(order, "4LB02", "U3", It.IsAny<CancellationToken>()), Times.Once);
        _billingIntegration.Verify(i => i.ChargeOrder(order, "U3", It.IsAny<DateTime>(), "4LB02"), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenBothRequestAndOptionsLayananLabIdEmpty_ThrowsInvalidOperationException()
    {
        var order = OrderedOrder();
        _repo.Setup(r => r.LoadEntity(It.IsAny<ILabOrderKey>())).Returns(MayBe.From(order));

        var handler = new LabOrderChargeHandler(
            _repo.Object,
            _billingIntegration.Object,
            TestTglJamProvider.Instance,
            _queueRepo.Object,
            labOptions: Options.Create(new LabOptions { LayananLabId = "  " }));

        var act = async () => await handler.Handle(new LabOrderChargeCmd(order.OrderId, "U3", null), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*LayananLabId tidak ditemukan*");
    }
}
