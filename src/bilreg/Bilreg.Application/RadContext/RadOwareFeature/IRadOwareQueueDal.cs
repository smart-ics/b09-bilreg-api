using Bilreg.Domain.RadContext.RadOwareFeature;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Application.RadContext.RadOwareFeature;

public interface IRadOwareQueueDal :
    IInsert<RadOwareQueueDto>,
    IUpdate<RadOwareQueueDto>,
    IGetData<RadOwareQueueDto, IRadOwareQueueKey>
{
    RadOwareQueueDto? GetByOrderId(string orderId);
    IEnumerable<RadOwareQueueDto> ListProcessable(int batchSize, int maxRetryCount = 3);
}
