using Ardalis.GuardClauses;
using MediatR;

namespace Bilreg.Application.RadContext.RadJadwalFeature;

public record RadScheduleParamGetQuery(string ScheduleParamId) : IRequest<RadScheduleParamDto?>;

public class RadScheduleParamGetHandler : IRequestHandler<RadScheduleParamGetQuery, RadScheduleParamDto?>
{
    private readonly IRadScheduleParamDal _dal;

    public RadScheduleParamGetHandler(IRadScheduleParamDal dal)
    {
        _dal = dal;
    }

    public Task<RadScheduleParamDto?> Handle(
        RadScheduleParamGetQuery request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.ScheduleParamId, nameof(request.ScheduleParamId));

        return Task.FromResult(_dal.GetData(request.ScheduleParamId.Trim()));
    }
}
