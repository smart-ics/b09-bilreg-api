using Ardalis.GuardClauses;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Nuna.Lib.AutoNumberHelper;

namespace Bilreg.Domain.RadContext.RadJadwalFeature;

public record RadScheduleParamModel : IRadScheduleParamKey
{
    public const string IdPrefix = "RSP";

    public RadScheduleParamModel(
        string scheduleParamId,
        string modality,
        string tarifId,
        string tarifName,
        int durationMinutes,
        int turnaroundBufferMinutes,
        string preparationNotes,
        string labRequirements,
        bool isActive,
        AuditTrailType auditTrail)
    {
        Guard.Against.NullOrWhiteSpace(scheduleParamId, nameof(scheduleParamId));
        Guard.Against.NullOrWhiteSpace(modality, nameof(modality));
        if (durationMinutes <= 0)
            throw new ArgumentException("Durasi pemeriksaan harus lebih dari 0 menit.", nameof(durationMinutes));
        if (turnaroundBufferMinutes < 0)
            throw new ArgumentException("Turnaround buffer tidak boleh negatif.", nameof(turnaroundBufferMinutes));
        Guard.Against.Null(auditTrail, nameof(auditTrail));

        var normalizedTarifId = (tarifId ?? string.Empty).Trim();

        ScheduleParamId = scheduleParamId.Trim();
        Modality = modality.Trim().ToUpperInvariant();
        TarifId = normalizedTarifId;
        TarifName = string.IsNullOrEmpty(normalizedTarifId)
            ? string.Empty
            : (tarifName ?? string.Empty).Trim();
        DurationMinutes = durationMinutes;
        TurnaroundBufferMinutes = turnaroundBufferMinutes;
        PreparationNotes = (preparationNotes ?? string.Empty).Trim();
        LabRequirements = (labRequirements ?? string.Empty).Trim();
        IsActive = isActive;
        AuditTrail = auditTrail;
    }

    public static RadScheduleParamModel Create(
        string modality,
        string? tarifId,
        string? tarifName,
        int durationMinutes,
        int turnaroundBufferMinutes,
        string? preparationNotes,
        string? labRequirements,
        bool isActive,
        string userId,
        DateTime createdAt = default,
        string scheduleParamId = "")
    {
        Guard.Against.NullOrWhiteSpace(modality, nameof(modality));
        Guard.Against.NullOrWhiteSpace(userId, nameof(userId));

        var finalId = string.IsNullOrWhiteSpace(scheduleParamId)
            ? NunaId.New(IdPrefix)
            : scheduleParamId.Trim();

        return new RadScheduleParamModel(
            scheduleParamId: finalId,
            modality: modality,
            tarifId: tarifId ?? string.Empty,
            tarifName: tarifName ?? string.Empty,
            durationMinutes: durationMinutes,
            turnaroundBufferMinutes: turnaroundBufferMinutes,
            preparationNotes: preparationNotes ?? string.Empty,
            labRequirements: labRequirements ?? string.Empty,
            isActive: isActive,
            auditTrail: AuditTrailType.Create(userId.Trim(), createdAt));
    }

    public RadScheduleParamModel Update(
        string modality,
        string? tarifId,
        string? tarifName,
        int durationMinutes,
        int turnaroundBufferMinutes,
        string? preparationNotes,
        string? labRequirements,
        bool isActive,
        string userId,
        DateTime updatedAt = default)
    {
        Guard.Against.NullOrWhiteSpace(modality, nameof(modality));
        Guard.Against.NullOrWhiteSpace(userId, nameof(userId));

        var updatedAudit = new AuditTrailType(AuditTrail.Created, AuditTrail.Modified, AuditTrail.Voided);
        updatedAudit.Modif(userId.Trim(), updatedAt);

        return new RadScheduleParamModel(
            scheduleParamId: ScheduleParamId,
            modality: modality,
            tarifId: tarifId ?? string.Empty,
            tarifName: tarifName ?? string.Empty,
            durationMinutes: durationMinutes,
            turnaroundBufferMinutes: turnaroundBufferMinutes,
            preparationNotes: preparationNotes ?? string.Empty,
            labRequirements: labRequirements ?? string.Empty,
            isActive: isActive,
            auditTrail: updatedAudit);
    }

    public string ScheduleParamId { get; init; }
    public string Modality { get; init; }
    public string TarifId { get; init; }
    public string TarifName { get; init; }
    public int DurationMinutes { get; init; }
    public int TurnaroundBufferMinutes { get; init; }
    public string PreparationNotes { get; init; }
    public string LabRequirements { get; init; }
    public bool IsActive { get; init; }
    public AuditTrailType AuditTrail { get; init; }
}
