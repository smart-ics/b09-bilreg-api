using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using System.Text.Json;

namespace Bilreg.Domain.BedUsageContext.KamarOperasiFeature;

public class OpCaseModel : IOrderOpKey
{
    private readonly List<OpCaseStateHistType> _listStateHistory;
    private readonly List<OpCasePpaType> _listPpa;

    private const string ROLE_REQUEST = "REQUESTER";
    
    #region CREATION
    public OpCaseModel(string orderOpId, OrderOpReff orderOp, 
        PasienReff pasien, string operasiName, 
        RegReff reg, UrgencyLevelEnum urgencyLevel,
        ScheduleOpReff scheduleOp, DischargeOpReff dischargeOp,
        DuranteOpReff duranteOp,
        OpCaseStateEnum opState,
        IEnumerable<OpCaseStateHistType> listStateHistory, 
        IEnumerable<OpCasePpaType> listPpa,
        string statusMaterialUsage = "NO_MATERIAL",
        string statusBilling = "PENDING",
        string statusEmr = "NOT_STARTED",
        string whoChecklistJson = "",
        string actualTeamJson = "",
        DateTime roomInDate = default,
        DateTime roomOutDate = default,
        string earlyExitReason = "",
        string emrReferenceId = "",
        long aggregateVersion = 0,
        string earlyExitStatus = "",
        string earlyExitDoctorId = "",
        string earlyExitNotes = "")
    {
        OrderOpId = orderOpId;
        OrderOp = orderOp;
        Pasien = pasien;
        OperasiName = operasiName;
        
        Reg = reg;
        UrgencyLevel = urgencyLevel;
        ScheduleOp = scheduleOp;
        DischargeOp = dischargeOp;
        DuranteOp = duranteOp;
        OrderOpState = opState;
        _listPpa = listPpa?.ToList() ?? [];
        _listStateHistory = listStateHistory?.ToList() ?? [];
        StatusMaterialUsage = string.IsNullOrWhiteSpace(statusMaterialUsage) ? "NO_MATERIAL" : statusMaterialUsage;
        StatusBilling = string.IsNullOrWhiteSpace(statusBilling) ? "PENDING" : statusBilling;
        StatusEmr = string.IsNullOrWhiteSpace(statusEmr) ? "NOT_STARTED" : statusEmr;
        WhoChecklistJson = whoChecklistJson ?? "";
        ActualTeamJson = actualTeamJson ?? "";
        WhoChecklist = WhoChecklistModel.FromJson(WhoChecklistJson);
        ActualTeam = ActualTeamModel.FromJson(ActualTeamJson);
        RoomInDate = roomInDate == default ? new DateTime(3000, 1, 1) : roomInDate;
        RoomOutDate = roomOutDate == default ? new DateTime(3000, 1, 1) : roomOutDate;
        EarlyExitReason = earlyExitReason ?? "";
        EmrReferenceId = emrReferenceId ?? "";
        AggregateVersion = aggregateVersion >= 0 ? aggregateVersion : 0;
        EarlyExitStatus = !string.IsNullOrWhiteSpace(earlyExitStatus)
            ? earlyExitStatus.Trim().ToUpperInvariant()
            : (!string.IsNullOrWhiteSpace(EarlyExitReason) ? StatusEmr : string.Empty);
        EarlyExitDoctorId = earlyExitDoctorId?.Trim() ?? string.Empty;
        EarlyExitNotes = !string.IsNullOrWhiteSpace(earlyExitNotes)
            ? earlyExitNotes.Trim()
            : EarlyExitReason;
    }
    public static OpCaseModel Default => new OpCaseModel(
        "-", OrderOpModel.Default.ToReff(), PasienModel.Default.ToReff(), "-", 
        RegModel.Default.ToReff(), UrgencyLevelEnum.Elective, ScheduleOpReff.Default, 
        DischargeOpReff.Default, DuranteOpReff.Default, OpCaseStateEnum.Requested, [], []);

    public static OpCaseModel Create(OrderOpModel orderOp, DateTime createdAt = default)
    {
        var listStateHist = new List<OpCaseStateHistType>
        {
            new(0, OpCaseStateEnum.Requested, createdAt)
        };
        var dokterRequester = new OpCasePpaType(0, orderOp.DokterPengorder, "REQUESTER", createdAt);
        var result = new OpCaseModel(orderOp.OrderOpId, orderOp.ToReff(),
            orderOp.Pasien, orderOp.NamaOperasi, orderOp.Reg, orderOp.UrgencyLevel,
            ScheduleOpReff.Default, DischargeOpReff.Default, DuranteOpReff.Default,
            OpCaseStateEnum.Requested, listStateHist, [dokterRequester]);
        return result;
    }
    #endregion

    #region PROPERTIES
    public string OrderOpId { get; init; }
    public OrderOpReff OrderOp { get; init; }
    public PasienReff Pasien { get; init; }
    public string OperasiName { get; init; }
    public RegReff Reg { get; private set; }
    public UrgencyLevelEnum UrgencyLevel { get; private set; }

    public ScheduleOpReff ScheduleOp { get; private set; }
    public DischargeOpReff DischargeOp { get; private set; }
    public DuranteOpReff DuranteOp { get; private set; }
    public OpCaseStateEnum OrderOpState { get; private set; }
    public string StatusMaterialUsage { get; private set; }
    public string StatusBilling { get; private set; }
    public string BillingStatus => StatusBilling;
    public string StatusEmr { get; private set; }
    public string EmrStatus => StatusEmr;
    public string WhoChecklistJson { get; private set; }
    public string ActualTeamJson { get; private set; }
    public WhoChecklistModel? WhoChecklist { get; private set; }
    public ActualTeamModel? ActualTeam { get; private set; }
    public DateTime RoomInDate { get; private set; }
    public DateTime RoomOutDate { get; private set; }
    public DateTime? RoomIn => RoomInDate != default && RoomInDate.Year < 3000 ? RoomInDate : null;
    public DateTime? RoomOut => RoomOutDate != default && RoomOutDate.Year < 3000 ? RoomOutDate : null;
    public TimeSpan? OccupancyDuration =>
        RoomIn.HasValue && RoomOut.HasValue && RoomOut.Value >= RoomIn.Value
            ? RoomOut.Value - RoomIn.Value
            : null;
    public string EarlyExitReason { get; private set; }
    public string EarlyExitStatus { get; private set; }
    public string EarlyExitDoctorId { get; private set; }
    public string EarlyExitNotes { get; private set; }
    public string EmrReferenceId { get; private set; }
    public long AggregateVersion { get; private set; }

    public void SaveProgress(DateTime? roomIn, IReadOnlyDictionary<string, string?> values)
    {
        EnsureInProgress();
        if (roomIn.HasValue)
        {
            if (roomIn.Value == default || roomIn.Value.Year >= 3000)
                throw new KmoBusinessException("KMO_INVALID_TIMESTAMP", "Waktu Room In tidak valid.", 422);
            if (RoomOutDate.Year < 3000 && roomIn.Value >= RoomOutDate)
                throw new KmoBusinessException("KMO_INVALID_TIMESTAMP", "Waktu Room In harus sebelum Room Out.", 422);
            RoomInDate = roomIn.Value;
            DuranteOp = new DuranteOpReff(roomIn.Value, DuranteOp.FinishTime);
        }

        if (values is null)
            throw new ArgumentNullException(nameof(values));

        var progress = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(WhoChecklistJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(WhoChecklistJson);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in doc.RootElement.EnumerateObject())
                    {
                        progress[prop.Name] = prop.Value.ValueKind switch
                        {
                            JsonValueKind.True => true,
                            JsonValueKind.False => false,
                            JsonValueKind.Null => null,
                            JsonValueKind.Number => prop.Value.GetDecimal(),
                            _ => prop.Value.GetString()
                        };
                    }
                }
            }
            catch (JsonException)
            {
                progress["rawWhoChecklist"] = WhoChecklistJson;
            }
        }
        foreach (var entry in values)
            progress[entry.Key] = entry.Value;
        WhoChecklistJson = JsonSerializer.Serialize(progress);
        AggregateVersion++;
    }

    public void SetWhoChecklist(bool timeOutComplete, bool signOutComplete,
        bool gauzeAndInstrumentCountMatch, string? specimenReference)
    {
        EnsureInProgress();
        var checklist = new WhoChecklistModel(
            timeOutComplete,
            signOutComplete,
            gauzeAndInstrumentCountMatch,
            specimenReference);
        ApplyWhoChecklist(checklist);
    }

    public void SetWhoChecklist(WhoChecklistModel checklist)
    {
        EnsureInProgress();
        if (checklist is null)
            throw new ArgumentNullException(nameof(checklist));
        ApplyWhoChecklist(checklist);
    }

    private void ApplyWhoChecklist(WhoChecklistModel checklist)
    {
        var payload = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(WhoChecklistJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(WhoChecklistJson);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in doc.RootElement.EnumerateObject())
                        payload[prop.Name] = prop.Value.Clone();
                }
            }
            catch (JsonException)
            {
                // Ignore non-JSON legacy content
            }
        }

        payload["TimeOutComplete"] = checklist.StatusTimeOut;
        payload["SignOutComplete"] = checklist.StatusSignOut;
        payload["GauzeAndInstrumentCountMatch"] = checklist.KelengkapanKassa;
        payload["SpecimenReference"] = checklist.PengambilanSpesimen;
        payload["CompletedAt"] = checklist.CompletedAt;

        WhoChecklist = checklist;
        WhoChecklistJson = JsonSerializer.Serialize(payload);
        AggregateVersion++;
    }

    public void SetActualTeam(IEnumerable<(string ActorId, string Role, bool CoreTeam)> members)
    {
        EnsureInProgress();
        var list = members?.ToList() ?? throw new ArgumentNullException(nameof(members));
        if (list.Count == 0 || list.Any(x => string.IsNullOrWhiteSpace(x.ActorId) || string.IsNullOrWhiteSpace(x.Role)))
            throw new KmoBusinessException("KMO_CORE_TEAM_INCOMPLETE", "Tim aktual operasi wajib memiliki anggota valid.", 422);
        ActualTeamJson = JsonSerializer.Serialize(list.Select(x => new { x.ActorId, x.Role, x.CoreTeam }));
        ActualTeam = ActualTeamModel.FromJson(ActualTeamJson);
        AggregateVersion++;
    }

    public void SetActualTeam(ActualTeamModel actualTeam)
    {
        EnsureInProgress();
        ActualTeam = actualTeam ?? throw new ArgumentNullException(nameof(actualTeam));
        ActualTeamJson = actualTeam.ToJson();
        AggregateVersion++;
    }

    public void EarlyExit(DateTime roomOut, string instructingDoctorId, string reason, bool hasConfirmedTariffs = false)
    {
        EnsureInProgress();
        if (RoomInDate == default || RoomInDate.Year >= 3000 || roomOut <= RoomInDate)
            throw new KmoBusinessException("KMO_INVALID_TIMESTAMP", "Waktu Room Out harus setelah Room In.", 422);
        if (string.IsNullOrWhiteSpace(instructingDoctorId))
            throw new KmoBusinessException("KMO_INVALID_EARLY_EXIT", "Dokter pemberi instruksi wajib diisi.", 422);
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 10)
            throw new KmoBusinessException("KMO_INVALID_EARLY_EXIT", "Alasan Early Exit minimal 10 karakter.", 422);
        var trimmedReason = reason.Trim();
        RoomOutDate = roomOut;
        DuranteOp = new DuranteOpReff(DuranteOp.StartTime, roomOut);
        EarlyExitReason = trimmedReason;
        EarlyExitNotes = trimmedReason;
        EarlyExitDoctorId = instructingDoctorId.Trim();
        EarlyExitStatus = "EARLY_EXIT_PENDING_EMR";
        StatusEmr = "EARLY_EXIT_PENDING_EMR";
        StatusBilling = hasConfirmedTariffs ? "BILLED" : "NO_BILLING";
        OrderOpState = OpCaseStateEnum.RecoveryStarted;
        UpsertStateHistory(OrderOpState, roomOut);
        AggregateVersion++;
    }

    public void UpdateMaterialStatus(StatusMaterialUsageEnum statusMaterialUsage)
        => UpdateMaterialStatus(statusMaterialUsage.ToString());

    public void UpdateMaterialStatus(string statusMaterialUsage)
    {
        StatusMaterialUsage = string.IsNullOrWhiteSpace(statusMaterialUsage)
            ? "NO_MATERIAL"
            : statusMaterialUsage.Trim().ToUpperInvariant();
        AggregateVersion++;
    }

    public void UpdateBillingStatus(string billingStatus)
    {
        StatusBilling = string.IsNullOrWhiteSpace(billingStatus)
            ? "PENDING"
            : billingStatus.Trim().ToUpperInvariant();
        AggregateVersion++;
    }

    public void UpdateEmrStatus(string emrStatus)
    {
        StatusEmr = string.IsNullOrWhiteSpace(emrStatus)
            ? "NOT_STARTED"
            : emrStatus.Trim().ToUpperInvariant();
        AggregateVersion++;
    }

    public void SavePacuProgress(string recoveryNotes, string transferDestination, string? kamarId)
    {
        if (OrderOpState != OpCaseStateEnum.RecoveryStarted)
            throw new KmoBusinessException(
                "KMO_INVALID_STATE",
                $"PACU progress hanya dapat disimpan saat berstatus RecoveryStarted. Status saat ini: {OrderOpState}.",
                409);

        if (string.IsNullOrWhiteSpace(transferDestination))
            throw new KmoBusinessException(
                "KMO_INVALID_PACU_DESTINATION",
                "Tujuan transfer PACU wajib diisi.",
                422);

        var payload = ParseWhoChecklistDictionary();
        payload["PacuRecoveryNotes"] = recoveryNotes?.Trim() ?? string.Empty;
        payload["PacuTransferDestination"] = transferDestination.Trim();
        payload["PacuKamarId"] = string.IsNullOrWhiteSpace(kamarId) ? null : kamarId.Trim();
        WhoChecklistJson = JsonSerializer.Serialize(payload);
        AggregateVersion++;
    }

    public (string RecoveryNotes, string TransferDestination, string? KamarId) GetPacuProgress()
    {
        if (string.IsNullOrWhiteSpace(WhoChecklistJson))
            return (string.Empty, string.Empty, null);

        try
        {
            using var doc = JsonDocument.Parse(WhoChecklistJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return (string.Empty, string.Empty, null);

            var notes = doc.RootElement.TryGetProperty("PacuRecoveryNotes", out var n) && n.ValueKind == JsonValueKind.String
                ? n.GetString() ?? string.Empty
                : string.Empty;
            var dest = doc.RootElement.TryGetProperty("PacuTransferDestination", out var d) && d.ValueKind == JsonValueKind.String
                ? d.GetString() ?? string.Empty
                : string.Empty;
            var kamar = doc.RootElement.TryGetProperty("PacuKamarId", out var k) && k.ValueKind == JsonValueKind.String
                ? k.GetString()
                : null;
            return (notes, dest, kamar);
        }
        catch (JsonException)
        {
            return (string.Empty, string.Empty, null);
        }
    }

    public void ApplyEmrCallback(string emrReference, string signOffStatus)
    {
        if (string.IsNullOrWhiteSpace(emrReference))
            throw new KmoBusinessException("KMO_EMR_REFERENCE_MISMATCH", "Referensi EMR wajib diisi.", 422);

        if (string.IsNullOrWhiteSpace(signOffStatus))
            throw new KmoBusinessException("KMO_INVALID_EMR_STATUS", "Status sign-off EMR wajib diisi.", 422);

        var normalizedRef = emrReference.Trim();
        if (!string.IsNullOrWhiteSpace(EmrReferenceId) &&
            EmrReferenceId != "-" &&
            !string.Equals(EmrReferenceId, normalizedRef, StringComparison.OrdinalIgnoreCase))
        {
            throw new KmoBusinessException(
                "KMO_EMR_REFERENCE_MISMATCH",
                $"Referensi EMR '{normalizedRef}' tidak cocok dengan operasi '{OrderOpId}'.",
                422,
                new { orderOpId = OrderOpId, expectedReference = EmrReferenceId, actualReference = normalizedRef });
        }

        if (string.IsNullOrWhiteSpace(EmrReferenceId) || EmrReferenceId == "-")
            EmrReferenceId = normalizedRef;

        var normalizedStatus = signOffStatus.Trim().ToUpperInvariant();
        if ((string.Equals(StatusEmr, "EARLY_EXIT_PENDING_EMR", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(EarlyExitStatus, "EARLY_EXIT_PENDING_EMR", StringComparison.OrdinalIgnoreCase)) &&
            normalizedStatus is "SIGNED_OFF" or "VERIFIED")
        {
            StatusEmr = "ABORTED_VERIFIED";
            EarlyExitStatus = "ABORTED_VERIFIED";
        }
        else
        {
            StatusEmr = normalizedStatus;
        }

        AggregateVersion++;
    }

    private Dictionary<string, object?> ParseWhoChecklistDictionary()
    {
        var payload = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(WhoChecklistJson))
            return payload;

        try
        {
            using var doc = JsonDocument.Parse(WhoChecklistJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    payload[prop.Name] = prop.Value.ValueKind switch
                    {
                        JsonValueKind.True => true,
                        JsonValueKind.False => false,
                        JsonValueKind.Null => null,
                        JsonValueKind.Number => prop.Value.GetDecimal(),
                        _ => prop.Value.GetString()
                    };
                }
            }
        }
        catch (JsonException)
        {
            payload["rawWhoChecklist"] = WhoChecklistJson;
        }

        return payload;
    }

    private void EnsureInProgress()
    {
        if (OrderOpState != OpCaseStateEnum.OpStarted)
            throw new KmoBusinessException(
                "KMO_INVALID_STATE",
                $"Operasi hanya dapat diubah saat berstatus OpStarted. Status saat ini: {OrderOpState}.",
                409);
    }

    public bool HasCompleteWhoChecklist()
    {
        if (WhoChecklist is not null)
            return WhoChecklist.IsComplete;
        if (string.IsNullOrWhiteSpace(WhoChecklistJson)) return false;
        using var json = JsonDocument.Parse(WhoChecklistJson);
        var root = json.RootElement;
        return root.TryGetProperty("TimeOutComplete", out var timeOut) && timeOut.ValueKind == JsonValueKind.True
            && root.TryGetProperty("SignOutComplete", out var signOut) && signOut.ValueKind == JsonValueKind.True
            && root.TryGetProperty("GauzeAndInstrumentCountMatch", out var count) && count.ValueKind == JsonValueKind.True;
    }

    public bool HasCoreTeam()
    {
        if (ActualTeam is not null && ActualTeam.HasCoreTeam())
            return true;
        if (string.IsNullOrWhiteSpace(ActualTeamJson)) return false;
        using var json = JsonDocument.Parse(ActualTeamJson);
        return json.RootElement.ValueKind == JsonValueKind.Array
            && json.RootElement.EnumerateArray().Count(x => x.TryGetProperty("CoreTeam", out var core) && core.ValueKind == JsonValueKind.True) >= 3;
    }

    public OpCaseReff? ActiveOpCase
    {
        get
        {
            return OrderOpState switch
            {
                OpCaseStateEnum.Requested => ToReff(),
                OpCaseStateEnum.Scheduled => ToReff(),
                OpCaseStateEnum.PreOpCleared => ToReff(),
                OpCaseStateEnum.OpStarted => ToReff(),
                OpCaseStateEnum.RecoveryStarted => ToReff(),
                OpCaseStateEnum.Discharged => null,
                OpCaseStateEnum.Cancelled => null,
                _ => null
            };
        }
    }
    public IEnumerable<OpCaseStateHistType> ListStateHistory => _listStateHistory;
    public IEnumerable<OpCasePpaType> ListPpa => _listPpa;
    #endregion

    #region BEHAVIOUR
    public void ScheduleDraft(ScheduleOpModel schedule, DateTime scheduledAt = default)
    {
        if (OrderOpState != OpCaseStateEnum.Requested)
            throw new InvalidOperationException($"Jadwal draf hanya dapat dialokasikan pada order berstatus Requested! Status saat ini: {OrderOpState}");

        ScheduleOp = schedule.ToReff();
        DuranteOp = DuranteOpReff.Default;
        SetListPpa(schedule.ListPpa
                    .Select(x =>
                    {
                        string profesi = x.Profesi.ProfesiName;
                        return new OpCasePpaType(x.NoUrut, x.Ppa, profesi, new DateTime(3000, 1, 1));
                    }), scheduledAt);
    }

    public void ConfirmSchedule(ScheduleOpModel schedule, DateTime scheduledAt = default)
    {
        if (OrderOpState != OpCaseStateEnum.Requested)
            throw new InvalidOperationException($"Konfirmasi jadwal hanya dapat dilakukan pada order berstatus Requested! Status saat ini: {OrderOpState}");

        if (schedule.IsDraft)
            throw new InvalidOperationException("Tidak dapat mengonfirmasi jadwal operasi yang masih berstatus draf!");

        ScheduleOp = schedule.ToReff();
        DuranteOp = DuranteOpReff.Default;
        OrderOpState = OpCaseStateEnum.Scheduled;
        SetListPpa(schedule.ListPpa
                    .Select(x =>
                    {
                        string profesi = x.Profesi.ProfesiName;
                        return new OpCasePpaType(x.NoUrut, x.Ppa, profesi, new DateTime(3000, 1, 1));
                    }), scheduledAt);

        UpsertStateHistory(OrderOpState, scheduledAt);
    }

    public void PreOpClear(string userId, DateTime clearedAt)
    {
        if (OrderOpState != OpCaseStateEnum.Scheduled)
            throw new InvalidOperationException(
                $"Pre-Operative Clearance hanya dapat ditetapkan pada OpCase berstatus Scheduled. Status saat ini: {OrderOpState}");

        OrderOpState = OpCaseStateEnum.PreOpCleared;
        UpsertStateHistory(OrderOpState, clearedAt);
    }

    public void Schedule(ScheduleOpModel schedule, DateTime scheduledAt = default)
    {
        if ((int)OrderOpState >= (int)OpCaseStateEnum.OpStarted)
            throw new ArgumentException("Status Operasi tidak dapat diubah scheduled!");

        ScheduleOp = schedule.ToReff();
        DuranteOp = DuranteOpReff.Default;
        OrderOpState = OpCaseStateEnum.Scheduled;
        SetListPpa(schedule.ListPpa
                    .Select(x =>
                    {
                        string profesi = x.Profesi.ProfesiName;
                        return new OpCasePpaType(x.NoUrut, x.Ppa, profesi, new DateTime(3000, 1, 1));
                    }), scheduledAt);

        UpsertStateHistory(OrderOpState, scheduledAt);
    }

    public void Start(DateTime startTime)
    {
        if ((int)OrderOpState >= (int)OpCaseStateEnum.RecoveryStarted)
            throw new ArgumentException("Status Operasi tidak dapat diubah started!");

        DuranteOp = new DuranteOpReff(startTime, new DateTime(3000, 1, 1));
        RoomInDate = startTime;
        OrderOpState = OpCaseStateEnum.OpStarted;

        UpsertStateHistory(OrderOpState, startTime);
        AggregateVersion++;
    }

    public void StartIntraOp(
        DateTime roomIn,
        IEnumerable<(string ActorId, string Role, bool CoreTeam)>? seededTeam = null,
        bool citoOverride = false,
        string? citoOverrideReason = null,
        bool pendingEmrSignOff = false)
    {
        if (roomIn == default || roomIn.Year >= 3000)
            throw new KmoBusinessException("KMO_INVALID_TIMESTAMP", "Waktu Room In tidak valid.", 422);

        if (OrderOpState != OpCaseStateEnum.PreOpCleared)
        {
            var canCitoBypass = citoOverride
                && OrderOpState == OpCaseStateEnum.Scheduled
                && UrgencyLevel == UrgencyLevelEnum.Cito
                && !string.IsNullOrWhiteSpace(citoOverrideReason)
                && citoOverrideReason.Trim().Length >= 10;
            if (!canCitoBypass)
                throw new KmoBusinessException(
                    "KMO_PREOP_NOT_CLEARED",
                    $"Tindakan operasi hanya dapat dimulai setelah Pre-Operative Clearance selesai atau override CITO yang valid. Status saat ini: {OrderOpState}.",
                    422);
        }

        DuranteOp = new DuranteOpReff(roomIn, new DateTime(3000, 1, 1));
        RoomInDate = roomIn;
        OrderOpState = OpCaseStateEnum.OpStarted;
        if (citoOverride || pendingEmrSignOff)
            StatusEmr = "PENDING_EMR_SIGNOFF";

        if (string.IsNullOrWhiteSpace(ActualTeamJson) && seededTeam is not null)
        {
            var teamList = seededTeam
                .Where(x => !string.IsNullOrWhiteSpace(x.ActorId) && !string.IsNullOrWhiteSpace(x.Role))
                .Select(x => new { x.ActorId, x.Role, x.CoreTeam })
                .ToList();
            if (teamList.Count > 0)
            {
                ActualTeamJson = JsonSerializer.Serialize(teamList);
                ActualTeam = ActualTeamModel.FromJson(ActualTeamJson);
            }
        }

        UpsertStateHistory(OrderOpState, roomIn);
        AggregateVersion++;
    }

    [Obsolete("CancelStart is deprecated and not an active target action path.")]
    public void CancelStart()
    {
        if ((int)OrderOpState >= (int)OpCaseStateEnum.RecoveryStarted)
            throw new ArgumentException("Status Operasi tidak dapat diubah scheduled/preOpCleared!");

        NormalizeStateHistoryNoUrut();

        // Prefer PreOpCleared if it exists, otherwise Scheduled
        OrderOpState = _listStateHistory.Any(x =>
            x.OpCaseState == OpCaseStateEnum.PreOpCleared)
                ? OpCaseStateEnum.PreOpCleared
                : OpCaseStateEnum.Scheduled;

        DuranteOp = DuranteOpReff.Default;
    }

    public void Finish(DateTime finishTime)
    {
        if ((int)OrderOpState != (int)OpCaseStateEnum.OpStarted)
            throw new ArgumentException("Status Operasi tidak dapat diubah finished!");
        if (RoomInDate == default || finishTime <= RoomInDate)
            throw new ArgumentException("Waktu Room Out harus setelah Room In.");
        RoomOutDate = finishTime;
        DuranteOp = new DuranteOpReff(DuranteOp.StartTime, finishTime);
        OrderOpState = OpCaseStateEnum.RecoveryStarted;

        UpsertStateHistory(OrderOpState, finishTime);
        AggregateVersion++;
    }

    public void FinishIntraOp(DateTime finishTime)
    {
        EnsureInProgress();
        if (RoomInDate == default || RoomInDate.Year >= 3000 || finishTime <= RoomInDate)
            throw new KmoBusinessException("KMO_INVALID_TIMESTAMP", "Waktu Room Out harus setelah Room In.", 422);
        if (!HasCompleteWhoChecklist())
            throw new KmoBusinessException("KMO_SAFETY_CHECKLIST_INCOMPLETE", "WHO Checklist belum lengkap (Time-Out, Sign-Out, dan hitung kasa/instrumen wajib selesai).", 422);
        if (!HasCoreTeam())
            throw new KmoBusinessException("KMO_CORE_TEAM_INCOMPLETE", "Tim inti operasi belum lengkap (minimal 3 anggota inti).", 422);

        RoomOutDate = finishTime;
        DuranteOp = new DuranteOpReff(DuranteOp.StartTime, finishTime);
        StatusBilling = "BILLED";
        OrderOpState = OpCaseStateEnum.RecoveryStarted;

        UpsertStateHistory(OrderOpState, finishTime);
        AggregateVersion++;
    }

    public void Discharge(DischargeOpModel discharge, DateTime dischargedAt = default)
    {
        if ((int)OrderOpState != (int)OpCaseStateEnum.RecoveryStarted)
            throw new ArgumentException("Status Operasi tidak dapat diubah discharged!");
        DischargeOp = discharge.ToReff();
        OrderOpState = OpCaseStateEnum.Discharged;

        UpsertStateHistory(OrderOpState, dischargedAt);
    }

    public void DischargePacu(DischargeOpModel discharge, DateTime dischargedAt)
    {
        if (OrderOpState != OpCaseStateEnum.RecoveryStarted)
            throw new KmoBusinessException(
                "KMO_INVALID_STATE",
                $"Discharge hanya dapat dilakukan saat berstatus RecoveryStarted. Status saat ini: {OrderOpState}.",
                409);

        DischargeOp = discharge.ToReff();
        OrderOpState = OpCaseStateEnum.Discharged;

        UpsertStateHistory(OrderOpState, dischargedAt);
        AggregateVersion++;
    }

    public void CancelSchedule()
    {
        if ((int)OrderOpState >= (int)OpCaseStateEnum.OpStarted)
            throw new InvalidOperationException("Status Operasi tidak dapat diubah started!");

        NormalizeStateHistoryNoUrut();

        OrderOpState = OpCaseStateEnum.Requested;
        ScheduleOp = ScheduleOpReff.Default;
        DuranteOp = DuranteOpReff.Default;
    }

    public void CancelOrder(DateTime cancelledAt = default)
    {
        if ((int)OrderOpState >= (int)OpCaseStateEnum.OpStarted)
            throw new InvalidOperationException("Status Operasi tidak dapat dibatalkan!");

        OrderOpState = OpCaseStateEnum.Cancelled;
        ScheduleOp = ScheduleOpReff.Default;
        DuranteOp = DuranteOpReff.Default;

        UpsertStateHistory(OrderOpState, cancelledAt);
    }

    public OpCaseReff ToReff() => new OpCaseReff(OrderOp.OrderOpId, OrderOp.OrderDate,
        Pasien, OrderOpState);
    #endregion

    #region PRIVATE METHODS
    private void SetListPpa(IEnumerable<OpCasePpaType> listPpa, DateTime assignedAt)
    {
        if (listPpa == null)
            return;

        // Index incoming data by Ppa
        var incomingMap = listPpa.ToDictionary(x => x.Ppa);

        // 1. Remove PPAs that no longer exist in incoming list
        //    EXCEPT those with Role == "REQUESTER"
        _listPpa.RemoveAll(x =>
            x.Role != ROLE_REQUEST &&
            !incomingMap.ContainsKey(x.Ppa)
        );

        // 2. Add missing PPAs
        foreach (var incoming in listPpa)
        {
            if (_listPpa.Any(x => x.Ppa == incoming.Ppa))
                continue;

            var newItem = new OpCasePpaType(
                NoUrut: 0, // will be normalized later
                Ppa: incoming.Ppa,
                Role: incoming.Role,
                AssignDate: assignedAt
            );

            _listPpa.Add(newItem);
        }

        // 3. Normalize NoUrut
        //    - REQUESTER => NoUrut = 0
        //    - Others => contiguous starting from 1
        var requesterItems = _listPpa
            .Where(x => x.Role == ROLE_REQUEST)
            .Select(x => x with { NoUrut = 0 })
            .ToList();

        var nonRequesterItems = _listPpa
            .Where(x => x.Role != ROLE_REQUEST)
            .OrderBy(x => x.NoUrut)
            .ToList();

        _listPpa.Clear();

        _listPpa.AddRange(requesterItems);

        int noUrut = 1;
        foreach (var item in nonRequesterItems)
        {
            _listPpa.Add(item with { NoUrut = noUrut++ });
        }
    }

    private void UpsertStateHistory(OpCaseStateEnum newState, DateTime occurredAt = default)
    {
        // Find existing state
        var existingIndex = _listStateHistory
            .FindIndex(x => x.OpCaseState == newState);

        if (existingIndex >= 0)
        {
            // Update timestamp only
            _listStateHistory[existingIndex] =
                _listStateHistory[existingIndex] with
                {
                    StateTimestamp = occurredAt
                };
        }
        else
        {
            // Append new state
            _listStateHistory.Add(
                new OpCaseStateHistType(
                    NoUrut: 0, // normalized later
                    OpCaseState: newState,
                    StateTimestamp: occurredAt
                )
            );
        }

        NormalizeStateHistoryNoUrut();
    }

    private void NormalizeStateHistoryNoUrut()
    {
        // Order by logical state progression, not insertion order
        var ordered = _listStateHistory
            .OrderBy(x => x.OpCaseState)
            .ToList();

        _listStateHistory.Clear();

        for (int i = 0; i < ordered.Count; i++)
        {
            _listStateHistory.Add(
                ordered[i] with { NoUrut = i }
            );
        }
    }
    #endregion
}

public record ScheduleOpReff(string ScheduleOpId, DateTime ScheduledDate)
{
    public static ScheduleOpReff Default => new ScheduleOpReff("-", new DateTime(3000, 1, 1));
};

public record DischargeOpReff(string DischargeOpId, DateTime DischargedDate)
{
    public static DischargeOpReff Default => new DischargeOpReff("-", new DateTime(3000, 1, 1));
};

public record DuranteOpReff(DateTime StartTime, DateTime FinishTime)
{
    public static DuranteOpReff Default => new DuranteOpReff(new DateTime(3000, 1, 1), new DateTime(3000, 1, 1));
}

public record OpCaseReff(string OrderOpId, DateTime OrderOpDate,
    PasienReff Pasien, OpCaseStateEnum OpCaseState);
