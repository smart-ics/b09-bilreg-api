using Bilreg.Application.RadContext.RadOrderFeature;
using Bilreg.Application.RadContext.RadOwareFeature;
using Bilreg.Application.RadContext.RadOwareFeature.UseCases;
using Bilreg.Domain.RadContext.RadOrderFeature;
using Bilreg.Domain.RadContext.RadOwareFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Test.Shared;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.RadContext.RadOwareFeature;

public class RadOwareHandlersTest
{
    private readonly DateTime _now = new(2026, 12, 8, 11, 0, 0);

    private static RadOrderModel CreateOrder(bool charged)
    {
        var patient = new PatientSnapshotType("REG001", "MR0001", "Pasien Test", new DateTime(1990, 5, 1), "L", 36);
        var item = RadOrderItemModel.Create("TRF01", "Thorax AP", RadModalityEnum.CR, RadUrgencyEnum.Rutin);
        var audit = new AuditInfoType("DOC1", new DateTime(2026, 12, 8, 8, 0, 0));
        var order = RadOrderModel.CreateFromEmr(
            "EMR-RAD-1",
            patient,
            RadModalityEnum.CR,
            [item],
            "RAD26120001",
            audit,
            orderId: "RDO0000000001");

        if (charged)
            order.MarkCharged("TND0000001", "USER1", new DateTime(2026, 12, 8, 9, 0, 0));

        return order;
    }

    [Fact]
    public async Task Enqueue_ChargedOrder_InsertsPendingQueue()
    {
        var orderRepo = new Mock<IRadOrderRepo>();
        var queueDal = new Mock<IRadOwareQueueDal>();
        var order = CreateOrder(charged: true);

        orderRepo.Setup(x => x.LoadEntity(It.Is<IRadOrderKey>(k => k.OrderId == order.OrderId)))
            .Returns(MayBe<RadOrderModel>.Some(order));
        queueDal.Setup(x => x.GetByOrderId(order.OrderId)).Returns((RadOwareQueueDto?)null);

        RadOwareQueueDto? inserted = null;
        queueDal.Setup(x => x.Insert(It.IsAny<RadOwareQueueDto>()))
            .Callback<RadOwareQueueDto>(d => inserted = d);

        var sut = new RadOwareQueueEnqueueHandler(orderRepo.Object, queueDal.Object, new TestTglJamProvider(_now));
        var response = await sut.Handle(new RadOwareQueueEnqueueCmd(order.OrderId, "USER1"), CancellationToken.None);

        response.AlreadyExisted.Should().BeFalse();
        response.QueueId.Should().StartWith("ROQ");
        inserted.Should().NotBeNull();
        inserted!.OrderId.Should().Be(order.OrderId);
        inserted.QueueStatus.Should().Be((int)RadOwareQueueStatusEnum.Pending);
        inserted.PayloadJson.Should().Contain(order.OrderNo);
    }

    [Fact]
    public async Task Enqueue_UnchargedOrder_ThrowsInvalidOperationException()
    {
        var orderRepo = new Mock<IRadOrderRepo>();
        var queueDal = new Mock<IRadOwareQueueDal>();
        var order = CreateOrder(charged: false);

        orderRepo.Setup(x => x.LoadEntity(It.Is<IRadOrderKey>(k => k.OrderId == order.OrderId)))
            .Returns(MayBe<RadOrderModel>.Some(order));

        var sut = new RadOwareQueueEnqueueHandler(orderRepo.Object, queueDal.Object);
        var act = () => sut.Handle(new RadOwareQueueEnqueueCmd(order.OrderId, "USER1"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*BillingTindakanId*");
    }

    [Fact]
    public async Task Enqueue_WhenActiveQueueAlreadyExists_ReturnsExistingIdempotently()
    {
        var orderRepo = new Mock<IRadOrderRepo>();
        var queueDal = new Mock<IRadOwareQueueDal>();
        var order = CreateOrder(charged: true);
        var existing = RadOwareQueueDto.FromModel(
            RadOwareQueueModel.CreatePending(order.OrderId, order.OrderNo, order.Patient.PatientName, "CR", "{}"));

        orderRepo.Setup(x => x.LoadEntity(It.Is<IRadOrderKey>(k => k.OrderId == order.OrderId)))
            .Returns(MayBe<RadOrderModel>.Some(order));
        queueDal.Setup(x => x.GetByOrderId(order.OrderId)).Returns(existing);

        var sut = new RadOwareQueueEnqueueHandler(orderRepo.Object, queueDal.Object);
        var response = await sut.Handle(new RadOwareQueueEnqueueCmd(order.OrderId, "USER1"), CancellationToken.None);

        response.AlreadyExisted.Should().BeTrue();
        response.QueueId.Should().Be(existing.QueueId);
        queueDal.Verify(x => x.Insert(It.IsAny<RadOwareQueueDto>()), Times.Never);
    }

    [Fact]
    public async Task Retry_FailedQueue_ResetsToPendingAndUpdatesDal()
    {
        var queueDal = new Mock<IRadOwareQueueDal>();
        var model = RadOwareQueueModel.CreatePending("RDO001", "RAD1", "Pasien", "CR", "{}");
        model.MarkFailed("Timeout", _now.AddMinutes(-5));
        var dto = RadOwareQueueDto.FromModel(model);

        queueDal.Setup(x => x.GetData(It.Is<IRadOwareQueueKey>(k => k.QueueId == model.QueueId)))
            .Returns(dto);

        RadOwareQueueDto? updated = null;
        queueDal.Setup(x => x.Update(It.IsAny<RadOwareQueueDto>()))
            .Callback<RadOwareQueueDto>(d => updated = d);

        var sut = new RadOwareRetryHandler(queueDal.Object, new TestTglJamProvider(_now));
        var response = await sut.Handle(new RadOwareRetryCmd(model.QueueId, "USER1"), CancellationToken.None);

        response.Success.Should().BeTrue();
        response.QueueStatus.Should().Be((int)RadOwareQueueStatusEnum.Pending);
        updated!.QueueStatus.Should().Be((int)RadOwareQueueStatusEnum.Pending);
        updated.LastError.Should().BeEmpty();
        updated.LastRetryDate.Should().Be(_now);
    }

    [Fact]
    public async Task Worklist_DelegatesToDal()
    {
        var worklistDal = new Mock<IRadOwareQueueWorklistDal>();
        var expected = new List<RadOwareQueueWorklistView>
        {
            new("ROQ1", "RDO1", "RAD1", "ACC1", "Pasien", "CR", 1, 0, "", _now, _now)
        };
        worklistDal.Setup(x => x.List(It.IsAny<RadOwareQueueWorklistFilter>())).Returns(expected);

        var sut = new RadOwareQueueWorklistHandler(worklistDal.Object);
        var result = await sut.Handle(new RadOwareQueueWorklistQuery(1, "RAD1", null, null), CancellationToken.None);

        result.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public async Task Process_DelegatesToProcessorWithDefaults()
    {
        var processor = new Mock<IRadOwareQueueProcessor>();
        processor.Setup(x => x.ProcessBatch(20, RadOwareQueueProcessHandler.DefaultWorkerUserId, 3))
            .Returns(new RadOwareProcessBatchResult(2, 2, 0));

        var sut = new RadOwareQueueProcessHandler(processor.Object);
        var result = await sut.Handle(new RadOwareQueueProcessCmd(null, null), CancellationToken.None);

        result.ProcessedCount.Should().Be(2);
        result.SucceededCount.Should().Be(2);
    }
}
