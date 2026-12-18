using Ardalis.GuardClauses;
using MediatR;

namespace Bilreg.Application.RadContext.RadJadwalFeature;

public record RadScheduleParamListQuery(string? Modality = null, bool ActiveOnly = true)
    : IRequest<IEnumerable<RadScheduleParamDto>>;

public class RadScheduleParamListHandler
    : IRequestHandler<RadScheduleParamListQuery, IEnumerable<RadScheduleParamDto>>
{
    private readonly IRadScheduleParamDal _dal;

    public RadScheduleParamListHandler(IRadScheduleParamDal dal)
    {
        _dal = dal;
    }

    public Task<IEnumerable<RadScheduleParamDto>> Handle(
        RadScheduleParamListQuery request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));

        var modality = string.IsNullOrWhiteSpace(request.Modality)
            ? null
            : request.Modality.Trim().ToUpperInvariant();

        var result = _dal.ListData(modality, request.ActiveOnly);
        return Task.FromResult(result);
    }
}
