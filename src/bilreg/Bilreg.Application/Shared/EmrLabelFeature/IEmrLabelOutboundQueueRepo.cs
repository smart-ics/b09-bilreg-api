using Bilreg.Domain.Shared.EmrLabelFeature;
using Nuna.Lib.DataAccessHelper;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Application.Shared.EmrLabelFeature;

public interface IEmrLabelOutboundQueueRepo :
    ISaveChange<EmrLabelOutboundQueueModel>,
    ILoadEntity<EmrLabelOutboundQueueModel, IEmrLabelOutboundQueueKey>,
    IDeleteEntity<IEmrLabelOutboundQueueKey>
{
    IEnumerable<EmrLabelOutboundQueueModel> ListProcessable(int batchSize, int maxRetryCount = 5);

    MayBe<EmrLabelOutboundQueueModel> FindPendingOrFailedByReff(string reffId, string labelTypeId);
}
