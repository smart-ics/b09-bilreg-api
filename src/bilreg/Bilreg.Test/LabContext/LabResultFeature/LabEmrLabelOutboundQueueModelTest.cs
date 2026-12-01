using Bilreg.Domain.LabContext.LabResultFeature;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.LabContext.LabResultFeature;

public class LabEmrLabelOutboundQueueModelTest
{
    [Fact]
    public void Create_SetsInitialPendingState()
    {
        var createdAt = new DateTime(2026, 11, 30, 10, 0, 0);
        var queue = LabEmrLabelOutboundQueueModel.Create(
            orderId: "LBO000000001",
            resultDocumentId: "LRD000000001",
            versionNo: 1,
            billingTindakanId: "TU0000000001",
            discipline: "PK",
            payloadJson: "{\"reffId\":\"TU0000000001\"}",
            createdAt: createdAt);

        queue.QueueId.Should().StartWith("LEQ");
        queue.OrderId.Should().Be("LBO000000001");
        queue.ResultDocumentId.Should().Be("LRD000000001");
        queue.VersionNo.Should().Be(1);
        queue.BillingTindakanId.Should().Be("TU0000000001");
        queue.Discipline.Should().Be("PK");
        queue.PayloadJson.Should().Be("{\"reffId\":\"TU0000000001\"}");
        queue.Status.Should().Be(LabEmrLabelQueueStatusEnum.Pending);
        queue.RetryCount.Should().Be(0);
        queue.LastError.Should().BeEmpty();
        queue.CreatedAt.Should().Be(createdAt);
        queue.LastRetryAt.Year.Should().Be(3000);
        queue.ProcessedAt.Year.Should().Be(3000);
    }

    [Theory]
    [InlineData("", "LRD001", 1, "TU001", "PK", "{}")]
    [InlineData("LBO001", "", 1, "TU001", "PK", "{}")]
    [InlineData("LBO001", "LRD001", 0, "TU001", "PK", "{}")]
    [InlineData("LBO001", "LRD001", 1, "", "PK", "{}")]
    [InlineData("LBO001", "LRD001", 1, "TU001", "", "{}")]
    [InlineData("LBO001", "LRD001", 1, "TU001", "PK", "")]
    public void Create_WithInvalidArguments_Throws(
        string orderId,
        string resultDocumentId,
        int versionNo,
        string billingTindakanId,
        string discipline,
        string payloadJson)
    {
        var act = () => LabEmrLabelOutboundQueueModel.Create(
            orderId, resultDocumentId, versionNo, billingTindakanId, discipline, payloadJson);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void MarkProcessing_FromPending_TransitionsToProcessing()
    {
        var queue = CreateSample();

        queue.MarkProcessing();

        queue.Status.Should().Be(LabEmrLabelQueueStatusEnum.Processing);
    }

    [Fact]
    public void MarkProcessing_FromFailed_TransitionsToProcessing()
    {
        var queue = CreateSample();
        queue.MarkProcessing();
        queue.MarkFailed("timeout");

        queue.MarkProcessing();

        queue.Status.Should().Be(LabEmrLabelQueueStatusEnum.Processing);
    }

    [Fact]
    public void MarkProcessing_FromSucceeded_Throws()
    {
        var queue = CreateSample();
        queue.MarkProcessing();
        queue.MarkSucceeded();

        var act = () => queue.MarkProcessing();

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void MarkSucceeded_FromProcessing_UpdatesStatusAndClearsLastError()
    {
        var queue = CreateSample();
        queue.MarkProcessing();
        queue.MarkFailed("transient error");
        queue.MarkProcessing();

        var processedAt = new DateTime(2026, 11, 30, 10, 5, 0);
        queue.MarkSucceeded(processedAt);

        queue.Status.Should().Be(LabEmrLabelQueueStatusEnum.Succeeded);
        queue.LastError.Should().BeEmpty();
        queue.ProcessedAt.Should().Be(processedAt);
    }

    [Fact]
    public void MarkSucceeded_FromPending_Throws()
    {
        var queue = CreateSample();

        var act = () => queue.MarkSucceeded();

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void MarkFailed_FromProcessing_IncrementsRetryCountAndRecordsError()
    {
        var queue = CreateSample();
        queue.MarkProcessing();

        var failedAt = new DateTime(2026, 11, 30, 10, 2, 0);
        queue.MarkFailed("HTTP 503 Service Unavailable", failedAt);

        queue.Status.Should().Be(LabEmrLabelQueueStatusEnum.Failed);
        queue.RetryCount.Should().Be(1);
        queue.LastError.Should().Be("HTTP 503 Service Unavailable");
        queue.LastRetryAt.Should().Be(failedAt);
        queue.ProcessedAt.Should().Be(failedAt);

        queue.MarkProcessing();
        queue.MarkFailed("   ");

        queue.RetryCount.Should().Be(2);
        queue.LastError.Should().Be("EMR label send failed");
    }

    [Fact]
    public void MarkFailed_TruncatesErrorTo500Characters()
    {
        var queue = CreateSample();
        queue.MarkProcessing();
        var longError = new string('x', 650);

        queue.MarkFailed(longError);

        queue.LastError.Length.Should().Be(500);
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
        var key = LabEmrLabelOutboundQueueModel.Key("LEQ000000001");

        key.QueueId.Should().Be("LEQ000000001");
    }

    private static LabEmrLabelOutboundQueueModel CreateSample()
        => LabEmrLabelOutboundQueueModel.Create(
            "LBO000000001",
            "LRD000000001",
            1,
            "TU0000000001",
            "PK",
            "{}");
}
