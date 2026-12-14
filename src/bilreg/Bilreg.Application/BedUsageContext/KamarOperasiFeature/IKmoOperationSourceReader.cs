namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature;

/// <summary>
/// Read-only source query boundary over KMO-owned operational tables
/// (BILRG_OpCase, BILRG_OrderOp, BILRG_OperativeProcedureMaterial) for request-time BFF composition.
/// No cockpit read model is created or maintained.
/// </summary>
public interface IKmoOperationSourceReader
{
    IReadOnlyList<KmoCockpitCaseSource> ListCockpitSourceCases(
        DateOnly businessDate,
        bool includeOvernight,
        bool includePendingMaterial);

    KmoMaterialStagingSource? GetMaterialStaging(string orderOpId);
}

public sealed record KmoCockpitCaseSource(
    string OrderOpId,
    string RegId,
    string PasienId,
    string PatientName,
    string NamaOperasi,
    string DokterPengorderId,
    string DokterPengorderName,
    string DokterOperatorId,
    string DokterOperatorName,
    string ScheduleOpId,
    DateTime OrderDate,
    DateTime PreferedDate,
    DateTime ScheduledDate,
    DateTime StartedDate,
    DateTime FinishedDate,
    DateTime DischargedDate,
    DateTime RoomInDate,
    DateTime RoomOutDate,
    int OrderOpState,
    int UrgencyLevel,
    string StatusMaterialUsage,
    string StatusBilling,
    string StatusEmr,
    string WhoChecklistJson,
    string EmrReferenceId,
    string MaterialId = "",
    string MaterialStatus = "",
    long MaterialVersion = 0,
    DateTime PendingDueAt = default,
    DateTime FinalizedAt = default,
    string OverrideReason = "");

public sealed record KmoMaterialStagingHeaderSource(
    string MaterialId,
    string OrderOpId,
    string RegId,
    string ProsedurId,
    string MaterialStatus,
    long MaterialVersion,
    DateTime FinalizedAt,
    string FinalizedBy,
    DateTime PendingDueAt,
    string OverrideReason);

public sealed record KmoMaterialStagingLineSource(
    string MaterialLineId,
    string MaterialId,
    string LineType,
    string BrgId,
    decimal Quantity,
    string CostClassification,
    string SourceServiceId,
    string PhysicalNoBatch,
    DateTime PhysicalTglEd,
    string StockBatchId,
    string TargetStockLayer,
    string PostingReference,
    string ReversalReference,
    long LineVersion,
    bool IsPosted);

public sealed record KmoMaterialStagingSource(
    KmoMaterialStagingHeaderSource Header,
    IReadOnlyList<KmoMaterialStagingLineSource> Lines);
