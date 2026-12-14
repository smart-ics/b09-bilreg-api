using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Domain.PasienContext.PasienFeature;

namespace Bilreg.Infrastructure.BedUsageContext.KamarOperasiFeature;

public record OpCaseDto(
    string OrderOpId,
    DateTime OrderDate,
    string NamaOperasi,
    string PasienId,
    string RegId,
    string ScheduleOpId,
    DateTime ScheduledDate,
    string DischargeOpId,
    DateTime DischargedDate,
    DateTime StartedDate,
    DateTime FinishedDate,
    int OrderOpState,
    string StatusMaterialUsage,
    string StatusBilling,
    string StatusEmr,
    string WhoChecklistJson,
    string ActualTeamJson,
    DateTime RoomInDate,
    DateTime RoomOutDate,
    string EarlyExitReason,
    string EmrReferenceId,
    string PasienName,
    string TglLahir,
    string Gender,
    int UrgencyLevel)
{
    public static OpCaseDto FromModel(OpCaseModel model)
    {
        var tglLahir = model.Pasien.TglLahir.ToString("yyyy-MM-dd");
        var result = new OpCaseDto(model.OrderOpId,
            model.OrderOp.OrderDate,
            model.OrderOp.NamaOperasi,
            model.Pasien.PasienId,
            model.Reg.RegId,
            model.ScheduleOp.ScheduleOpId,
            model.ScheduleOp.ScheduledDate,
            model.DischargeOp.DischargeOpId,
            model.DischargeOp.DischargedDate,
            model.DuranteOp.StartTime,
            model.DuranteOp.FinishTime,
            (int)model.OrderOpState,
            model.StatusMaterialUsage, model.StatusBilling, model.StatusEmr,
            model.WhoChecklistJson, model.ActualTeamJson, model.RoomInDate,
            model.RoomOutDate, model.EarlyExitReason, model.EmrReferenceId,
            model.Pasien.PasienName, tglLahir, model.Pasien.Gender,
            (int)model.UrgencyLevel);
        return result;
    }

    public OpCaseModel ToModel(
        IEnumerable<OpCaseStateHistType> listHist,
        IEnumerable<OpCasePpaType> listPpa)
    {
        var orderOp = new OrderOpReff(OrderOpId, OrderDate, NamaOperasi);
        var pasien = new PasienReff(PasienId, PasienName, DateOnly.Parse(TglLahir), Gender);
        var reg = RegId == "" ?
            RegModel.Default.ToReff() :
            new RegReff(RegId, PasienId, PasienName);
        var schedule = new ScheduleOpReff(ScheduleOpId, ScheduledDate);
        var discharge = new DischargeOpReff(DischargeOpId, DischargedDate);
        var durante = new DuranteOpReff(StartedDate, FinishedDate);
        var result = new OpCaseModel(OrderOpId, orderOp, pasien, NamaOperasi,
            reg, (UrgencyLevelEnum)UrgencyLevel, schedule, discharge, durante,
            (OpCaseStateEnum)OrderOpState, listHist, listPpa,
            StatusMaterialUsage, StatusBilling, StatusEmr, WhoChecklistJson,
            ActualTeamJson, RoomInDate, RoomOutDate, EarlyExitReason, EmrReferenceId);
        return result;
    }
}