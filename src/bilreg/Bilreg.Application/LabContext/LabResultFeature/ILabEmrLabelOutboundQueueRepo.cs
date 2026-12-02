using Bilreg.Domain.LabContext.LabResultFeature;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Application.LabContext.LabResultFeature;

public interface ILabEmrLabelOutboundQueueRepo :
    ISaveChange<LabEmrLabelOutboundQueueModel>,
    ILoadEntity<LabEmrLabelOutboundQueueModel, ILabEmrLabelOutboundQueueKey>
{
    IEnumerable<LabEmrLabelOutboundQueueModel> ListProcessable(int batchSize, int maxRetryCount = 5);
}
