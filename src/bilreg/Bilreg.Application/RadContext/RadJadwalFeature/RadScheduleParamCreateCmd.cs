using Ardalis.GuardClauses;
using Bilreg.Domain.RadContext.RadJadwalFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.RadContext.RadJadwalFeature;

public record RadScheduleParamCreateCmd(
    string Modality,
    string? TarifId,
    string? TarifName,
    int DurationMinutes,
    int TurnaroundBufferMinutes,
    string? PreparationNotes,
    string? LabRequirements,
    bool IsActive,
    string UserId) : IRequest<RadScheduleParamDto>;

public class RadScheduleParamCreateHandler : IRequestHandler<RadScheduleParamCreateCmd, RadScheduleParamDto>
{
    private readonly IRadScheduleParamDal _dal;
    private readonly ITglJamProvider _clock;

    public RadScheduleParamCreateHandler(
        IRadScheduleParamDal dal,
        ITglJamProvider clock)
    {
        _dal = dal;
        _clock = clock;
    }

    public Task<RadScheduleParamDto> Handle(
        RadScheduleParamCreateCmd request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.Modality, nameof(request.Modality));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        var normalizedModality = request.Modality.Trim().ToUpperInvariant();
        var normalizedTarifId = (request.TarifId ?? string.Empty).Trim();

        var existing = _dal.GetByModalityAndTarif(normalizedModality, normalizedTarifId);
        if (existing is not null)
        {
            var scopeLabel = string.IsNullOrEmpty(normalizedTarifId)
                ? $"default modalitas '{normalizedModality}'"
                : $"modalitas '{normalizedModality}' dan tarif '{normalizedTarifId}'";
            throw new InvalidOperationException($"Parameter penjadwalan untuk {scopeLabel} sudah terdaftar.");
        }

        var now = _clock.Now;
        var model = RadScheduleParamModel.Create(
            modality: normalizedModality,
            tarifId: normalizedTarifId,
            tarifName: request.TarifName,
            durationMinutes: request.DurationMinutes,
            turnaroundBufferMinutes: request.TurnaroundBufferMinutes,
            preparationNotes: request.PreparationNotes,
            labRequirements: request.LabRequirements,
            isActive: request.IsActive,
            userId: request.UserId,
            createdAt: now);

        var dto = RadScheduleParamDto.FromModel(model);
        _dal.Insert(dto);

        return Task.FromResult(dto);
    }
}
