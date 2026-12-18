using Bilreg.Domain.ApotekContext.QueueFeature;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Application.ApotekContext.QueueFeature;

public record PharmacyWorkstationCallRecord(
    PharmacyWorkstationModel Workstation,
    PharmacyWorkstationCallSession Call);

public record WorkstationCallMutationResult(
    bool Success,
    string AntrianId,
    int NoUrut,
    string CalledServicePointId,
    long AnnouncementVersion,
    byte[] RowVersion,
    string FailureReason = "")
{
    public static WorkstationCallMutationResult Failed(string reason)
        => new(false, string.Empty, 0, string.Empty, 0, Array.Empty<byte>(), reason);
}

/// <summary>
/// Kontrak operasi pemanggilan workstation berkonkurensi tinggi dengan proteksi token ROWVERSION.
/// </summary>
public interface IPharmacyQueueOperationRepo
{
    MayBe<PharmacyWorkstationCallRecord> GetWorkstationCall(string workstationId);
    IReadOnlyList<PharmacyWorkstationCallRecord> ListActiveWorkstationCalls(string layananId);

    WorkstationCallMutationResult CallNextWorkstation(
        string workstationId,
        string? antrianId,
        int? noUrut,
        byte[] expectedRowVersion,
        string userId,
        DateTime at);

    WorkstationCallMutationResult CallSerahWorkstation(
        string workstationId,
        string? antrianId,
        int? noUrut,
        byte[] expectedRowVersion,
        string userId,
        DateTime at);

    WorkstationCallMutationResult RecallWorkstation(
        string workstationId,
        byte[] expectedRowVersion,
        string userId,
        DateTime at);

    WorkstationCallMutationResult StartServiceWorkstation(
        string workstationId,
        byte[] expectedRowVersion,
        string userId,
        DateTime at);

    WorkstationCallMutationResult ReleaseWorkstation(
        string workstationId,
        byte[] expectedRowVersion,
        string userId,
        DateTime at);

    WorkstationCallMutationResult SkipWorkstation(
        string workstationId,
        string reason,
        byte[] expectedRowVersion,
        string userId,
        DateTime at);

    WorkstationCallMutationResult CompleteHandoverWorkstation(
        string workstationId,
        byte[] expectedRowVersion,
        string userId,
        DateTime at);
}
