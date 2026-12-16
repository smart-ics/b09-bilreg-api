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

    public void CancelOrEnqueueDelete(
        string regId,
        string reffId,
        string labelTypeId,
        string sourceContext,
        string? emrLabelId,
        DateTime createdAt = default)
    {
        var hasRegId = !string.IsNullOrWhiteSpace(regId) && regId.Trim() != "-";
        var hasEmrLabelId = !string.IsNullOrWhiteSpace(emrLabelId);
        if (!hasRegId && !hasEmrLabelId)
            return;

        Guard.Against.NullOrWhiteSpace(reffId, nameof(reffId));
        Guard.Against.NullOrWhiteSpace(labelTypeId, nameof(labelTypeId));
        Guard.Against.NullOrWhiteSpace(sourceContext, nameof(sourceContext));

        var effectiveRegId = hasRegId ? regId : "-";
        var deleteTargetEndpoint = hasEmrLabelId
            ? $"{EmrLabelOutboundQueueModel.DeleteEndpointPrefix}api/Label/{emrLabelId!.Trim()}"
            : $"{EmrLabelOutboundQueueModel.DeleteEndpointPrefix}api/Label/{effectiveRegId}/{reffId}";

        var existingOpt = _queueRepo.FindPendingOrFailedByReff(reffId, labelTypeId);
        var cancelledPendingPost = false;

        if (existingOpt.HasValue)
        {
            var existing = existingOpt.Value;
            if (existing.IsDeleteOperation)
            {
                if (hasEmrLabelId)
                {
                    existing.RefreshPayload("{}", deleteTargetEndpoint);
                    _queueRepo.SaveChanges(existing);
                }
                return;
            }

            _queueRepo.DeleteEntity(existing);
            cancelledPendingPost = true;
        }

        if (!hasEmrLabelId && cancelledPendingPost)
            return;

        var deleteQueue = EmrLabelOutboundQueueModel.Create(
            effectiveRegId,
            reffId,
            labelTypeId,
            sourceContext,
            "{}",
            deleteTargetEndpoint,
            createdAt);
        _queueRepo.SaveChanges(deleteQueue);
    }
}
