using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.Shared.EmrOrderImpleFeature;
using MassTransit;
using Microsoft.Extensions.Logging;
using MyHospital.MsgContract.Emr.MedisEvents;

namespace Bilreg.Api.Consumers;

public class ChartOrderTindakanConsumer :
    IConsumer<ChartAddedNotifEvent>,
    IConsumer<ChartUpdatedNotifEvent>
{
    private readonly IEmrOrderTdkGateway _emrOrderTdkGateway;
    private readonly IEmrOrderTdkAutoGenerateService _autoGenerateService;
    private readonly ITindakanTimelineRefreshPublisher _timelineRefreshPublisher;
    private readonly ILogger<ChartOrderTindakanConsumer> _logger;

    public ChartOrderTindakanConsumer(
        IEmrOrderTdkGateway emrOrderTdkGateway,
        IEmrOrderTdkAutoGenerateService autoGenerateService,
        ITindakanTimelineRefreshPublisher timelineRefreshPublisher,
        ILogger<ChartOrderTindakanConsumer> logger)
    {
        _emrOrderTdkGateway = emrOrderTdkGateway;
        _autoGenerateService = autoGenerateService;
        _timelineRefreshPublisher = timelineRefreshPublisher;
        _logger = logger;
    }

    public Task Consume(ConsumeContext<ChartAddedNotifEvent> context)
        => HandleChartAsync(context.Message.chartId, context.CancellationToken);

    public Task Consume(ConsumeContext<ChartUpdatedNotifEvent> context)
        => HandleChartAsync(context.Message.chartId, context.CancellationToken);

    private async Task HandleChartAsync(string? chartId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(chartId))
            return;

        var normalizedChartId = chartId.Trim();
        var queryResult = await _emrOrderTdkGateway.GetByChartAsync(normalizedChartId, cancellationToken);
        if (!queryResult.Success)
        {
            _logger.LogWarning(
                "Failed to fetch chart orders from EMR25 for ChartId {ChartId}: {Error}",
                normalizedChartId,
                queryResult.ErrorMessage);
            throw new InvalidOperationException(
                queryResult.ErrorMessage ?? $"Gagal mengambil order tindakan dari EMR25 untuk Chart '{normalizedChartId}'.");
        }

        if (queryResult.Orders.Count == 0)
            return;

        await _autoGenerateService.TryAutoGenerateByChartAsync(normalizedChartId, cancellationToken);

        var targets = queryResult.Orders
            .Where(o => !string.IsNullOrWhiteSpace(o.RegId))
            .Select(o => (RegId: o.RegId.Trim(), LayananId: o.LayananId?.Trim() ?? string.Empty))
            .Distinct()
            .ToList();

        foreach (var (regId, layananId) in targets)
        {
            await _timelineRefreshPublisher.PublishRefreshHint(regId, layananId, "OrderChanged", cancellationToken);
        }
    }
}
