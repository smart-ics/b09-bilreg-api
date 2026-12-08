using Nuna.Lib.CleanArchHelper;

namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature;

public interface IEmrPreOpSignOffTaskService : INunaServiceVoid<EmrPreOpSignOffTaskCmd> { }

public record EmrPreOpSignOffTaskCmd(
    string ClearanceId,
    string ScheduleOpId,
    string OrderOpId,
    string RegId,
    string DokterOverrideId,
    string OverrideRecordedByUserId,
    string AlasanOverride,
    DateTime OverriddenAt);
