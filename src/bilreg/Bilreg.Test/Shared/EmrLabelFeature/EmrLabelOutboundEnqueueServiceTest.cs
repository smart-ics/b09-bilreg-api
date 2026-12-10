using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.Shared.EmrLabelFeature;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.Shared.EmrLabelFeature;

public class EmrLabelOutboundEnqueueServiceTest
{
    private readonly Mock<IEmrLabelOutboundQueueRepo> _queueRepo = new();

    private EmrLabelOutboundEnqueueService CreateSut() => new(_queueRepo.Object);

    [Fact]
    public void EnqueueOrUpdate_WhenNoExistingPendingOrFailed_InsertsNewPendingRow()
    {
        _queueRepo
            .Setup(x => x.FindPendingOrFailedByReff("TU0000000001", "09"))
            .Returns(MayBe<EmrLabelOutboundQueueModel>.None);

        EmrLabelOutboundQueueModel? saved = null;
        _queueRepo
            .Setup(x => x.SaveChanges(It.IsAny<EmrLabelOutboundQueueModel>()))
            .Callback<EmrLabelOutboundQueueModel>(q => saved = q);

        var createdAt = new DateTime(2026, 12, 3, 10, 0, 0);
        var queueId = CreateSut().EnqueueOrUpdate(
            regId: "RG00000001",
            reffId: "TU0000000001",
            labelTypeId: "09",
            sourceContext: "Charge.Tindakan",
            payloadJson: "{\"reffId\":\"TU0000000001\"}",
            createdAt: createdAt);

        saved.Should().NotBeNull();
        queueId.Should().Be(saved!.QueueId);
        saved.QueueId.Should().StartWith("ELQ");
        saved.RegId.Should().Be("RG00000001");
        saved.ReffId.Should().Be("TU0000000001");
        saved.LabelTypeId.Should().Be("09");
        saved.SourceContext.Should().Be("Charge.Tindakan");
        saved.PayloadJson.Should().Be("{\"reffId\":\"TU0000000001\"}");
        saved.Status.Should().Be(EmrLabelQueueStatusEnum.Pending);
        saved.CreatedAt.Should().Be(createdAt);
        _queueRepo.Verify(x => x.SaveChanges(It.IsAny<EmrLabelOutboundQueueModel>()), Times.Once);
    }

    [Fact]
    public void EnqueueOrUpdate_WhenPendingRowExists_UpdatesPayloadInPlace()
    {
        var existing = EmrLabelOutboundQueueModel.Rehydrate(
            "ELQ000000001",
            "RG00000001",
            "TU0000000001",
            "09",
            "Charge.Tindakan",
            "api/Label/genLabelFromBilreg",
            "{\"v\":1}",
            EmrLabelQueueStatusEnum.Pending,
            0,
            string.Empty,
            new DateTime(2026, 12, 3, 9, 0, 0),
            new DateTime(3000, 1, 1),
            new DateTime(3000, 1, 1));

        _queueRepo
            .Setup(x => x.FindPendingOrFailedByReff("TU0000000001", "09"))
            .Returns(MayBe.From(existing));

        var queueId = CreateSut().EnqueueOrUpdate(
            regId: "RG00000001",
            reffId: "TU0000000001",
            labelTypeId: "09",
            sourceContext: "Charge.Tindakan",
            payloadJson: "{\"v\":2}",
            targetEndpoint: "api/Label/genLabelFromBilregV2");

        queueId.Should().Be("ELQ000000001");
        existing.PayloadJson.Should().Be("{\"v\":2}");
        existing.TargetEndpoint.Should().Be("api/Label/genLabelFromBilregV2");
        existing.Status.Should().Be(EmrLabelQueueStatusEnum.Pending);
        _queueRepo.Verify(x => x.SaveChanges(existing), Times.Once);
    }

    [Fact]
    public void EnqueueOrUpdate_WhenFailedRowExists_RefreshesPayloadAndResetsToPending()
    {
        var existingFailed = EmrLabelOutboundQueueModel.Rehydrate(
            "ELQ000000002",
            "RG00000001",
            "TU0000000001",
            "09",
            "Charge.Tindakan",
            "api/Label/genLabelFromBilreg",
            "{\"v\":1}",
            EmrLabelQueueStatusEnum.Failed,
            3,
            "HTTP 500",
            new DateTime(2026, 12, 3, 9, 0, 0),
            new DateTime(2026, 12, 3, 9, 5, 0),
            new DateTime(2026, 12, 3, 9, 5, 0));

        _queueRepo
            .Setup(x => x.FindPendingOrFailedByReff("TU0000000001", "09"))
            .Returns(MayBe.From(existingFailed));

        var queueId = CreateSut().EnqueueOrUpdate(
            regId: "RG00000001",
            reffId: "TU0000000001",
            labelTypeId: "09",
            sourceContext: "Charge.Tindakan",
            payloadJson: "{\"v\":3}");

        queueId.Should().Be("ELQ000000002");
        existingFailed.PayloadJson.Should().Be("{\"v\":3}");
        existingFailed.Status.Should().Be(EmrLabelQueueStatusEnum.Pending);
        existingFailed.RetryCount.Should().Be(0);
        existingFailed.LastError.Should().BeEmpty();
        _queueRepo.Verify(x => x.SaveChanges(existingFailed), Times.Once);
    }

    [Fact]
    public void EnqueueOrUpdate_WhenExistingRowIsProcessing_InsertsNewPendingRow()
    {
        // Repo FindPendingOrFailedByReff excludes Processing rows, so it returns None
        _queueRepo
            .Setup(x => x.FindPendingOrFailedByReff("TU0000000001", "09"))
            .Returns(MayBe<EmrLabelOutboundQueueModel>.None);

        var queueId = CreateSut().EnqueueOrUpdate(
            regId: "RG00000001",
            reffId: "TU0000000001",
            labelTypeId: "09",
            sourceContext: "Charge.Tindakan",
            payloadJson: "{\"v\":4}");

        queueId.Should().StartWith("ELQ");
        _queueRepo.Verify(
            x => x.SaveChanges(It.Is<EmrLabelOutboundQueueModel>(q =>
                q.QueueId == queueId &&
                q.Status == EmrLabelQueueStatusEnum.Pending &&
                q.PayloadJson == "{\"v\":4}")),
            Times.Once);
    }

    [Theory]
    [InlineData("", "TU001", "09", "Charge.Tindakan", "{}")]
    [InlineData("RG001", "", "09", "Charge.Tindakan", "{}")]
    [InlineData("RG001", "TU001", "", "Charge.Tindakan", "{}")]
    [InlineData("RG001", "TU001", "09", "", "{}")]
    [InlineData("RG001", "TU001", "09", "Charge.Tindakan", "")]
    public void EnqueueOrUpdate_WithInvalidArguments_Throws(
        string regId,
        string reffId,
        string labelTypeId,
        string sourceContext,
        string payloadJson)
    {
        var act = () => CreateSut().EnqueueOrUpdate(
            regId, reffId, labelTypeId, sourceContext, payloadJson);

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("   ", "")]
    [InlineData("", "   ")]
    [InlineData("-", null)]
    [InlineData("-", "")]
    [InlineData(" - ", "   ")]
    public void CancelOrEnqueueDelete_WhenRegIdAndEmrLabelIdEmpty_IsNoOp(string regId, string? emrLabelId)
    {
        CreateSut().CancelOrEnqueueDelete(
            regId,
            "TU0000000001",
            "09",
            "Igd.Tindakan",
            emrLabelId);

        _queueRepo.Verify(x => x.FindPendingOrFailedByReff(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        _queueRepo.Verify(x => x.DeleteEntity(It.IsAny<IEmrLabelOutboundQueueKey>()), Times.Never);
        _queueRepo.Verify(x => x.SaveChanges(It.IsAny<EmrLabelOutboundQueueModel>()), Times.Never);
    }

    [Theory]
    [InlineData(EmrLabelQueueStatusEnum.Pending)]
    [InlineData(EmrLabelQueueStatusEnum.Failed)]
    public void CancelOrEnqueueDelete_WhenPendingOrFailedPostExistsAndEmrLabelIdEmpty_DeletesPostWithoutEnqueueingDelete(
        EmrLabelQueueStatusEnum status)
    {
        var existingPost = EmrLabelOutboundQueueModel.Rehydrate(
            "ELQ000000010",
            "RG00000001",
            "TU0000000001",
            "09",
            "Charge.Tindakan",
            EmrLabelOutboundQueueModel.DefaultTargetEndpoint,
            "{\"v\":1}",
            status,
            status == EmrLabelQueueStatusEnum.Failed ? 1 : 0,
            status == EmrLabelQueueStatusEnum.Failed ? "HTTP 500" : string.Empty,
            new DateTime(2026, 12, 3, 9, 0, 0),
            new DateTime(3000, 1, 1),
            new DateTime(3000, 1, 1));

        _queueRepo
            .Setup(x => x.FindPendingOrFailedByReff("TU0000000001", "09"))
            .Returns(MayBe.From(existingPost));

        CreateSut().CancelOrEnqueueDelete(
            "RG00000001",
            "TU0000000001",
            "09",
            "Charge.Tindakan",
            null);

        _queueRepo.Verify(x => x.DeleteEntity(existingPost), Times.Once);
        _queueRepo.Verify(x => x.SaveChanges(It.IsAny<EmrLabelOutboundQueueModel>()), Times.Never);
    }

    [Fact]
    public void CancelOrEnqueueDelete_WhenPendingPostExistsAndEmrLabelIdProvided_DeletesPostAndEnqueuesDelete()
    {
        var existingPost = EmrLabelOutboundQueueModel.Rehydrate(
            "ELQ000000011",
            "RG00000001",
            "TU0000000001",
            "09",
            "Charge.Tindakan",
            EmrLabelOutboundQueueModel.DefaultTargetEndpoint,
            "{\"v\":2}",
            EmrLabelQueueStatusEnum.Pending,
            0,
            string.Empty,
            new DateTime(2026, 12, 3, 9, 0, 0),
            new DateTime(3000, 1, 1),
            new DateTime(3000, 1, 1));

        _queueRepo
            .Setup(x => x.FindPendingOrFailedByReff("TU0000000001", "09"))
            .Returns(MayBe.From(existingPost));

        EmrLabelOutboundQueueModel? saved = null;
        _queueRepo
            .Setup(x => x.SaveChanges(It.IsAny<EmrLabelOutboundQueueModel>()))
            .Callback<EmrLabelOutboundQueueModel>(q => saved = q);

        CreateSut().CancelOrEnqueueDelete(
            "RG00000001",
            "TU0000000001",
            "09",
            "Charge.Tindakan",
            "LBL000123");

        _queueRepo.Verify(x => x.DeleteEntity(existingPost), Times.Once);
        saved.Should().NotBeNull();
        saved!.IsDeleteOperation.Should().BeTrue();
        saved.TargetEndpoint.Should().Be("DELETE api/Label/LBL000123");
        saved.PayloadJson.Should().Be("{}");
    }

    [Fact]
    public void CancelOrEnqueueDelete_WhenDeleteRowAlreadyExistsAndEmrLabelIdProvided_CoalescesAndUpdatesTargetEndpoint()
    {
        var existingDelete = EmrLabelOutboundQueueModel.Rehydrate(
            "ELQ000000012",
            "RG00000001",
            "TU0000000001",
            "09",
            "Charge.Tindakan",
            "DELETE api/Label/RG00000001/TU0000000001",
            "{}",
            EmrLabelQueueStatusEnum.Failed,
            2,
            "HTTP 500",
            new DateTime(2026, 12, 3, 9, 0, 0),
            new DateTime(2026, 12, 3, 9, 5, 0),
            new DateTime(2026, 12, 3, 9, 5, 0));

        _queueRepo
            .Setup(x => x.FindPendingOrFailedByReff("TU0000000001", "09"))
            .Returns(MayBe.From(existingDelete));

        CreateSut().CancelOrEnqueueDelete(
            "RG00000001",
            "TU0000000001",
            "09",
            "Charge.Tindakan",
            "LBL000999");

        existingDelete.TargetEndpoint.Should().Be("DELETE api/Label/LBL000999");
        existingDelete.Status.Should().Be(EmrLabelQueueStatusEnum.Pending);
        existingDelete.RetryCount.Should().Be(0);
        _queueRepo.Verify(x => x.SaveChanges(existingDelete), Times.Once);
        _queueRepo.Verify(x => x.DeleteEntity(It.IsAny<IEmrLabelOutboundQueueKey>()), Times.Never);
    }

    [Fact]
    public void CancelOrEnqueueDelete_WhenDeleteRowAlreadyExistsAndEmrLabelIdEmpty_CoalescesWithoutDuplicate()
    {
        var existingDelete = EmrLabelOutboundQueueModel.Rehydrate(
            "ELQ000000013",
            "RG00000001",
            "TU0000000001",
            "09",
            "Charge.Tindakan",
            "DELETE api/Label/RG00000001/TU0000000001",
            "{}",
            EmrLabelQueueStatusEnum.Pending,
            0,
            string.Empty,
            new DateTime(2026, 12, 3, 9, 0, 0),
            new DateTime(3000, 1, 1),
            new DateTime(3000, 1, 1));

        _queueRepo
            .Setup(x => x.FindPendingOrFailedByReff("TU0000000001", "09"))
            .Returns(MayBe.From(existingDelete));

        CreateSut().CancelOrEnqueueDelete(
            "RG00000001",
            "TU0000000001",
            "09",
            "Charge.Tindakan",
            null);

        _queueRepo.Verify(x => x.SaveChanges(It.IsAny<EmrLabelOutboundQueueModel>()), Times.Never);
        _queueRepo.Verify(x => x.DeleteEntity(It.IsAny<IEmrLabelOutboundQueueKey>()), Times.Never);
    }

    [Fact]
    public void CancelOrEnqueueDelete_WhenNoExistingRowAndEmrLabelIdProvided_EnqueuesDeleteByLabelId()
    {
        _queueRepo
            .Setup(x => x.FindPendingOrFailedByReff("TU0000000001", "09"))
            .Returns(MayBe<EmrLabelOutboundQueueModel>.None);

        EmrLabelOutboundQueueModel? saved = null;
        _queueRepo
            .Setup(x => x.SaveChanges(It.IsAny<EmrLabelOutboundQueueModel>()))
            .Callback<EmrLabelOutboundQueueModel>(q => saved = q);

        var createdAt = new DateTime(2026, 12, 9, 10, 0, 0);
        CreateSut().CancelOrEnqueueDelete(
            "RG00000001",
            "TU0000000001",
            "09",
            "Charge.Tindakan",
            "LBL01JTEST",
            createdAt);

        saved.Should().NotBeNull();
        saved!.RegId.Should().Be("RG00000001");
        saved.ReffId.Should().Be("TU0000000001");
        saved.LabelTypeId.Should().Be("09");
        saved.SourceContext.Should().Be("Charge.Tindakan");
        saved.TargetEndpoint.Should().Be("DELETE api/Label/LBL01JTEST");
        saved.ResolveEffectiveEndpoint().Should().Be("api/Label/LBL01JTEST");
        saved.IsDeleteOperation.Should().BeTrue();
        saved.PayloadJson.Should().Be("{}");
        saved.Status.Should().Be(EmrLabelQueueStatusEnum.Pending);
        saved.CreatedAt.Should().Be(createdAt);
    }

    [Fact]
    public void CancelOrEnqueueDelete_WhenNoExistingRowAndEmrLabelIdEmpty_EnqueuesFallbackDeleteByRegIdAndReffId()
    {
        _queueRepo
            .Setup(x => x.FindPendingOrFailedByReff("TU0000000001", "09"))
            .Returns(MayBe<EmrLabelOutboundQueueModel>.None);

        EmrLabelOutboundQueueModel? saved = null;
        _queueRepo
            .Setup(x => x.SaveChanges(It.IsAny<EmrLabelOutboundQueueModel>()))
            .Callback<EmrLabelOutboundQueueModel>(q => saved = q);

        CreateSut().CancelOrEnqueueDelete(
            "RG00000001",
            "TU0000000001",
            "09",
            "Charge.Tindakan",
            null);

        saved.Should().NotBeNull();
        saved!.TargetEndpoint.Should().Be("DELETE api/Label/RG00000001/TU0000000001");
        saved.ResolveEffectiveEndpoint().Should().Be("api/Label/RG00000001/TU0000000001");
        saved.IsDeleteOperation.Should().BeTrue();
        saved.PayloadJson.Should().Be("{}");
    }

    [Fact]
    public void CancelOrEnqueueDelete_WhenRegIdIsSentinelAndEmrLabelIdProvided_EnqueuesDeleteByLabelId()
    {
        _queueRepo
            .Setup(x => x.FindPendingOrFailedByReff("TU0000000001", "09"))
            .Returns(MayBe<EmrLabelOutboundQueueModel>.None);

        EmrLabelOutboundQueueModel? saved = null;
        _queueRepo
            .Setup(x => x.SaveChanges(It.IsAny<EmrLabelOutboundQueueModel>()))
            .Callback<EmrLabelOutboundQueueModel>(q => saved = q);

        CreateSut().CancelOrEnqueueDelete(
            "-",
            "TU0000000001",
            "09",
            "Igd.Tindakan",
            "LBL01JTEST");

        saved.Should().NotBeNull();
        saved!.RegId.Should().Be("-");
        saved.TargetEndpoint.Should().Be("DELETE api/Label/LBL01JTEST");
        saved.ResolveEffectiveEndpoint().Should().Be("api/Label/LBL01JTEST");
        saved.IsDeleteOperation.Should().BeTrue();
        saved.PayloadJson.Should().Be("{}");
    }
}
