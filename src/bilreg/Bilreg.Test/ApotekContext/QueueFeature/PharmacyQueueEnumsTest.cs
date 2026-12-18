using Bilreg.Domain.ApotekContext.QueueFeature;
using FluentAssertions;

namespace Bilreg.Test.ApotekContext.QueueFeature;

public class PharmacyQueueEnumsTest
{
    [Fact]
    public void ApotekPhaseEnum_has_expected_values()
    {
        ((int)ApotekPhaseEnum.TAKEN).Should().Be(1);
        ((int)ApotekPhaseEnum.PENERIMAAN).Should().Be(2);
        ((int)ApotekPhaseEnum.PENYIAPAN).Should().Be(3);
        ((int)ApotekPhaseEnum.SIAP_SERAH).Should().Be(4);
        ((int)ApotekPhaseEnum.SERAH_OBAT).Should().Be(5);
        ((int)ApotekPhaseEnum.SELESAI).Should().Be(6);
        ((int)ApotekPhaseEnum.DILEWATI).Should().Be(7);
        ((int)ApotekPhaseEnum.BATAL).Should().Be(8);
        ((int)ApotekPhaseEnum.NO_SHOW).Should().Be(9);
    }

    [Fact]
    public void ServiceStageEnum_has_expected_values()
    {
        ((int)ServiceStageEnum.Intake).Should().Be(1);
        ((int)ServiceStageEnum.Handover).Should().Be(2);
    }

    [Fact]
    public void IntakeScopeEnum_has_expected_values()
    {
        ((int)IntakeScopeEnum.None).Should().Be(0);
        ((int)IntakeScopeEnum.Bpjs).Should().Be(1);
        ((int)IntakeScopeEnum.Umum).Should().Be(2);
        ((int)IntakeScopeEnum.All).Should().Be(3);
    }

    [Fact]
    public void WorkstationTypeEnum_has_expected_values()
    {
        ((int)WorkstationTypeEnum.Operator).Should().Be(1);
        ((int)WorkstationTypeEnum.Kiosk).Should().Be(2);
        ((int)WorkstationTypeEnum.Display).Should().Be(3);
    }

    [Fact]
    public void WorkstationClaimStateEnum_has_expected_values()
    {
        ((int)WorkstationClaimStateEnum.Idle).Should().Be(0);
        ((int)WorkstationClaimStateEnum.Called).Should().Be(1);
        ((int)WorkstationClaimStateEnum.InService).Should().Be(2);
    }
}
