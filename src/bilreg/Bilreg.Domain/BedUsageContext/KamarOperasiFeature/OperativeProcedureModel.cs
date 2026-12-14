using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.PasienContext.PasienFeature;

namespace Bilreg.Domain.BedUsageContext.KamarOperasiFeature;

public sealed class OperativeProcedureModel : IOrderOpKey
{
    public OperativeProcedureModel(OpCaseModel opCase)
    {
        OpCase = opCase ?? throw new ArgumentNullException(nameof(opCase));
    }

    public static OperativeProcedureModel FromOpCase(OpCaseModel opCase) => new(opCase);

    public OpCaseModel OpCase { get; }

    public string OrderOpId => OpCase.OrderOpId;
    public OrderOpReff OrderOp => OpCase.OrderOp;
    public PasienReff Pasien => OpCase.Pasien;
    public RegReff Reg => OpCase.Reg;
    public string OperasiName => OpCase.OperasiName;
    public OpCaseStateEnum OrderOpState => OpCase.OrderOpState;
    public DateTime RoomInDate => OpCase.RoomInDate;
    public DateTime RoomOutDate => OpCase.RoomOutDate;
    public string StatusMaterialUsage => OpCase.StatusMaterialUsage;
    public string StatusBilling => OpCase.StatusBilling;
    public string StatusEmr => OpCase.StatusEmr;
    public long AggregateVersion => OpCase.AggregateVersion;

    public WhoChecklistModel? WhoChecklist => OpCase.WhoChecklist;
    public ActualTeamModel? ActualTeam => OpCase.ActualTeam;

    public void SetWhoChecklist(WhoChecklistModel checklist)
    {
        OpCase.SetWhoChecklist(checklist);
    }

    public void SetActualTeam(ActualTeamModel actualTeam)
    {
        OpCase.SetActualTeam(actualTeam);
    }

    public void ValidateReadyForFinish()
    {
        if (!OpCase.HasCompleteWhoChecklist())
            throw new KmoBusinessException(
                "KMO_SAFETY_CHECKLIST_INCOMPLETE",
                "WHO Checklist belum lengkap (Time-Out, Sign-Out, dan hitung kasa/instrumen wajib selesai).",
                422);

        if (!OpCase.HasCoreTeam())
            throw new KmoBusinessException(
                "KMO_CORE_TEAM_INCOMPLETE",
                "Tim inti operasi belum lengkap (minimal 3 anggota inti).",
                422);
    }
}
