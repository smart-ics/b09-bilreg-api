namespace Bilreg.Domain.BedUsageContext.KamarOperasiFeature;

public enum PreOpClearanceStatusEnum
{
    PendingClearance = 0,
    Cleared = 1,
    NotCleared = 2,
    EmergencyOverridden = 3
}

public static class PreOpClearanceStatusEnumExtensions
{
    public static string ToStatusCode(this PreOpClearanceStatusEnum status) => status switch
    {
        PreOpClearanceStatusEnum.PendingClearance => "PENDING_CLEARANCE",
        PreOpClearanceStatusEnum.Cleared => "CLEARED",
        PreOpClearanceStatusEnum.NotCleared => "NOT_CLEARED",
        PreOpClearanceStatusEnum.EmergencyOverridden => "EMERGENCY_OVERRIDDEN",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Status clearance tidak dikenali.")
    };
}
