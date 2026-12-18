using Bilreg.Domain.ApotekContext.QueueFeature;
using FluentAssertions;

namespace Bilreg.Test.ApotekContext.QueueFeature;

public class PharmacyServicePointModelTest
{
    [Fact]
    public void Create_initializes_active_service_point_with_normalized_prefix()
    {
        var model = PharmacyServicePointModel.Create("SP01", "DEP01", "Resep Non-Racikan", "a", ServiceStageEnum.Intake, IntakeScopeEnum.All);

        model.ServicePointId.Should().Be("SP01");
        model.LayananId.Should().Be("DEP01");
        model.DisplayName.Should().Be("Resep Non-Racikan");
        model.QueuePrefix.Should().Be("A");
        model.Active.Should().BeTrue();
    }

    [Fact]
    public void Create_throws_when_required_fields_are_missing()
    {
        Action blankId = () => PharmacyServicePointModel.Create("", "DEP01", "Resep", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        blankId.Should().Throw<ArgumentException>().WithParameterName("servicePointId");

        Action blankDepo = () => PharmacyServicePointModel.Create("SP01", "", "Resep", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        blankDepo.Should().Throw<ArgumentException>().WithParameterName("layananId");

        Action blankName = () => PharmacyServicePointModel.Create("SP01", "DEP01", "", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        blankName.Should().Throw<ArgumentException>().WithParameterName("displayName");

        Action blankPrefix = () => PharmacyServicePointModel.Create("SP01", "DEP01", "Resep", "", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        blankPrefix.Should().Throw<ArgumentException>().WithParameterName("value");

        Action longPrefix = () => PharmacyServicePointModel.Create("SP01", "DEP01", "Resep", "ABCDEF", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        longPrefix.Should().Throw<ArgumentException>().WithParameterName("value");
    }

    [Fact]
    public void Deactivate_and_Activate_toggle_active_status()
    {
        var model = PharmacyServicePointModel.Create("SP01", "DEP01", "Resep Non-Racikan", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        model.Active.Should().BeTrue();

        model.Deactivate();
        model.Active.Should().BeFalse();

        model.Activate();
        model.Active.Should().BeTrue();
    }

    [Fact]
    public void Update_changes_displayName_and_prefix()
    {
        var model = PharmacyServicePointModel.Create("SP01", "DEP01", "Resep Non-Racikan", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        model.Update("Resep Racikan", "b", ServiceStageEnum.Intake, IntakeScopeEnum.All);

        model.DisplayName.Should().Be("Resep Racikan");
        model.QueuePrefix.Should().Be("B");
    }

    [Fact]
    public void Rehydrate_restores_all_properties()
    {
        var model = PharmacyServicePointModel.Rehydrate("SP01", "DEP01", "Resep Non-Racikan", "A", ServiceStageEnum.Intake, IntakeScopeEnum.Bpjs, false);

        model.ServicePointId.Should().Be("SP01");
        model.LayananId.Should().Be("DEP01");
        model.DisplayName.Should().Be("Resep Non-Racikan");
        model.QueuePrefix.Should().Be("A");
        model.ServiceStage.Should().Be(ServiceStageEnum.Intake);
        model.IntakeScope.Should().Be(IntakeScopeEnum.Bpjs);
        model.Active.Should().BeFalse();
    }

    [Fact]
    public void Key_creates_expected_interface_key()
    {
        var key = PharmacyServicePointModel.Key("SP01");
        key.ServicePointId.Should().Be("SP01");
    }

    [Fact]
    public void Create_Intake_validates_prefix_and_scope()
    {
        var bpjs = PharmacyServicePointModel.Create(
            "SP-FAR-BPJS", "LYAPT", "Antrean BPJS", "a",
            ServiceStageEnum.Intake, IntakeScopeEnum.Bpjs);

        bpjs.ServiceStage.Should().Be(ServiceStageEnum.Intake);
        bpjs.IntakeScope.Should().Be(IntakeScopeEnum.Bpjs);
        bpjs.QueuePrefix.Should().Be("A");

        Action noneScope = () => PharmacyServicePointModel.Create(
            "SP01", "LYAPT", "Resep", "A",
            ServiceStageEnum.Intake, IntakeScopeEnum.None);
        noneScope.Should().Throw<ArgumentException>().WithParameterName("intakeScope");
    }

    [Fact]
    public void Create_Handover_normalizes_empty_prefix_and_rejects_nonempty_prefix_or_scope()
    {
        var handover = PharmacyServicePointModel.Create(
            "SP-FAR-SERAH", "LYAPT", "Penyerahan Obat", "   ",
            ServiceStageEnum.Handover, IntakeScopeEnum.None);

        handover.ServiceStage.Should().Be(ServiceStageEnum.Handover);
        handover.IntakeScope.Should().Be(IntakeScopeEnum.None);
        handover.QueuePrefix.Should().BeEmpty();

        Action withPrefix = () => PharmacyServicePointModel.Create(
            "SP-FAR-SERAH", "LYAPT", "Penyerahan Obat", "S",
            ServiceStageEnum.Handover, IntakeScopeEnum.None);
        withPrefix.Should().Throw<ArgumentException>().WithParameterName("queuePrefix");

        Action withScope = () => PharmacyServicePointModel.Create(
            "SP-FAR-SERAH", "LYAPT", "Penyerahan Obat", "",
            ServiceStageEnum.Handover, IntakeScopeEnum.All);
        withScope.Should().Throw<ArgumentException>().WithParameterName("intakeScope");
    }

    [Fact]
    public void Update_with_stage_and_scope_enforces_invariants()
    {
        var sp = PharmacyServicePointModel.Create(
            "SP01", "LYAPT", "Intake", "A",
            ServiceStageEnum.Intake, IntakeScopeEnum.All);

        sp.Update("Penyerahan", "", ServiceStageEnum.Handover, IntakeScopeEnum.None);

        sp.DisplayName.Should().Be("Penyerahan");
        sp.ServiceStage.Should().Be(ServiceStageEnum.Handover);
        sp.IntakeScope.Should().Be(IntakeScopeEnum.None);
        sp.QueuePrefix.Should().BeEmpty();
    }
}
