using Ardalis.GuardClauses;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.RadContext.RadJadwalFeature;

public record RadScheduleParamUpdateCmd(
    string ScheduleParamId,
    string Modality,
    string? TarifId,
    string? TarifName,
    int DurationMinutes,
    int TurnaroundBufferMinutes,
    string? PreparationNotes,
    string? LabRequirements,
    bool IsActive,
    string UserId) : IRequest<RadScheduleParamDto>;

public class RadScheduleParamUpdateHandler : IRequestHandler<RadScheduleParamUpdateCmd, RadScheduleParamDto>
{
    private readonly IRadScheduleParamDal _dal;
    private readonly ITglJamProvider _clock;

    public RadScheduleParamUpdateHandler(
        IRadScheduleParamDal dal,
        ITglJamProvider clock)
    {
        _dal = dal;
        _clock = clock;
    }

    public Task<RadScheduleParamDto> Handle(
        RadScheduleParamUpdateCmd request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.ScheduleParamId, nameof(request.ScheduleParamId));
        Guard.Against.NullOrWhiteSpace(request.Modality, nameof(request.Modality));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        var existingDto = _dal.GetData(request.ScheduleParamId.Trim());
        if (existingDto is null)
            throw new KeyNotFoundException($"Parameter penjadwalan '{request.ScheduleParamId}' tidak ditemukan.");

        var normalizedModality = request.Modality.Trim().ToUpperInvariant();
        var normalizedTarifId = (request.TarifId ?? string.Empty).Trim();

        var duplicate = _dal.GetByModalityAndTarif(normalizedModality, normalizedTarifId);
        if (duplicate is not null &&
            !string.Equals(duplicate.ScheduleParamId, existingDto.ScheduleParamId, StringComparison.OrdinalIgnoreCase))
        {
            var scopeLabel = string.IsNullOrEmpty(normalizedTarifId)
                ? $"default modalitas '{normalizedModality}'"
                : $"modalitas '{normalizedModality}' dan tarif '{normalizedTarifId}'";
            throw new InvalidOperationException($"Parameter penjadwalan untuk {scopeLabel} sudah terdaftar.");
        }

        var now = _clock.Now;
        var model = existingDto.ToModel().Update(
            modality: normalizedModality,
            tarifId: normalizedTarifId,
            tarifName: request.TarifName,
            durationMinutes: request.DurationMinutes,
            turnaroundBufferMinutes: request.TurnaroundBufferMinutes,
            preparationNotes: request.PreparationNotes,
            labRequirements: request.LabRequirements,
            isActive: request.IsActive,
            userId: request.UserId,
            updatedAt: now);

        var updatedDto = RadScheduleParamDto.FromModel(model);
        _dal.Update(updatedDto);

        return Task.FromResult(updatedDto);
    }
}
