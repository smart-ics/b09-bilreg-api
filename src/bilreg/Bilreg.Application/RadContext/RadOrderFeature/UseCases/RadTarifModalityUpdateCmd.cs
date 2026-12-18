using Ardalis.GuardClauses;
using Bilreg.Domain.RadContext.RadOrderFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.RadContext.RadOrderFeature.UseCases;

public record RadTarifModalityUpdateCmd(
    string TarifId,
    string TarifName,
    string Modality,
    bool IsActive,
    string UserId) : IRequest<RadTarifModalityDto>;

public class RadTarifModalityUpdateHandler : IRequestHandler<RadTarifModalityUpdateCmd, RadTarifModalityDto>
{
    private readonly IRadTarifModalityDal _dal;
    private readonly ITglJamProvider _clock;

    public RadTarifModalityUpdateHandler(
        IRadTarifModalityDal dal,
        ITglJamProvider clock)
    {
        _dal = dal;
        _clock = clock;
    }

    public Task<RadTarifModalityDto> Handle(RadTarifModalityUpdateCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.TarifId, nameof(request.TarifId));
        Guard.Against.NullOrWhiteSpace(request.TarifName, nameof(request.TarifName));
        Guard.Against.NullOrWhiteSpace(request.Modality, nameof(request.Modality));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        var tarifId = request.TarifId.Trim();
        var modalityText = request.Modality.Trim();
        if (!Enum.TryParse<RadModalityEnum>(modalityText, ignoreCase: true, out var modalityEnum) ||
            !Enum.IsDefined(typeof(RadModalityEnum), modalityEnum))
        {
            throw new ArgumentException($"Modalitas radiologi '{request.Modality}' tidak valid.", nameof(request.Modality));
        }

        var existing = _dal.GetData(tarifId)
            ?? throw new KeyNotFoundException($"Pemetaan Tarif-Modalitas '{tarifId}' tidak ditemukan.");

        var updated = existing with
        {
            TarifName = request.TarifName.Trim(),
            Modality = modalityEnum.ToString(),
            IsActive = request.IsActive,
            UpdUser = request.UserId.Trim(),
            UpdDate = _clock.Now
        };

        _dal.Update(updated);
        return Task.FromResult(updated);
    }
}
