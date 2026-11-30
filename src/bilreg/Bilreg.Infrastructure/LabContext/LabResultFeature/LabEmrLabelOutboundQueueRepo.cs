using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Infrastructure.LabContext.LabResultFeature;

public class LabEmrLabelOutboundQueueRepo : ILabEmrLabelOutboundQueueRepo
{
    private readonly ILabEmrLabelOutboundQueueDal _dal;

    public LabEmrLabelOutboundQueueRepo(ILabEmrLabelOutboundQueueDal dal)
    {
        _dal = dal;
    }

    public void SaveChanges(LabEmrLabelOutboundQueueModel model)
    {
        var dto = LabEmrLabelOutboundQueueDto.FromModel(model);
        LoadEntity(model)
            .Match(
                onSome: _ => _dal.Update(dto),
                onNone: () => _dal.Insert(dto));
    }

    public MayBe<LabEmrLabelOutboundQueueModel> LoadEntity(ILabEmrLabelOutboundQueueKey key)
    {
        var dto = _dal.GetData(key);
        return dto is null
            ? MayBe<LabEmrLabelOutboundQueueModel>.None
            : MayBe.From(dto.ToModel());
    }

    public IEnumerable<LabEmrLabelOutboundQueueModel> ListProcessable(int batchSize, int maxRetryCount = 5)
        => _dal.ListProcessable(batchSize, maxRetryCount).Select(x => x.ToModel()).ToList();
}
