using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Infrastructure.LabContext.LabResultFeature;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Bilreg.Api.HostedServices;

public class LabEmrLabelOutboundWorker : BackgroundService
{
    public const int DefaultBatchSize = 20;
    public const int DefaultIntervalSeconds = 15;
    public const int DefaultMaxRetryCount = 5;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<LabEmrLabelOutboundOptions> _options;
    private readonly ILogger<LabEmrLabelOutboundWorker> _logger;

    public LabEmrLabelOutboundWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<LabEmrLabelOutboundOptions> options,
        ILogger<LabEmrLabelOutboundWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    public virtual async Task<LabEmrLabelProcessBatchResult?> ProcessBatchOnce(
        CancellationToken cancellationToken = default)
    {
        var opt = _options.Value;
        if (!opt.WorkerEnabled)
            return null;

        try
        {
            var batchSize = opt.BatchSize > 0 ? opt.BatchSize : DefaultBatchSize;
            var maxRetry = opt.MaxRetryCount > 0 ? opt.MaxRetryCount : DefaultMaxRetryCount;

            using var scope = _scopeFactory.CreateScope();
            var processor = scope.ServiceProvider.GetRequiredService<LabEmrLabelQueueProcessor>();
            var result = await processor.ProcessBatch(batchSize, maxRetry, cancellationToken);

            if (result.ProcessedCount > 0)
            {
                _logger.LogInformation(
                    "LabEmrLabelOutboundWorker processed {ProcessedCount} items (Succeeded: {SucceededCount}, Failed: {FailedCount}).",
                    result.ProcessedCount,
                    result.SucceededCount,
                    result.FailedCount);
            }

            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "LabEmrLabelOutboundWorker encountered an error while processing queue batch.");
            return null;
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("LabEmrLabelOutboundWorker started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            var opt = _options.Value;
            var intervalSec = opt.IntervalSeconds > 0 ? opt.IntervalSeconds : DefaultIntervalSeconds;

            try
            {
                await ProcessBatchOnce(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(intervalSec), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        _logger.LogInformation("LabEmrLabelOutboundWorker stopped.");
    }
}
