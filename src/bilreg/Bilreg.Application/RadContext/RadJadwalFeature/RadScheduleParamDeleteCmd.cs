using Ardalis.GuardClauses;
using MediatR;

namespace Bilreg.Application.RadContext.RadJadwalFeature;

public record RadScheduleParamDeleteCmd(string ScheduleParamId) : IRequest;

public class RadScheduleParamDeleteHandler : IRequestHandler<RadScheduleParamDeleteCmd>
{
    private readonly IRadScheduleParamDal _dal;

    public RadScheduleParamDeleteHandler(IRadScheduleParamDal dal)
    {
        _dal = dal;
    }

    public Task Handle(RadScheduleParamDeleteCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.ScheduleParamId, nameof(request.ScheduleParamId));

        var id = request.ScheduleParamId.Trim();
        var existing = _dal.GetData(id);
        if (existing is null)
            throw new KeyNotFoundException($"Parameter penjadwalan '{id}' tidak ditemukan.");

        _dal.Delete(id);
        return Task.CompletedTask;
    }
}
