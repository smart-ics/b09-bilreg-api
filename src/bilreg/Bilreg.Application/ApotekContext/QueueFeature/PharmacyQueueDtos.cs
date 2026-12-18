using Bilreg.Domain.ApotekContext.QueueFeature;
using MediatR;

namespace Bilreg.Application.ApotekContext.QueueFeature;

#region Kiosk Intake DTOs

/// <summary>
/// Permintaan cetak / pengambilan nomor tiket antrean farmasi dari mesin kiosk mandiri.
/// </summary>
public record PharmacyQueueIntakeReq(
    string ServicePointId = "",
    string LayananId = "",
    string UserId = "KIOSK",
    string RegId = "",
    string WorkstationId = "");

/// <summary>
/// Data tiket hasil alokasi on-demand mesin antrean farmasi.
/// </summary>
public record PharmacyQueueIntakeResponse(
    string AntrianId,
    int NoUrut,
    string QueueLabel,
    string ServicePointId,
    string ServicePointName,
    string QueuePrefix,
    ApotekPhaseEnum ApotekPhase,
    DateTime TakenAt,
    int WaitingAheadCount,
    string PatientName = "",
    string MedicalRecordNo = "",
    string Penjamin = "",
    string RegId = "");

#endregion

#region Worklist Loket DTOs

/// <summary>
/// Kueri worklist antrean aktif untuk stasiun kerja petugas farmasi.
/// </summary>
public record PharmacyQueueWorklistQry(
    string LayananId,
    string? FilterTab = null,
    ApotekPhaseEnum? Phase = null,
    IReadOnlyList<string>? ServicePointIds = null) : IRequest<PharmacyQueueWorklistResponse>;

/// <summary>
/// Baris item ringkasan tiket antrean pada panel worklist petugas apotek.
/// </summary>
public record PharmacyQueueWorklistItemResponse(
    string AntrianId,
    int NoUrut,
    string QueueLabel,
    string ServicePointId,
    string ServicePointName,
    ApotekPhaseEnum ApotekPhase,
    int CallCountPenerimaan,
    DateTime LastCalledPenerimaanAt,
    int CallCountSerah,
    DateTime LastCalledSerahAt,
    DateTime TakenAt,
    DateTime ServedAt,
    DateTime PreparedAt,
    DateTime DoneAt,
    bool PasienHadir,
    DateTime PasienHadirAt,
    IReadOnlyList<string> DemandIds,
    string PatientName,
    string MedicalRecordNo,
    string RegistrationId,
    string DokterName,
    string PoliName,
    string Penjamin,
    bool IsCito,
    bool IsPaymentOverridden,
    string PaymentOverrideReason,
    string ClaimedByWorkstationId = "",
    string ClaimedByWorkstationName = "",
    string CalledServicePointId = "",
    WorkstationClaimStateEnum? WorkstationClaimState = null);

/// <summary>
/// Respons kumpulan antrean worklist per depo farmasi.
/// </summary>
public record PharmacyQueueWorklistResponse(
    string LayananId,
    IReadOnlyList<PharmacyQueueWorklistItemResponse> Items,
    int TotalCount,
    int WaitingCount,
    int PreparedCount,
    int WaitingTelaahCount = 0,
    int SkippedCount = 0,
    int ReadyForSaleCount = 0,
    int DoneCount = 0);

#endregion

#region Prescription & Demand Mapping DTOs

/// <summary>
/// Permintaan pengaitan tiket antrean farmasi ke dokumen permintaan obat (E-Resep / Jual Bebas).
/// </summary>
public record PharmacyQueueMapDemandReq(
    string AntrianId,
    int NoUrut,
    QueueDemandKindEnum DemandKind,
    string DemandId,
    string PasienTrackerId = "",
    QueueMappingMethodEnum MappingMethod = QueueMappingMethodEnum.Manual,
    string UserId = "",
    IReadOnlyList<string>? DemandIds = null);

/// <summary>
/// Data hasil pengaitan tiket antrean ke dokumen permintaan obat.
/// </summary>
public record PharmacyQueueMapDemandResponse(
    string AntrianId,
    int NoUrut,
    QueueDemandKindEnum DemandKind,
    string DemandId,
    DateTime MappedAt,
    bool Success);

#endregion

#region Pasien Hadir DTOs

/// <summary>
/// Permintaan penandaan kehadiran fisik pasien di depan loket penerimaan untuk resep yang belum ditelaah.
/// </summary>
public record PharmacyQueueFlagPasienHadirReq(
    QueueDemandKindEnum DemandKind,
    string DemandId,
    string AntrianId,
    int NoUrut,
    string UserId = "");

/// <summary>
/// Respons penandaan kehadiran fisik pasien yang akan disiarkan ke telaah resep.
/// </summary>
public record PharmacyQueueFlagPasienHadirResponse(
    QueueDemandKindEnum DemandKind,
    string DemandId,
    string AntrianId,
    int NoUrut,
    bool PasienHadir,
    DateTime PasienHadirAt,
    bool Success);

#endregion

#region Handover Resolution DTOs (Loket 2 Serah Obat)

/// <summary>
/// Permintaan penyelesaian penyerahan fisik obat di Loket 2 dengan evaluasi gating kasir/SEP.
/// </summary>
public record PharmacyQueueCompleteHandoverReq(
    string AntrianId,
    int NoUrut,
    string PenjualanId = "",
    string NoSep = "",
    bool IsPaymentOverridden = false,
    string PaymentOverrideReason = "",
    string PaymentOverridePharmacistId = "",
    string UserId = "",
    string? WorkstationId = null,
    byte[]? ExpectedRowVersion = null);

/// <summary>
/// Data hasil penyelesaian penyerahan fisik obat di Loket 2.
/// </summary>
public record PharmacyQueueCompleteHandoverResponse(
    string AntrianId,
    int NoUrut,
    ApotekPhaseEnum ApotekPhase,
    DateTime DoneAt,
    bool IsPaymentOverridden,
    bool Success,
    string Message);

#endregion

#region Service Point DTOs

/// <summary>
/// Data konfigurasi service point antrean depo farmasi.
/// </summary>
public record PharmacyServicePointResponse(
    string ServicePointId,
    string LayananId,
    string DisplayName,
    string QueuePrefix,
    bool Active,
    string? LayananName = null,
    ServiceStageEnum ServiceStage = ServiceStageEnum.Intake,
    IntakeScopeEnum IntakeScope = IntakeScopeEnum.All);

#endregion

#region Workstation & Display Snapshot DTOs

public record PharmacyWorkstationSummaryResponse(
    string WorkstationId,
    string LayananId,
    string LayananName,
    WorkstationTypeEnum WorkstationType,
    string DisplayName,
    bool Active);

public record PharmacyWorkstationDeviceConfigResponse(
    int? PrinterProxyPort,
    bool? AudioEnabled,
    int? PollIntervalMs,
    string? LocationName);

public record PharmacyWorkstationActiveCallResponse(
    string AntrianId,
    int NoUrut,
    string QueueLabel,
    string CalledServicePointId,
    WorkstationClaimStateEnum ClaimState,
    bool IsActive,
    long AnnouncementVersion,
    DateTime CalledAt,
    DateTime ServiceStartedAt,
    DateTime ReleasedAt,
    byte[] RowVersion);

public record PharmacyWorkstationDetailResponse(
    string WorkstationId,
    string LayananId,
    string LayananName,
    WorkstationTypeEnum WorkstationType,
    string DisplayName,
    bool Active,
    IReadOnlyList<PharmacyServicePointResponse> ServicePoints,
    PharmacyWorkstationDeviceConfigResponse DeviceConfig,
    PharmacyWorkstationActiveCallResponse? ActiveCall);

public record PharmacyWorkstationCallMutationResponse(
    string WorkstationId,
    string DisplayName,
    string LayananId,
    string AntrianId,
    int NoUrut,
    string QueueLabel,
    string CalledServicePointId,
    WorkstationClaimStateEnum ClaimState,
    bool IsActive,
    long AnnouncementVersion,
    DateTime CalledAt,
    byte[] RowVersion,
    bool Success,
    string Message);

public record WorkstationServicePointsResponse(
    string WorkstationId,
    IReadOnlyList<string> ServicePointIds);

public record PharmacyDisplayActiveCallItem(
    string WorkstationId,
    string DisplayName,
    string CalledServicePointId,
    string AntrianId,
    int NoUrut,
    string QueueLabel,
    WorkstationClaimStateEnum ClaimState,
    long AnnouncementVersion,
    DateTime CalledAt);

public record PharmacyDisplayQueueItem(
    string AntrianId,
    int NoUrut,
    string QueueLabel,
    string ServicePointId,
    ApotekPhaseEnum ApotekPhase,
    DateTime TakenAt,
    DateTime PreparedAt);

public record PharmacyDisplaySnapshotResponse(
    PharmacyWorkstationSummaryResponse Workstation,
    PharmacyWorkstationDeviceConfigResponse DeviceConfig,
    IReadOnlyList<PharmacyDisplayActiveCallItem> ActiveCalls,
    IReadOnlyList<PharmacyDisplayQueueItem> Waiting,
    IReadOnlyList<PharmacyDisplayQueueItem> Preparing,
    IReadOnlyList<PharmacyDisplayQueueItem> ReadyHandover);

#endregion

