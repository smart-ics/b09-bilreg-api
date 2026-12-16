using Ardalis.GuardClauses;
using Bilreg.Domain.Shared.EmrOrderImpleFeature;

namespace Bilreg.Application.Shared.EmrOrderImpleFeature;

public class EmrOrderImpleOutboundEnqueueService : IEmrOrderImpleOutboundEnqueueService
{
    private readonly IEmrOrderImpleOutboundQueueRepo _queueRepo;

    public EmrOrderImpleOutboundEnqueueService(IEmrOrderImpleOutboundQueueRepo queueRepo)
    {
        _queueRepo = queueRepo ?? throw new ArgumentNullException(nameof(queueRepo));
    }

    public string EnqueueDelete(
        string regId,
        string chartOrderItemId,
        string impleId,
        int maxRetryCount = EmrOrderImpleOutboundQueueModel.DefaultMaxRetryCount,
        DateTime createdAt = default)
    {
        Guard.Against.NullOrWhiteSpace(regId, nameof(regId));
        Guard.Against.NullOrWhiteSpace(chartOrderItemId, nameof(chartOrderItemId));
        Guard.Against.NullOrWhiteSpace(impleId, nameof(impleId));

        var existingOpt = _queueRepo.FindPendingOrFailedByImple(impleId.Trim(), chartOrderItemId.Trim());
        if (existingOpt.HasValue)
            return existingOpt.Value.QueueId;

        var queue = EmrOrderImpleOutboundQueueModel.Create(
            regId,
            chartOrderItemId,
            impleId,
            maxRetryCount,
            createdAt);

        _queueRepo.SaveChanges(queue);
        return queue.QueueId;
    }

    public void RemovePendingByImple(string impleId, string chartOrderItemId)
    {
        if (string.IsNullOrWhiteSpace(impleId) || string.IsNullOrWhiteSpace(chartOrderItemId))
            return;

        var existingOpt = _queueRepo.FindPendingOrFailedByImple(impleId.Trim(), chartOrderItemId.Trim());
        if (existingOpt.HasValue)
            _queueRepo.DeleteEntity(existingOpt.Value);
    }
}
