namespace Bilreg.Application.RadContext.RadJadwalFeature;

public interface IRadScheduleParamDal
{
    RadScheduleParamDto? GetData(string scheduleParamId);
    RadScheduleParamDto? GetByModalityAndTarif(string modality, string tarifId);
    IEnumerable<RadScheduleParamDto> ListData(string? modality = null, bool activeOnly = true);
    void Insert(RadScheduleParamDto dto);
    void Update(RadScheduleParamDto dto);
    void Delete(string scheduleParamId);
}
