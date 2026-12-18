using Bilreg.Domain.RadContext.RadJadwalFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;

namespace Bilreg.Application.RadContext.RadJadwalFeature;

public record RadScheduleParamDto(
    string ScheduleParamId,
    string Modality,
    string TarifId,
    string TarifName,
    int DurationMinutes,
    int TurnaroundBufferMinutes,
    string PreparationNotes,
    string LabRequirements,
    bool IsActive,
    string CrtUser,
    DateTime CrtDate,
    string UpdUser,
    DateTime UpdDate)
{
    public RadScheduleParamDto() : this(
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        0,
        0,
        string.Empty,
        string.Empty,
        true,
        string.Empty,
        new DateTime(3000, 1, 1),
        string.Empty,
        new DateTime(3000, 1, 1))
    {
    }

    public static RadScheduleParamDto FromModel(RadScheduleParamModel model) => new(
        ScheduleParamId: model.ScheduleParamId,
        Modality: model.Modality,
        TarifId: model.TarifId,
        TarifName: model.TarifName,
        DurationMinutes: model.DurationMinutes,
        TurnaroundBufferMinutes: model.TurnaroundBufferMinutes,
        PreparationNotes: model.PreparationNotes,
        LabRequirements: model.LabRequirements,
        IsActive: model.IsActive,
        CrtUser: model.AuditTrail.Created.UserId,
        CrtDate: model.AuditTrail.Created.Timestamp,
        UpdUser: model.AuditTrail.Modified.UserId,
        UpdDate: model.AuditTrail.Modified.Timestamp);

    public RadScheduleParamModel ToModel()
    {
        var auditTrail = new AuditTrailType(
            new AuditInfoType(CrtUser, CrtDate),
            new AuditInfoType(UpdUser, UpdDate),
            AuditInfoType.Default);

        return new RadScheduleParamModel(
            scheduleParamId: ScheduleParamId,
            modality: Modality,
            tarifId: TarifId,
            tarifName: TarifName,
            durationMinutes: DurationMinutes,
            turnaroundBufferMinutes: TurnaroundBufferMinutes,
            preparationNotes: PreparationNotes,
            labRequirements: LabRequirements,
            isActive: IsActive,
            auditTrail: auditTrail);
    }
}
