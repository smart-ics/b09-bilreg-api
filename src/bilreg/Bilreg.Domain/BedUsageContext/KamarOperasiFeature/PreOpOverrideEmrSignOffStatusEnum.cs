namespace Bilreg.Domain.BedUsageContext.KamarOperasiFeature;

public enum PreOpOverrideEmrSignOffStatusEnum
{
    NotApplicable = 0,
    PendingEmrSignOff = 1,
    VerifiedByDoctor = 2
}

public static class PreOpOverrideEmrSignOffStatusEnumExtensions
{
    public static string ToStatusCode(this PreOpOverrideEmrSignOffStatusEnum status) => status switch
    {
        PreOpOverrideEmrSignOffStatusEnum.NotApplicable => "NOT_APPLICABLE",
        PreOpOverrideEmrSignOffStatusEnum.PendingEmrSignOff => "PENDING_EMR_SIGNOFF",
        PreOpOverrideEmrSignOffStatusEnum.VerifiedByDoctor => "VERIFIED_BY_DOCTOR",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Status sign-off EMR tidak dikenali.")
    };
}
