using Bilreg.Domain.Shared.EmrLabelFeature;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.Shared.EmrLabelFeature;

public class EmrLabelOutboundQueueModelTest
{
    [Fact]
    public void Create_SetsInitialPendingStateAndDefaults()
    {
        var createdAt = new DateTime(2026, 12, 3, 9, 0, 0);
        var queue = EmrLabelOutboundQueueModel.Create(
            regId: "RG00000001",
            reffId: "TU0000000001",
            labelTypeId: "09",
            sourceContext: "Charge.Tindakan",
            payloadJson: "{\"reffId\":\"TU0000000001\"}",
            createdAt: createdAt);

        queue.QueueId.Should().StartWith("ELQ");
        queue.RegId.Should().Be("RG00000001");
        queue.ReffId.Should().Be("TU0000000001");
        queue.LabelTypeId.Should().Be("09");
        queue.SourceContext.Should().Be("Charge.Tindakan");
        queue.TargetEndpoint.Should().Be(EmrLabelOutboundQueueModel.DefaultTargetEndpoint);
        queue.TargetEndpoint.Should().Be("api/Label/genLabelFromBilreg");
        queue.PayloadJson.Should().Be("{\"reffId\":\"TU0000000001\"}");
        queue.Status.Should().Be(EmrLabelQueueStatusEnum.Pending);
        queue.RetryCount.Should().Be(0);
        queue.LastError.Should().BeEmpty();
        queue.CreatedAt.Should().Be(createdAt);
        queue.LastRetryAt.Year.Should().Be(3000);
        queue.ProcessedAt.Year.Should().Be(3000);
    }

    [Fact]
    public void Create_WithCustomTargetEndpoint_UsesProvidedEndpoint()
    {
        var queue = EmrLabelOutboundQueueModel.Create(
            "RG00000001",
            "TU0000000001",
            "09",
            "Charge.Tindakan",
            "{}",
            targetEndpoint: "api/Label/custom");

        queue.TargetEndpoint.Should().Be("api/Label/custom");
    }

    [Theory]
    [InlineData("", "TU001", "09", "Charge.Tindakan", "{}")]
    [InlineData("RG001", "", "09", "Charge.Tindakan", "{}")]
    [InlineData("RG001", "TU001", "", "Charge.Tindakan", "{}")]
    [InlineData("RG001", "TU001", "09", "", "{}")]
    [InlineData("RG001", "TU001", "09", "Charge.Tindakan", "")]
    public void Create_WithInvalidArguments_Throws(
        string regId,
        string reffId,
        string labelTypeId,
        string sourceContext,
        string payloadJson)
    {
        var act = () => EmrLabelOutboundQueueModel.Create(
            regId, reffId, labelTypeId, sourceContext, payloadJson);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Rehydrate_RestoresAllProperties()
    {
        var createdAt = new DateTime(2026, 12, 3, 9, 0, 0);
        var lastRetryAt = new DateTime(2026, 12, 3, 9, 5, 0);
        var processedAt = new DateTime(2026, 12, 3, 9, 5, 0);

        var queue = EmrLabelOutboundQueueModel.Rehydrate(
            "ELQ000000001",
            "RG00000001",
            "TU0000000001",
            "09",
            "Charge.Tindakan",
            "api/Label/genLabelFromBilreg",
            "{\"k\":1}",
            EmrLabelQueueStatusEnum.Failed,
            2,
            "timeout",
            createdAt,
            lastRetryAt,
            processedAt);

        queue.QueueId.Should().Be("ELQ000000001");
        queue.RegId.Should().Be("RG00000001");
        queue.ReffId.Should().Be("TU0000000001");
        queue.LabelTypeId.Should().Be("09");
        queue.SourceContext.Should().Be("Charge.Tindakan");
        queue.TargetEndpoint.Should().Be("api/Label/genLabelFromBilreg");
        queue.PayloadJson.Should().Be("{\"k\":1}");
        queue.Status.Should().Be(EmrLabelQueueStatusEnum.Failed);
        queue.RetryCount.Should().Be(2);
        queue.LastError.Should().Be("timeout");
        queue.CreatedAt.Should().Be(createdAt);
        queue.LastRetryAt.Should().Be(lastRetryAt);
        queue.ProcessedAt.Should().Be(processedAt);
    }

    [Fact]
    public void RefreshPayload_FromPending_UpdatesPayloadAndKeepsPending()
    {
        var queue = CreateSample();

        queue.RefreshPayload("{\"updated\":true}");

        queue.PayloadJson.Should().Be("{\"updated\":true}");
        queue.TargetEndpoint.Should().Be(EmrLabelOutboundQueueModel.DefaultTargetEndpoint);
        queue.Status.Should().Be(EmrLabelQueueStatusEnum.Pending);
        queue.RetryCount.Should().Be(0);
        queue.LastError.Should().BeEmpty();
    }

    [Fact]
    public void RefreshPayload_FromFailed_ResetsToPendingAndClearsRetryAndError()
    {
        var queue = CreateSample();
        queue.MarkProcessing();
        queue.MarkFailed("HTTP 500");

        queue.RefreshPayload("{\"updated\":true}", "api/Label/v2");

        queue.PayloadJson.Should().Be("{\"updated\":true}");
        queue.TargetEndpoint.Should().Be("api/Label/v2");
        queue.Status.Should().Be(EmrLabelQueueStatusEnum.Pending);
        queue.RetryCount.Should().Be(0);
        queue.LastError.Should().BeEmpty();
    }

    [Fact]
    public void RefreshPayload_FromProcessing_Throws()
    {
        var queue = CreateSample();
        queue.MarkProcessing();

        var act = () => queue.RefreshPayload("{\"updated\":true}");

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void RefreshPayload_WithEmptyPayload_Throws()
    {
        var queue = CreateSample();

        var act = () => queue.RefreshPayload("   ");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void MarkProcessing_FromPendingOrFailed_TransitionsToProcessing()
    {
        var queue = CreateSample();
        queue.MarkProcessing();
        queue.Status.Should().Be(EmrLabelQueueStatusEnum.Processing);

        queue.MarkFailed("err");
        queue.MarkProcessing();
        queue.Status.Should().Be(EmrLabelQueueStatusEnum.Processing);
    }

    [Fact]
    public void MarkProcessing_FromProcessing_Throws()
    {
        var queue = CreateSample();
        queue.MarkProcessing();

        var act = () => queue.MarkProcessing();

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void MarkFailed_FromProcessing_IncrementsRetryAndTruncatesErrorTo500Chars()
    {
        var queue = CreateSample();
        queue.MarkProcessing();
        var failedAt = new DateTime(2026, 12, 3, 9, 10, 0);

        queue.MarkFailed(new string('x', 650), failedAt);

        queue.Status.Should().Be(EmrLabelQueueStatusEnum.Failed);
        queue.RetryCount.Should().Be(1);
        queue.LastError.Length.Should().Be(500);
        queue.LastRetryAt.Should().Be(failedAt);
        queue.ProcessedAt.Should().Be(failedAt);

        queue.MarkProcessing();
        queue.MarkFailed("   ");

        queue.RetryCount.Should().Be(2);
        queue.LastError.Should().Be("EMR label send failed");
    }

    [Fact]
    public void MarkFailed_FromPending_Throws()
    {
        var queue = CreateSample();

        var act = () => queue.MarkFailed("err");

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Key_CreatesKeyWithQueueId()
    {
        var key = EmrLabelOutboundQueueModel.Key("ELQ000000001");

        key.QueueId.Should().Be("ELQ000000001");
    }

    [Theory]
    [InlineData("DELETE api/Label/LBL001", true, "api/Label/LBL001")]
    [InlineData("delete api/Label/RG001/TU001", true, "api/Label/RG001/TU001")]
    [InlineData("api/Label/genLabelFromBilreg", false, "api/Label/genLabelFromBilreg")]
    public void IsDeleteOperation_And_ResolveEffectiveEndpoint_WorkAsExpected(
        string targetEndpoint,
        bool expectedIsDelete,
        string expectedEffectiveEndpoint)
    {
        var queue = EmrLabelOutboundQueueModel.Create(
            "RG00000001",
            "TU0000000001",
            "09",
            "Charge.Tindakan",
            "{}",
            targetEndpoint: targetEndpoint);

        EmrLabelOutboundQueueModel.DeleteEndpointPrefix.Should().Be("DELETE ");
        queue.IsDeleteOperation.Should().Be(expectedIsDelete);
        queue.ResolveEffectiveEndpoint().Should().Be(expectedEffectiveEndpoint);
    }

    private static EmrLabelOutboundQueueModel CreateSample()
        => EmrLabelOutboundQueueModel.Create(
            "RG00000001",
            "TU0000000001",
            "09",
            "Charge.Tindakan",
            "{}");
}
