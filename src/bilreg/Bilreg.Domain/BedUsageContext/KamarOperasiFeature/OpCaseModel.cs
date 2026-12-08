using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.PasienContext.PasienFeature;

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
        IEnumerable<OpCasePpaType> listPpa)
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
        OrderOpState = OpCaseStateEnum.OpStarted;

        UpsertStateHistory(OrderOpState, startTime);
    }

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
        DuranteOp = new DuranteOpReff(DuranteOp.StartTime, finishTime);
        OrderOpState = OpCaseStateEnum.RecoveryStarted;

        UpsertStateHistory(OrderOpState, finishTime);
    }

    public void Discharge(DischargeOpModel discharge, DateTime dischargedAt = default)
    {
        if ((int)OrderOpState != (int)OpCaseStateEnum.RecoveryStarted)
            throw new ArgumentException("Status Operasi tidak dapat diubah discharged!");
        DischargeOp = discharge.ToReff();
        OrderOpState = OpCaseStateEnum.Discharged;

        UpsertStateHistory(OrderOpState, dischargedAt);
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
