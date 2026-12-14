namespace Bilreg.Infrastructure.BedUsageContext.KamarOperasiFeature;

/// <summary>Persistence mapping for KMO-owned material staging header.</summary>
public sealed record OperationMaterialStagingDto(
    string MaterialId,
    string OrderOpId,
    string RegId,
    string ProsedurId,
    string MaterialStatus = "NO_MATERIAL",
    long MaterialVersion = 0,
    DateTime FinalizedAt = default,
    string FinalizedBy = "",
    DateTime PendingDueAt = default,
    string OverrideReason = "");

/// <summary>Persistence mapping. Posting references remain immutable after posting.</summary>
public sealed record OperationMaterialLineDto(
    string MaterialLineId,
    string MaterialId,
    string LineType = "INVENTORY",
    string MaterialType = "BMHP",
    string BrgId = "",
    decimal Quantity = 0,
    string CostClassification = "BIAYA_RS",
    string SourceServiceId = "",
    string PhysicalNoBatch = "",
    DateTime PhysicalTglEd = default,
    string StockBatchId = "",
    string TargetStockLayer = "",
    string PostingReference = "",
    string ReversalReference = "",
    long LineVersion = 0,
    bool IsPosted = false);

/// <summary>Append-only KMO operational audit mapping.</summary>
public sealed record OperationProcedureAuditDto(
    string AuditId,
    string OrderOpId,
    string MaterialId,
    string Action,
    string ActorId,
    DateTime OccurredAt,
    string Reason = "",
    string IdempotencyKey = "",
    long AggregateVersion = 0,
    string PostingReference = "",
    string Payload = "");

public sealed record KmoConfigDto(
    string ConfigKey,
    string ConfigValue,
    string CrtUser = "",
    DateTime CrtDate = default,
    string UpdUser = "",
    DateTime UpdDate = default);
