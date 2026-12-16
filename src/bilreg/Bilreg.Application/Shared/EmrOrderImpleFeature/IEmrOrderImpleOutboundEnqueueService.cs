using Bilreg.Domain.Shared.EmrOrderImpleFeature;

namespace Bilreg.Application.Shared.EmrOrderImpleFeature;

public interface IEmrOrderImpleOutboundEnqueueService
{
    string EnqueueDelete(
        string regId,
        string chartOrderItemId,
        string impleId,
        int maxRetryCount = EmrOrderImpleOutboundQueueModel.DefaultMaxRetryCount,
        DateTime createdAt = default);

    void RemovePendingByImple(string impleId, string chartOrderItemId);
}
