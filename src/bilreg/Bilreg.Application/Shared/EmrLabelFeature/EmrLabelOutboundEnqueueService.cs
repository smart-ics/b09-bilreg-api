using Ardalis.GuardClauses;
using Bilreg.Domain.Shared.EmrLabelFeature;

namespace Bilreg.Application.Shared.EmrLabelFeature;

public class EmrLabelOutboundEnqueueService : IEmrLabelOutboundEnqueueService
{
    private readonly IEmrLabelOutboundQueueRepo _queueRepo;

    public EmrLabelOutboundEnqueueService(IEmrLabelOutboundQueueRepo queueRepo)
    {
        _queueRepo = queueRepo ?? throw new ArgumentNullException(nameof(queueRepo));
    }

    public string EnqueueOrUpdate(
        string regId,
        string reffId,
        string labelTypeId,
        string sourceContext,
        string payloadJson,
        string? targetEndpoint = null,
        DateTime createdAt = default)
    {
        Guard.Against.NullOrWhiteSpace(regId, nameof(regId));
        Guard.Against.NullOrWhiteSpace(reffId, nameof(reffId));
        Guard.Against.NullOrWhiteSpace(labelTypeId, nameof(labelTypeId));
        Guard.Against.NullOrWhiteSpace(sourceContext, nameof(sourceContext));
        Guard.Against.NullOrWhiteSpace(payloadJson, nameof(payloadJson));

        var existingOpt = _queueRepo.FindPendingOrFailedByReff(reffId, labelTypeId);
        if (existingOpt.HasValue)
        {
            var existing = existingOpt.Value;
            existing.RefreshPayload(payloadJson, targetEndpoint);
            _queueRepo.SaveChanges(existing);
            return existing.QueueId;
        }

        var queue = EmrLabelOutboundQueueModel.Create(
            regId,
            reffId,
            labelTypeId,
            sourceContext,
            payloadJson,
            targetEndpoint,
            createdAt);
        _queueRepo.SaveChanges(queue);
        return queue.QueueId;
    }
}
