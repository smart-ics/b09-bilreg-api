using System.Text.Json.Serialization;
using MediatR;

namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature;

/// <summary>Stable machine-readable error identifiers exposed by target KMO routes.</summary>
public static class KmoErrorCodes
{
    public const string RoomOccupied = "KMO_ROOM_OCCUPIED";
    public const string SafetyChecklistIncomplete = "KMO_SAFETY_CHECKLIST_INCOMPLETE";
    public const string MaterialNotFinalized = "KMO_MATERIAL_NOT_FINALIZED";
    public const string MaterialInsufficientStock = "KMO_MATERIAL_INSUFFICIENT_STOCK";
    public const string ImplantTraceabilityIncomplete = "KMO_IMPLANT_TRACEABILITY_INCOMPLETE";
    public const string ConfigKeyInvalid = "KMO_CONFIG_KEY_INVALID";
    public const string ConfigValueInvalid = "KMO_CONFIG_VALUE_INVALID";
    public const string ConfigServiceInactive = "KMO_CONFIG_SERVICE_INACTIVE";
    public const string ConfigAuditInvalid = "KMO_CONFIG_AUDIT_INVALID";
}

/// <summary>Approved configuration keys owned by the KMO configuration screen.</summary>
public static class KmoConfigKeys
{
    public const string FloorStockLayananId = "KMO_FLOOR_STOCK_LAYANAN_ID";
    public const string DepoFarmasiLayananId = "KMO_DEPO_FARMASI_LAYANAN_ID";
    public const string PendingMaterialSlaHours = "KMO_PENDING_MATERIAL_SLA_HOURS";

    public static readonly IReadOnlyList<string> AllKeys =
    [
        FloorStockLayananId,
        DepoFarmasiLayananId,
        PendingMaterialSlaHours
    ];

    public static string Normalize(string? key) =>
        (key ?? string.Empty).Trim().ToUpperInvariant();

    public static bool IsValid(string? key) =>
        AllKeys.Contains(Normalize(key), StringComparer.Ordinal);
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum KmoOperationState
{
    Requested,
    Scheduled,
    PreOpCleared,
    OpStarted,
    RecoveryStarted,
    Discharged,
    Cancelled
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum KmoMaterialStatus
{
    NoMaterial,
    Staged,
    PendingMaterialFinalization,
    Finalized,
    Amended
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum KmoPacuDestination
{
    RecoveryRoom,
    InpatientWard,
    Icu,
    Odc
}

public record KmoCommandContext(
    string ActorId,
    string IdempotencyKey,
    long AggregateVersion,
    KmoAuditContext Audit,
    KmoStateGuard? StateGuard = null);

public sealed record KmoAuditContext(
    string Source,
    string? Reason = null,
    string? CorrelationId = null);

public sealed record KmoStateGuard(
    IReadOnlyCollection<KmoOperationState> AllowedStates,
    KmoOperationState? ExpectedState = null);

public sealed record KmoActorContext(
    string ActorId,
    string? Role = null,
    string? DisplayName = null);

public sealed record KmoIdempotencyContext(string Key);
public sealed record KmoAggregateVersion(long Value);

public sealed record KmoCockpitListRequest(
    DateOnly BusinessDate,
    string? Keyword = null,
    KmoOperationState? Status = null,
    bool? Cito = null,
    bool IncludeOvernight = false,
    bool IncludePendingMaterial = true);

public sealed record KmoReadiness(
    bool PreOpCleared,
    bool WhoChecklistComplete,
    bool MaterialFinalized,
    bool EmrSignOffPending);

public sealed record KmoCockpitListItem(
    string OrderOpId,
    string RegId,
    string PasienId,
    string PatientName,
    KmoOperationState State,
    bool Cito,
    KmoMaterialStatus MaterialStatus,
    KmoReadiness Readiness,
    DateTime? ScheduledAt,
    DateTime? PendingMaterialDueAt,
    bool SlaBreached,
    double? SlaElapsedHours = null,
    string? NamaOperasi = null,
    string? KamarName = null,
    string? DokterOperatorName = null,
    bool IsOvernight = false,
    string? MergedTargetRegId = null,
    IReadOnlyList<string>? MergedSourceRegIds = null);

public sealed record KmoCockpitListResponse(
    IReadOnlyList<KmoCockpitListItem> Items,
    int Total,
    DateOnly BusinessDate,
    string? CorrelationId = null);

public sealed record KmoCockpitDetailResponse(
    string OrderOpId,
    string RegId,
    KmoOperationState State,
    KmoMaterialStatus MaterialStatus,
    long AggregateVersion,
    KmoReadiness Readiness,
    object? Schedule,
    object? Team,
    object? WhoChecklist,
    object? Material,
    object? Pacu,
    object? Emr,
    object? Billing,
    object? Workbench = null,
    object? OrderOp = null,
    IReadOnlyList<OrderOpResourceDto>? OrderOpResources = null,
    object? Milestones = null,
    object? Tariff = null,
    string? CorrelationId = null);

public sealed record KmoTariffCatalogRequest(
    string? Keyword = null,
    string? ProcedureId = null,
    bool IncludeInactive = false);

public sealed record KmoTariffCatalogItem(
    string TariffId,
    string TariffName,
    string? BomId,
    decimal? Price,
    bool IsActive);

public sealed record KmoTariffCatalogResponse(IReadOnlyList<KmoTariffCatalogItem> Items);

public sealed record KmoRoomConflictRequest(
    string RoomId,
    DateTime RoomIn,
    DateTime RoomOut,
    string? ExcludeOrderOpId = null);

public sealed record KmoRoomConflictItem(
    string OrderOpId,
    string RoomId,
    string PatientName,
    DateTime RoomIn,
    DateTime RoomOut);

public sealed record KmoRoomConflictResponse(
    bool HasConflict,
    IReadOnlyList<KmoRoomConflictItem> Conflicts);

public sealed record KmoMaterialCatalogRequest(
    string? Keyword = null,
    string? MaterialType = null,
    string? StockLocationId = null,
    bool IncludeZeroStock = false);

public sealed record KmoMaterialCatalogItem(
    string BrgId,
    string BrgName,
    string MaterialType,
    string? SatuanId,
    bool IsActive);

public sealed record KmoMaterialCatalogResponse(IReadOnlyList<KmoMaterialCatalogItem> Items);

public sealed record KmoStockLocationsRequest(string? RoomCategory = "OK", bool ActiveOnly = true);
public sealed record KmoStockLocationItem(string ServiceId, string ServiceName, string Source, bool IsActive);
public sealed record KmoStockLocationsResponse(IReadOnlyList<KmoStockLocationItem> Items);

public sealed record KmoStockAvailabilityRequest(
    string BrgId,
    string StockLocationId,
    DateOnly? AsOfDate = null,
    string? PhysicalNoBatch = null);

public sealed record KmoStockAvailabilityItem(
    string BrgId,
    string StockLocationId,
    string? AllocatedBatch,
    DateOnly? ExpiryDate,
    decimal AvailableQuantity);

public sealed record KmoStockAvailabilityResponse(IReadOnlyList<KmoStockAvailabilityItem> Items);

public sealed record KmoOperationResponse(
    string OrderOpId,
    KmoOperationState State,
    DateTime RoomIn,
    DateTime RoomOut,
    long AggregateVersion = 0,
    string StatusEmr = "NOT_STARTED",
    string StatusBilling = "PENDING",
    string StatusMaterialUsage = "NO_MATERIAL",
    IReadOnlyList<string>? PlannedTariffIds = null,
    IReadOnlyList<string>? PostedBillingIds = null,
    bool FromIdempotency = false,
    string? MaterialId = null,
    long MaterialVersion = 0,
    IReadOnlyList<string>? PostedPakaiBrgIds = null,
    IReadOnlyList<string>? PostedPenjualanIds = null);

public sealed record KmoStartCommand(
    string OrderOpId,
    DateTime RoomIn,
    KmoCommandContext Context,
    bool CitoOverride = false,
    string? CitoOverrideReason = null) : IRequest<KmoOperationResponse>;

public sealed record KmoSaveProgressCommand(
    string OrderOpId,
    DateTime? RoomIn,
    IReadOnlyDictionary<string, string?> Values,
    KmoCommandContext Context) : IRequest<KmoOperationResponse>;

public sealed record KmoFinishCommand(
    string OrderOpId,
    DateTime RoomOut,
    KmoCommandContext Context) : IRequest<KmoOperationResponse>;

public sealed record KmoEarlyExitCommand(
    string OrderOpId,
    DateTime RoomOut,
    string InstructingDoctorId,
    string Reason,
    KmoCommandContext Context,
    IReadOnlyList<string>? ConfirmedTariffIds = null,
    IReadOnlyList<KmoMaterialLine>? OpenedSterileMaterials = null) : IRequest<KmoOperationResponse>;

public sealed record KmoWhoChecklistCommand(
    string OrderOpId,
    bool TimeOutComplete,
    bool SignOutComplete,
    bool GauzeAndInstrumentCountMatch,
    string? SpecimenReference,
    KmoCommandContext Context) : IRequest<KmoOperationResponse>;

public sealed record KmoActualTeamCommand(
    string OrderOpId,
    IReadOnlyList<KmoTeamMember> Members,
    KmoCommandContext Context) : IRequest<KmoOperationResponse>;

public sealed record KmoTeamMember(string ActorId, string Role, bool CoreTeam);

public sealed record KmoMaterialLine(
    string LineId,
    string MaterialType,
    string? BrgId,
    decimal PhysicalPackageQuantity,
    string Classification,
    string SourceServiceId,
    string? PhysicalNoBatch,
    DateOnly? PhysicalTglEd,
    bool IsBlood,
    string? BloodComponent,
    string? BloodBagNumber);

public sealed record KmoMaterialStageCommand(
    string OrderOpId,
    IReadOnlyList<KmoMaterialLine> Lines,
    KmoCommandContext Context) : IRequest<KmoOperationResponse>;

public sealed record KmoMaterialFinalizeCommand(
    string OrderOpId,
    KmoCommandContext Context) : IRequest<KmoOperationResponse>;

public sealed record KmoMaterialAmendCommand(
    string OrderOpId,
    IReadOnlyList<KmoMaterialLine> Lines,
    string Reason,
    KmoCommandContext Context) : IRequest<KmoOperationResponse>;

public sealed record KmoMaterialReversalCommand(
    string OrderOpId,
    string Reason,
    KmoCommandContext Context) : IRequest<KmoOperationResponse>;

public sealed record KmoPacuProgressCommand(
    string OrderOpId,
    string RecoveryNotes,
    KmoPacuDestination TransferDestination,
    string? KamarId,
    KmoCommandContext Context) : IRequest<KmoOperationResponse>;

public sealed record KmoDischargeCommand(
    string OrderOpId,
    KmoCommandContext Context,
    string? KamarId = null,
    string? PostOpNote = null,
    int? PatientCondition = null) : IRequest<KmoOperationResponse>;

public sealed record KmoEmergencyDischargeOverrideCommand(
    string OrderOpId,
    string Reason,
    KmoCommandContext Context) : IRequest<KmoOperationResponse>;

public sealed record KmoEmrCallbackCommand(
    string OrderOpId,
    string EmrReference,
    string DoctorId,
    string SignOffStatus,
    KmoCommandContext Context) : IRequest<KmoOperationResponse>;

public sealed record KmoConfigServiceChoice(string LayananId, string LayananName, bool IsActive);

public sealed record KmoConfigFallbackMetadata(
    bool IsFallbackUsed,
    string? FallbackSource,
    string? RoomCategory,
    string? BangsalId,
    string? LayananId);

public sealed record KmoConfigEntry(
    string ConfigKey,
    string ConfiguredValue,
    string EffectiveValue,
    string Source,
    bool IsFallback = false,
    string? FallbackSource = null);

public sealed record KmoConfigResponse(
    IReadOnlyList<KmoConfigEntry> Entries,
    IReadOnlyList<KmoConfigServiceChoice>? ActiveServices = null,
    KmoConfigFallbackMetadata? Fallback = null);

public sealed record KmoConfigUpdate(string ConfigKey, string ConfigValue, KmoCommandContext Context);

public sealed record KmoErrorEnvelope(
    string Status,
    string Code,
    string Message,
    object? Data);
