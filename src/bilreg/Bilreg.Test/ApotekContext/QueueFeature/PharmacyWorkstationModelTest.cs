using Bilreg.Domain.ApotekContext.QueueFeature;
using FluentAssertions;

namespace Bilreg.Test.ApotekContext.QueueFeature;

public class PharmacyWorkstationModelTest
{
    [Fact]
    public void Create_initializes_active_workstation()
    {
        var model = PharmacyWorkstationModel.Create(
            " APT-RCV-01 ", " LYAPT ", WorkstationTypeEnum.Operator, " Loket Penerimaan 1 ");

        model.WorkstationId.Should().Be("APT-RCV-01");
        model.LayananId.Should().Be("LYAPT");
        model.WorkstationType.Should().Be(WorkstationTypeEnum.Operator);
        model.DisplayName.Should().Be("Loket Penerimaan 1");
        model.Active.Should().BeTrue();
    }

    [Fact]
    public void Create_throws_when_required_fields_invalid()
    {
        Action blankId = () => PharmacyWorkstationModel.Create("", "LYAPT", WorkstationTypeEnum.Operator, "Loket 1");
        blankId.Should().Throw<ArgumentException>().WithParameterName("workstationId");

        Action blankLayanan = () => PharmacyWorkstationModel.Create("WS01", "", WorkstationTypeEnum.Kiosk, "Kiosk 1");
        blankLayanan.Should().Throw<ArgumentException>().WithParameterName("layananId");

        Action longLayanan = () => PharmacyWorkstationModel.Create("WS01", "LYAPT1", WorkstationTypeEnum.Kiosk, "Kiosk 1");
        longLayanan.Should().Throw<ArgumentException>().WithParameterName("layananId");

        Action invalidType = () => PharmacyWorkstationModel.Create("WS01", "LYAPT", (WorkstationTypeEnum)99, "Kiosk 1");
        invalidType.Should().Throw<ArgumentException>().WithParameterName("workstationType");

        Action blankName = () => PharmacyWorkstationModel.Create("WS01", "LYAPT", WorkstationTypeEnum.Display, "");
        blankName.Should().Throw<ArgumentException>().WithParameterName("displayName");
    }

    [Fact]
    public void Update_Activate_Deactivate_and_Rehydrate_behave_as_expected()
    {
        var model = PharmacyWorkstationModel.Rehydrate(
            "WS-DISP-01", "LYAPT", WorkstationTypeEnum.Display, "TV Ruang Tunggu", false);
        model.Active.Should().BeFalse();

        model.Activate();
        model.Active.Should().BeTrue();

        model.Update("LYIGD", WorkstationTypeEnum.Operator, "Loket IGD");
        model.LayananId.Should().Be("LYIGD");
        model.WorkstationType.Should().Be(WorkstationTypeEnum.Operator);
        model.DisplayName.Should().Be("Loket IGD");

        model.Deactivate();
        model.Active.Should().BeFalse();

        PharmacyWorkstationModel.Key("WS-DISP-01").WorkstationId.Should().Be("WS-DISP-01");
    }
}
