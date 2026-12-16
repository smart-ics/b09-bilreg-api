using Bilreg.Application.Shared.EmrOrderImpleFeature;
using Bilreg.Domain.Shared.EmrOrderImpleFeature;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Infrastructure.Shared.EmrOrderImpleFeature;

public class EmrOrderImpleOutboundQueueRepo : IEmrOrderImpleOutboundQueueRepo
{
    private readonly IEmrOrderImpleOutboundQueueDal _dal;

    public EmrOrderImpleOutboundQueueRepo(IEmrOrderImpleOutboundQueueDal dal)
    {
        _dal = dal;
    }

    public void SaveChanges(EmrOrderImpleOutboundQueueModel model)
    {
        var dto = EmrOrderImpleOutboundQueueDto.FromModel(model);
        LoadEntity(model)
            .Match(
                onSome: _ => _dal.Update(dto),
                onNone: () => _dal.Insert(dto));
    }

    public MayBe<EmrOrderImpleOutboundQueueModel> LoadEntity(IEmrOrderImpleOutboundQueueKey key)
    {
        var dto = _dal.GetData(key);
        return dto is null
            ? MayBe<EmrOrderImpleOutboundQueueModel>.None
            : MayBe.From(dto.ToModel());
    }

    public void DeleteEntity(IEmrOrderImpleOutboundQueueKey key)
        => _dal.Delete(key);

    public IEnumerable<EmrOrderImpleOutboundQueueModel> ListProcessable(
        int batchSize,
        int maxRetryCount = EmrOrderImpleOutboundQueueModel.DefaultMaxRetryCount)
        => _dal.ListProcessable(batchSize, maxRetryCount).Select(x => x.ToModel()).ToList();

    public MayBe<EmrOrderImpleOutboundQueueModel> FindPendingOrFailedByImple(string impleId, string chartOrderItemId)
    {
        var dto = _dal.FindPendingOrFailedByImple(impleId, chartOrderItemId);
        return dto is null
            ? MayBe<EmrOrderImpleOutboundQueueModel>.None
            : MayBe.From(dto.ToModel());
    }
}
