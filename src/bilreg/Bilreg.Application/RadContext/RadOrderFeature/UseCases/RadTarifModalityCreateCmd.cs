using Ardalis.GuardClauses;
using Bilreg.Domain.RadContext.RadOrderFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.RadContext.RadOrderFeature.UseCases;

public record RadTarifModalityCreateCmd(
    string TarifId,
    string TarifName,
    string Modality,
    string UserId,
    bool IsActive = true) : IRequest<RadTarifModalityDto>;

public class RadTarifModalityCreateHandler : IRequestHandler<RadTarifModalityCreateCmd, RadTarifModalityDto>
{
    private readonly IRadTarifModalityDal _dal;
    private readonly ITglJamProvider _clock;

    public RadTarifModalityCreateHandler(
        IRadTarifModalityDal dal,
        ITglJamProvider clock)
    {
        _dal = dal;
        _clock = clock;
    }

    public Task<RadTarifModalityDto> Handle(RadTarifModalityCreateCmd request, CancellationToken cancellationToken)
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

        var existing = _dal.GetData(tarifId);
        if (existing is not null)
        {
            throw new InvalidOperationException($"Pemetaan Tarif-Modalitas untuk TarifId '{tarifId}' sudah ada.");
        }

        var model = RadTarifModalityModel.Create(
            tarifId,
            request.TarifName.Trim(),
            modalityEnum,
            request.IsActive);

        var now = _clock.Now;
        var userId = request.UserId.Trim();
        var dto = RadTarifModalityDto.FromModel(model, userId, now);

        _dal.Insert(dto);
        return Task.FromResult(dto);
    }
}
