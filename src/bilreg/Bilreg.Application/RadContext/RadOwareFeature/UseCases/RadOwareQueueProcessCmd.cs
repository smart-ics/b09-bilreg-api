using MediatR;

namespace Bilreg.Application.RadContext.RadOwareFeature.UseCases;

public record RadOwareQueueProcessCmd(int? BatchSize, string? UserId, int? MaxRetryCount = null)
    : IRequest<RadOwareProcessBatchResult>;

public class RadOwareQueueProcessHandler : IRequestHandler<RadOwareQueueProcessCmd, RadOwareProcessBatchResult>
{
    public const string DefaultWorkerUserId = "OWARE-WORKER";
    private const int DefaultBatchSize = 20;

    private readonly IRadOwareQueueProcessor _processor;

    public RadOwareQueueProcessHandler(IRadOwareQueueProcessor processor)
    {
        _processor = processor;
    }

    public Task<RadOwareProcessBatchResult> Handle(
        RadOwareQueueProcessCmd request,
        CancellationToken cancellationToken)
    {
        var batchSize = request.BatchSize is null or < 1 ? DefaultBatchSize : request.BatchSize.Value;
        var actor = string.IsNullOrWhiteSpace(request.UserId)
            ? DefaultWorkerUserId
            : request.UserId;
        var maxRetry = request.MaxRetryCount is null or < 1 ? 3 : request.MaxRetryCount.Value;

        var result = _processor.ProcessBatch(batchSize, actor, maxRetry);
        return Task.FromResult(result);
    }
}
