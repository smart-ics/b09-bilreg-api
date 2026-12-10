using MediatR;

namespace Bilreg.Application.RadContext.RadOwareFeature.UseCases;

public record RadOwareQueueWorklistQuery(
    int? QueueStatus,
    string? SearchTerm,
    DateTime? Date1,
    DateTime? Date2)
    : IRequest<IEnumerable<RadOwareQueueWorklistView>>;

public class RadOwareQueueWorklistHandler
    : IRequestHandler<RadOwareQueueWorklistQuery, IEnumerable<RadOwareQueueWorklistView>>
{
    private readonly IRadOwareQueueWorklistDal _dal;

    public RadOwareQueueWorklistHandler(IRadOwareQueueWorklistDal dal)
    {
        _dal = dal;
    }

    public Task<IEnumerable<RadOwareQueueWorklistView>> Handle(
        RadOwareQueueWorklistQuery request,
        CancellationToken cancellationToken)
    {
        var filter = new RadOwareQueueWorklistFilter(
            request.QueueStatus,
            request.Date1,
            request.Date2,
            request.SearchTerm);

        var list = _dal.List(filter);
        return Task.FromResult(list);
    }
}
