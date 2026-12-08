using MediatR;

namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;

public record OkPreOpClearanceListHistoryQuery(
    string ScheduleOpId) : IRequest<IEnumerable<OkPreOpClearanceGetResponse>>;

public class OkPreOpClearanceListHistoryHandler
    : IRequestHandler<OkPreOpClearanceListHistoryQuery, IEnumerable<OkPreOpClearanceGetResponse>>
{
    private readonly IPreOpClearanceRepo _preOpClearanceRepo;

    public OkPreOpClearanceListHistoryHandler(IPreOpClearanceRepo preOpClearanceRepo)
    {
        _preOpClearanceRepo = preOpClearanceRepo;
    }

    public Task<IEnumerable<OkPreOpClearanceGetResponse>> Handle(
        OkPreOpClearanceListHistoryQuery request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ScheduleOpId))
            throw new ArgumentException("ScheduleOpId wajib diisi.", nameof(request.ScheduleOpId));

        var scheduleOpId = request.ScheduleOpId.Trim();
        var history = _preOpClearanceRepo.ListByScheduleOpId(scheduleOpId)
            .OrderBy(x => x.NoUrut)
            .Select(OkPreOpClearanceGetHandler.MapToResponse)
            .ToList();

        return Task.FromResult<IEnumerable<OkPreOpClearanceGetResponse>>(history);
    }
}
