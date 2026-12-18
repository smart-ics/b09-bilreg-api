namespace Bilreg.Domain.ApotekContext.QueueFeature;

public sealed record PharmacyWorkstationCallSession(
    string WorkstationId,
    string AntrianId,
    int NoUrut,
    string CalledServicePointId,
    WorkstationClaimStateEnum ClaimState,
    bool IsActive,
    long AnnouncementVersion,
    DateTime CalledAt,
    DateTime ServiceStartedAt,
    DateTime ReleasedAt,
    byte[] RowVersion)
{
    public bool HasActiveClaim => IsActive && !string.IsNullOrWhiteSpace(AntrianId) && NoUrut > 0;

    public static PharmacyWorkstationCallSession Idle(string workstationId)
    {
        if (string.IsNullOrWhiteSpace(workstationId))
            throw new ArgumentException("workstationId is required.", nameof(workstationId));

        var sentinelDate = new DateTime(3000, 1, 1);
        return new PharmacyWorkstationCallSession(
            WorkstationId: workstationId.Trim(),
            AntrianId: string.Empty,
            NoUrut: 0,
            CalledServicePointId: string.Empty,
            ClaimState: WorkstationClaimStateEnum.Idle,
            IsActive: false,
            AnnouncementVersion: 0,
            CalledAt: sentinelDate,
            ServiceStartedAt: sentinelDate,
            ReleasedAt: sentinelDate,
            RowVersion: Array.Empty<byte>());
    }
}
