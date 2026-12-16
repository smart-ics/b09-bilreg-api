using Bilreg.Application.RadContext.RadOwareFeature;
using Bilreg.Domain.RadContext.RadOwareFeature;
using Bilreg.Infrastructure.RadContext.RadOwareFeature;
using Bilreg.Test.Shared;
using FluentAssertions;
using Moq;
using Xunit;

namespace Bilreg.Test.RadContext.RadOwareFeature;

public class RadOwareQueueProcessorTest
{
    private readonly Mock<IRadOwareQueueDal> _queueDalMock = new();
    private readonly Mock<IRadOwareClient> _clientMock = new();
    private readonly DateTime _now = new(2026, 12, 8, 10, 0, 0);

    private RadOwareQueueProcessor CreateSut()
        => new(_queueDalMock.Object, _clientMock.Object, new TestTglJamProvider(_now));

    [Fact]
    public void ProcessOne_Success_MarksSentWithAccessionNoAndUpdatesDal()
    {
        var queue = RadOwareQueueModel.CreatePending("RDO001", "RAD26120001", "Budi", "CR", "{\"orderId\":\"RDO001\"}");
        var dto = RadOwareQueueDto.FromModel(queue);

        _queueDalMock.Setup(x => x.GetData(It.Is<IRadOwareQueueKey>(k => k.QueueId == queue.QueueId)))
            .Returns(dto);
        _clientMock.Setup(x => x.SendOrder(queue.PayloadJson))
            .Returns(new RadOwareSendResult(true, AccessionNo: "ACC-2026-001"));

        RadOwareQueueDto? savedDto = null;
        _queueDalMock.Setup(x => x.Update(It.IsAny<RadOwareQueueDto>()))
            .Callback<RadOwareQueueDto>(d => savedDto = d);

        var result = CreateSut().ProcessOne(queue.QueueId, "USER1");

        result.Success.Should().BeTrue();
        result.AccessionNo.Should().Be("ACC-2026-001");
        savedDto.Should().NotBeNull();
        savedDto!.QueueStatus.Should().Be((int)RadOwareQueueStatusEnum.Sent);
        savedDto.AccessionNo.Should().Be("ACC-2026-001");
        savedDto.ProcessedDate.Should().Be(_now);
        savedDto.LastError.Should().BeEmpty();
    }

    [Fact]
    public void ProcessOne_Failure_MarksFailedAndIncrementsRetryCount()
    {
        var queue = RadOwareQueueModel.CreatePending("RDO002", "RAD26120002", "Siti", "CT", "{\"orderId\":\"RDO002\"}");
        var dto = RadOwareQueueDto.FromModel(queue);

        _queueDalMock.Setup(x => x.GetData(It.Is<IRadOwareQueueKey>(k => k.QueueId == queue.QueueId)))
            .Returns(dto);
        _clientMock.Setup(x => x.SendOrder(queue.PayloadJson))
            .Returns(new RadOwareSendResult(false, ErrorMessage: "Connection refused"));

        RadOwareQueueDto? savedDto = null;
        _queueDalMock.Setup(x => x.Update(It.IsAny<RadOwareQueueDto>()))
            .Callback<RadOwareQueueDto>(d => savedDto = d);

        var result = CreateSut().ProcessOne(queue.QueueId, "USER1");

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Be("Connection refused");
        savedDto.Should().NotBeNull();
        savedDto!.QueueStatus.Should().Be((int)RadOwareQueueStatusEnum.Failed);
        savedDto.RetryCount.Should().Be(1);
        savedDto.LastError.Should().Be("Connection refused");
        savedDto.LastRetryDate.Should().Be(_now);
    }

    [Fact]
    public void ProcessOne_WhenQueueNotFound_ThrowsKeyNotFoundException()
    {
        _queueDalMock.Setup(x => x.GetData(It.IsAny<IRadOwareQueueKey>()))
            .Returns((RadOwareQueueDto)null!);

        var act = () => CreateSut().ProcessOne("ROQ_MISSING", "USER1");
        act.Should().Throw<KeyNotFoundException>();
    }

    [Fact]
    public void ProcessBatch_ProcessesAllListedItems()
    {
        var q1 = RadOwareQueueModel.CreatePending("RDO001", "RAD1", "Pasien A", "CR", "{\"a\":1}");
        var q2 = RadOwareQueueModel.CreatePending("RDO002", "RAD2", "Pasien B", "CT", "{\"a\":2}");
        var d1 = RadOwareQueueDto.FromModel(q1);
        var d2 = RadOwareQueueDto.FromModel(q2);

        _queueDalMock.Setup(x => x.ListProcessable(20, 3)).Returns([d1, d2]);
        _queueDalMock.Setup(x => x.GetData(It.Is<IRadOwareQueueKey>(k => k.QueueId == q1.QueueId))).Returns(d1);
        _queueDalMock.Setup(x => x.GetData(It.Is<IRadOwareQueueKey>(k => k.QueueId == q2.QueueId))).Returns(d2);

        _clientMock.Setup(x => x.SendOrder("{\"a\":1}")).Returns(new RadOwareSendResult(true, "ACC-1"));
        _clientMock.Setup(x => x.SendOrder("{\"a\":2}")).Returns(new RadOwareSendResult(false, ErrorMessage: "Fail"));

        var result = CreateSut().ProcessBatch(20, RadOwareQueueProcessor.WorkerUserId);

        result.ProcessedCount.Should().Be(2);
        result.SucceededCount.Should().Be(1);
        result.FailedCount.Should().Be(1);
    }
}
