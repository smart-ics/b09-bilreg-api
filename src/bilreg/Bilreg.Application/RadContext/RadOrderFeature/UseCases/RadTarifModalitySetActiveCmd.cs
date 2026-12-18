using Ardalis.GuardClauses;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.RadContext.RadOrderFeature.UseCases;

public record RadTarifModalitySetActiveCmd(
    string TarifId,
    bool IsActive,
    string UserId) : IRequest<RadTarifModalityDto>;

public class RadTarifModalitySetActiveHandler : IRequestHandler<RadTarifModalitySetActiveCmd, RadTarifModalityDto>
{
    private readonly IRadTarifModalityDal _dal;
    private readonly ITglJamProvider _clock;

    public RadTarifModalitySetActiveHandler(
        IRadTarifModalityDal dal,
        ITglJamProvider clock)
    {
        _dal = dal;
        _clock = clock;
    }

    public Task<RadTarifModalityDto> Handle(RadTarifModalitySetActiveCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.TarifId, nameof(request.TarifId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        var tarifId = request.TarifId.Trim();
        var existing = _dal.GetData(tarifId)
            ?? throw new KeyNotFoundException($"Pemetaan Tarif-Modalitas '{tarifId}' tidak ditemukan.");

        var updated = existing with
        {
            IsActive = request.IsActive,
            UpdUser = request.UserId.Trim(),
            UpdDate = _clock.Now
        };

        _dal.Update(updated);
        return Task.FromResult(updated);
    }
}
