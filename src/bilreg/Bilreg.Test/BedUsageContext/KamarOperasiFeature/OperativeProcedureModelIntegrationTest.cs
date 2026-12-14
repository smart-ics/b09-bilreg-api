using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using FluentAssertions;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature;

public class OperativeProcedureModelIntegrationTest
{
    private static readonly DateTime RoomInAt = new(2026, 12, 14, 8, 0, 0);

    private static OpCaseModel CreateStartedOpCase()
    {
        var reg = RegModel.Default;
        var layanan = new LayananReff("LYN-OK", "Kamar Operasi");
        var dokter = new PpaReff("DR-ORD", "dr. Pengorder, Sp.B");
        var orderOp = OrderOpModel.CreateByReg(reg, layanan, dokter, "USER-01", RoomInAt.AddHours(-1));
        orderOp.SetProsedur("Laparotomi", "Apendisitis", KlasifikasiOperasiEnum.Besar);

        var opCase = OpCaseModel.Create(orderOp, RoomInAt.AddHours(-1));
        opCase.Start(RoomInAt);
        return opCase;
    }

    [Fact]
    public void SetWhoChecklist_AndSetActualTeam_OnOperativeProcedure_ShouldSyncWithOpCase()
    {
        var opCase = CreateStartedOpCase();
        var sut = OperativeProcedureModel.FromOpCase(opCase);
        var checklist = new WhoChecklistModel(true, true, true, "SPEC-100", RoomInAt.AddHours(1));
        var team = ActualTeamModel.Create(
            "DR-OP-01",
            "DR-AN-01",
            ["NS-01", "NS-02"],
            ["AST-01"],
            "USER-01",
            RoomInAt);

        sut.SetWhoChecklist(checklist);
        sut.SetActualTeam(team);

        sut.WhoChecklist.Should().Be(checklist);
        sut.ActualTeam.Should().Be(team);
        opCase.WhoChecklist.Should().Be(checklist);
        opCase.ActualTeam.Should().Be(team);
        opCase.HasCompleteWhoChecklist().Should().BeTrue();
        opCase.HasCoreTeam().Should().BeTrue();
        sut.Invoking(x => x.ValidateReadyForFinish()).Should().NotThrow();
    }

    [Fact]
    public void ValidateReadyForFinish_WhenWhoChecklistMissing_ShouldThrowSafetyChecklistIncomplete()
    {
        var opCase = CreateStartedOpCase();
        var sut = OperativeProcedureModel.FromOpCase(opCase);
        sut.SetActualTeam(ActualTeamModel.Create("DR-OP-01", "DR-AN-01", ["NS-01"], null, "USER-01", RoomInAt));

        var act = () => sut.ValidateReadyForFinish();

        act.Should().Throw<KmoBusinessException>()
            .Which.Code.Should().Be("KMO_SAFETY_CHECKLIST_INCOMPLETE");
    }

    [Fact]
    public void ValidateReadyForFinish_WhenActualTeamMissing_ShouldThrowCoreTeamIncomplete()
    {
        var opCase = CreateStartedOpCase();
        var sut = OperativeProcedureModel.FromOpCase(opCase);
        sut.SetWhoChecklist(new WhoChecklistModel(true, true, true));

        var act = () => sut.ValidateReadyForFinish();

        act.Should().Throw<KmoBusinessException>()
            .Which.Code.Should().Be("KMO_CORE_TEAM_INCOMPLETE");
    }

    [Fact]
    public void FinishIntraOp_AfterSettingModelsViaOperativeProcedure_ShouldTransitionToRecoveryStarted()
    {
        var opCase = CreateStartedOpCase();
        var sut = OperativeProcedureModel.FromOpCase(opCase);
        sut.SetWhoChecklist(new WhoChecklistModel(true, true, true, "SPEC-200", RoomInAt.AddMinutes(45)));
        sut.SetActualTeam(ActualTeamModel.Create("DR-OP-01", "DR-AN-01", ["NS-01"], null, "USER-01", RoomInAt));

        opCase.FinishIntraOp(RoomInAt.AddMinutes(60));

        sut.OrderOpState.Should().Be(OpCaseStateEnum.RecoveryStarted);
        sut.RoomOutDate.Should().Be(RoomInAt.AddMinutes(60));
    }

    [Fact]
    public void ReconstructOpCaseFromJson_ShouldPopulateWhoChecklistAndActualTeamModels()
    {
        var checklistJson = new WhoChecklistModel(true, true, true, "SPEC-300", RoomInAt.AddMinutes(50)).ToJson();
        var teamJson = ActualTeamModel.Create("DR-OP-01", "DR-AN-01", ["NS-01"], ["AST-01"], "USER-01", RoomInAt).ToJson();
        var baseCase = CreateStartedOpCase();

        var reconstructed = new OpCaseModel(
            baseCase.OrderOpId,
            baseCase.OrderOp,
            baseCase.Pasien,
            baseCase.OperasiName,
            baseCase.Reg,
            baseCase.UrgencyLevel,
            baseCase.ScheduleOp,
            baseCase.DischargeOp,
            baseCase.DuranteOp,
            OpCaseStateEnum.OpStarted,
            baseCase.ListStateHistory,
            baseCase.ListPpa,
            whoChecklistJson: checklistJson,
            actualTeamJson: teamJson,
            roomInDate: RoomInAt);

        var sut = OperativeProcedureModel.FromOpCase(reconstructed);

        sut.WhoChecklist.Should().NotBeNull();
        sut.WhoChecklist!.IsComplete.Should().BeTrue();
        sut.WhoChecklist.PengambilanSpesimen.Should().Be("SPEC-300");
        sut.ActualTeam.Should().NotBeNull();
        sut.ActualTeam!.OperatorId.Should().Be("DR-OP-01");
        sut.ActualTeam.AnesthesiologistId.Should().Be("DR-AN-01");
        sut.ActualTeam.NurseTeamIds.Should().Equal("NS-01");
        sut.ActualTeam.AssistantIds.Should().Equal("AST-01");
    }
}
