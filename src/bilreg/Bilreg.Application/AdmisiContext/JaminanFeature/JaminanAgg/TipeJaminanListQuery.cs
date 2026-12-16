using MediatR;

namespace Bilreg.Application.AdmisiContext.JaminanFeature.JaminanAgg;

public record TipeJaminanListQuery() : IRequest<IEnumerable<TipeJaminanView>>;

public class TipeJaminanListHandler : IRequestHandler<TipeJaminanListQuery, IEnumerable<TipeJaminanView>>
{
    private readonly ITipeJaminanRepo _tipeJaminanRepo;

    public TipeJaminanListHandler(ITipeJaminanRepo tipeJaminanRepo)
    {
        _tipeJaminanRepo = tipeJaminanRepo;
    }

    public Task<IEnumerable<TipeJaminanView>> Handle(TipeJaminanListQuery request, CancellationToken cancellationToken)
    {
        var result = _tipeJaminanRepo.ListData()?.ToList() ?? [];
        return Task.FromResult<IEnumerable<TipeJaminanView>>(result);
    }
}
