using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.Shared.EmrLabelFeature;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Infrastructure.Shared.EmrLabelFeature;

public class EmrLabelOutboundQueueRepo : IEmrLabelOutboundQueueRepo
{
    private readonly IEmrLabelOutboundQueueDal _dal;

    public EmrLabelOutboundQueueRepo(IEmrLabelOutboundQueueDal dal)
    {
        _dal = dal;
    }

    public void SaveChanges(EmrLabelOutboundQueueModel model)
    {
        var dto = EmrLabelOutboundQueueDto.FromModel(model);
        LoadEntity(model)
            .Match(
                onSome: _ => _dal.Update(dto),
                onNone: () => _dal.Insert(dto));
    }

    public MayBe<EmrLabelOutboundQueueModel> LoadEntity(IEmrLabelOutboundQueueKey key)
    {
        var dto = _dal.GetData(key);
        return dto is null
            ? MayBe<EmrLabelOutboundQueueModel>.None
            : MayBe.From(dto.ToModel());
    }

    public void DeleteEntity(IEmrLabelOutboundQueueKey key)
        => _dal.Delete(key);

    public IEnumerable<EmrLabelOutboundQueueModel> ListProcessable(int batchSize, int maxRetryCount = 5)
        => _dal.ListProcessable(batchSize, maxRetryCount).Select(x => x.ToModel()).ToList();

    public MayBe<EmrLabelOutboundQueueModel> FindPendingOrFailedByReff(string reffId, string labelTypeId)
    {
        var dto = _dal.FindPendingOrFailedByReff(reffId, labelTypeId);
        return dto is null
            ? MayBe<EmrLabelOutboundQueueModel>.None
            : MayBe.From(dto.ToModel());
    }
}
