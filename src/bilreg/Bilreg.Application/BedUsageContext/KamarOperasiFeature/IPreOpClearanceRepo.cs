using Nuna.Lib.PatternHelper;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;

namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature;

public interface IPreOpClearanceRepo
{
    MayBe<PreOpClearanceModel> LoadEntity(string clearanceId);
    MayBe<PreOpClearanceModel> GetLatestByScheduleOpId(string scheduleOpId);
    MayBe<PreOpClearanceModel> GetLatestByOrderOpId(string orderOpId);
    IEnumerable<PreOpClearanceModel> ListByScheduleOpId(string scheduleOpId);
    IEnumerable<PreOpClearanceModel> ListPendingEmrSignOff(string? dokterOverrideId = null);
    int CountByScheduleOpId(string scheduleOpId);
    void SaveChanges(PreOpClearanceModel model);
}
