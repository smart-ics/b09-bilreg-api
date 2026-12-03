using Bilreg.Api.Configurations;
using Bilreg.Api.HostedServices;
using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.Shared.EmrLabelFeature;
using Bilreg.Infrastructure.Shared.EmrLabelFeature;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.Shared.EmrLabelFeature;

public class EmrLabelOutboundWorkerTest
{
    private readonly Mock<IServiceScopeFactory> _scopeFactoryMock = new();
    private readonly Mock<IServiceScope> _scopeMock = new();
    private readonly Mock<IServiceProvider> _serviceProviderMock = new();
    private readonly Mock<ILogger<EmrLabelOutboundWorker>> _loggerMock = new();

    private readonly Mock<IEmrLabelOutboundQueueRepo> _queueRepoMock = new();
    private readonly Mock<IEmrLabelOutboundGateway> _gatewayMock = new();

    private readonly EmrLabelQueueProcessor _processor;

    public EmrLabelOutboundWorkerTest()
    {
        _processor = new EmrLabelQueueProcessor(
            _queueRepoMock.Object,
            _gatewayMock.Object);

        _serviceProviderMock
            .Setup(sp => sp.GetService(typeof(EmrLabelQueueProcessor)))
            .Returns(_processor);

        _scopeMock.Setup(s => s.ServiceProvider).Returns(_serviceProviderMock.Object);
        _scopeFactoryMock.Setup(f => f.CreateScope()).Returns(_scopeMock.Object);
    }

    private static IOptions<GenericEmrLabelOutboundOptions> CreateOptions(
        bool workerEnabled = true,
        int intervalSeconds = 15,
        int maxRetryCount = 5,
        int batchSize = 20)
        => Options.Create(new GenericEmrLabelOutboundOptions
        {
            WorkerEnabled = workerEnabled,
            IntervalSeconds = intervalSeconds,
            MaxRetryCount = maxRetryCount,
            BatchSize = batchSize
        });

    [Fact]
    public async Task ProcessBatchOnce_WhenWorkerDisabled_ReturnsNullAndDoesNotCreateScope()
    {
        var sut = new EmrLabelOutboundWorker(
            _scopeFactoryMock.Object,
            CreateOptions(workerEnabled: false),
            _loggerMock.Object);

        var result = await sut.ProcessBatchOnce();

        result.Should().BeNull();
        _scopeFactoryMock.Verify(f => f.CreateScope(), Times.Never);
    }

    [Fact]
    public async Task ProcessBatchOnce_WhenWorkerEnabled_OpensScopeAndProcessesBatchWithConfiguredOptions()
    {
        var sut = new EmrLabelOutboundWorker(
            _scopeFactoryMock.Object,
            CreateOptions(workerEnabled: true, maxRetryCount: 7, batchSize: 15),
            _loggerMock.Object);

        _queueRepoMock
            .Setup(q => q.ListProcessable(15, 7))
            .Returns([]);

        var result = await sut.ProcessBatchOnce();

        result.Should().NotBeNull();
        result!.ProcessedCount.Should().Be(0);
        _scopeFactoryMock.Verify(f => f.CreateScope(), Times.Once);
        _queueRepoMock.Verify(q => q.ListProcessable(15, 7), Times.Once);
    }

    [Fact]
    public async Task ProcessBatchOnce_WhenItemsProcessed_LogsStructuredInformation()
    {
        var queue = EmrLabelOutboundQueueModel.Create(
            "RG0001", "TDK001", "09", "Charge.Tindakan", "{\"reffId\":\"TDK001\"}");

        _queueRepoMock.Setup(q => q.ListProcessable(20, 5)).Returns([queue]);
        _queueRepoMock.Setup(q => q.LoadEntity(It.IsAny<IEmrLabelOutboundQueueKey>()))
            .Returns(MayBe.From(queue));
        _gatewayMock.Setup(g => g.Send(queue.TargetEndpoint, queue.PayloadJson, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrLabelGatewayResult(true, null, "01JLBL001"));

        var sut = new EmrLabelOutboundWorker(
            _scopeFactoryMock.Object,
            CreateOptions(workerEnabled: true),
            _loggerMock.Object);

        var result = await sut.ProcessBatchOnce();

        result.Should().NotBeNull();
        result!.ProcessedCount.Should().Be(1);
        result.SucceededCount.Should().Be(1);

        _loggerMock.Verify(
            x => x.Log(
                LogLevel.Information,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, _) => v.ToString()!.Contains("processed 1 items")),
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task ProcessBatchOnce_WhenExceptionThrown_CatchesLogsWarningAndReturnsNull()
    {
        var sut = new EmrLabelOutboundWorker(
            _scopeFactoryMock.Object,
            CreateOptions(workerEnabled: true),
            _loggerMock.Object);

        _queueRepoMock
            .Setup(q => q.ListProcessable(It.IsAny<int>(), It.IsAny<int>()))
            .Throws(new InvalidOperationException("Simulated database failure"));

        var result = await sut.ProcessBatchOnce();

        result.Should().BeNull();
        _scopeFactoryMock.Verify(f => f.CreateScope(), Times.Once);

        _loggerMock.Verify(
            x => x.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, _) => v.ToString()!.Contains("error while processing")),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task StartAsync_And_StopAsync_RunsAndTerminatesGracefully()
    {
        using var cts = new CancellationTokenSource();
        var sut = new EmrLabelOutboundWorker(
            _scopeFactoryMock.Object,
            CreateOptions(workerEnabled: true, intervalSeconds: 1),
            _loggerMock.Object);

        _queueRepoMock
            .Setup(q => q.ListProcessable(It.IsAny<int>(), It.IsAny<int>()))
            .Returns([]);

        await sut.StartAsync(cts.Token);
        await Task.Delay(50);
        await sut.StopAsync(CancellationToken.None);

        _scopeFactoryMock.Verify(f => f.CreateScope(), Times.AtLeastOnce);
    }

    [Fact]
    public void AddInfrastructure_RegistersAllGenericEmrLabelServicesAndBindsOptions()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Emr:BaseApiUrl"] = "https://emr.test.local/api",
                ["GenericEmrLabelOutbound:WorkerEnabled"] = "false",
                ["GenericEmrLabelOutbound:IntervalSeconds"] = "42",
                ["GenericEmrLabelOutbound:MaxRetryCount"] = "8",
                ["GenericEmrLabelOutbound:BatchSize"] = "30"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(config);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var sp = scope.ServiceProvider;

        sp.GetRequiredService<IEmrLabelOutboundQueueDal>().Should().BeOfType<EmrLabelOutboundQueueDal>();
        sp.GetRequiredService<IEmrLabelOutboundQueueRepo>().Should().BeOfType<EmrLabelOutboundQueueRepo>();
        sp.GetRequiredService<IEmrLabelOutboundEnqueueService>().Should().BeOfType<EmrLabelOutboundEnqueueService>();
        sp.GetRequiredService<IEmrLabelOutboundGateway>().Should().BeOfType<EmrLabelOutboundGateway>();
        sp.GetRequiredService<EmrLabelQueueProcessor>().Should().NotBeNull();

        var options = sp.GetRequiredService<IOptions<GenericEmrLabelOutboundOptions>>().Value;
        options.WorkerEnabled.Should().BeFalse();
        options.IntervalSeconds.Should().Be(42);
        options.MaxRetryCount.Should().Be(8);
        options.BatchSize.Should().Be(30);

        provider.GetServices<IHostedService>()
            .Should().Contain(s => s is EmrLabelOutboundWorker);
    }
}
