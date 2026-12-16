using Bilreg.Domain.Shared.EmrOrderImpleFeature;
using Nuna.Lib.DataAccessHelper;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Application.Shared.EmrOrderImpleFeature;

public interface IEmrOrderImpleOutboundQueueRepo :
    ISaveChange<EmrOrderImpleOutboundQueueModel>,
    ILoadEntity<EmrOrderImpleOutboundQueueModel, IEmrOrderImpleOutboundQueueKey>,
    IDeleteEntity<IEmrOrderImpleOutboundQueueKey>
{
    IEnumerable<EmrOrderImpleOutboundQueueModel> ListProcessable(int batchSize, int maxRetryCount = EmrOrderImpleOutboundQueueModel.DefaultMaxRetryCount);

    MayBe<EmrOrderImpleOutboundQueueModel> FindPendingOrFailedByImple(string impleId, string chartOrderItemId);
}
