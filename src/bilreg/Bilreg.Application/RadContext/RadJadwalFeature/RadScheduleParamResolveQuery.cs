using Ardalis.GuardClauses;
using MediatR;

namespace Bilreg.Application.RadContext.RadJadwalFeature;

public record RadScheduleParamResolveQuery(string Modality, string? TarifId = null)
    : IRequest<RadScheduleParamDto?>;

public class RadScheduleParamResolveHandler
    : IRequestHandler<RadScheduleParamResolveQuery, RadScheduleParamDto?>
{
    private readonly IRadScheduleParamDal _dal;

    public RadScheduleParamResolveHandler(IRadScheduleParamDal dal)
    {
        _dal = dal;
    }

    public Task<RadScheduleParamDto?> Handle(
        RadScheduleParamResolveQuery request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.Modality, nameof(request.Modality));

        var modality = request.Modality.Trim().ToUpperInvariant();
        var tarifId = (request.TarifId ?? string.Empty).Trim();

        if (!string.IsNullOrEmpty(tarifId))
        {
            var tarifOverride = _dal.GetByModalityAndTarif(modality, tarifId);
            if (tarifOverride is not null && tarifOverride.IsActive)
                return Task.FromResult<RadScheduleParamDto?>(tarifOverride);
        }

        var modalityDefault = _dal.GetByModalityAndTarif(modality, string.Empty);
        if (modalityDefault is not null && modalityDefault.IsActive)
            return Task.FromResult<RadScheduleParamDto?>(modalityDefault);

        return Task.FromResult<RadScheduleParamDto?>(null);
    }
}
