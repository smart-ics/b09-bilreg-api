using Bilreg.Domain.ApotekContext.QueueFeature;
using FluentAssertions;

namespace Bilreg.Test.ApotekContext.QueueFeature;

public class PharmacyWorkstationCallSessionTest
{
    [Fact]
    public void Idle_creates_inactive_session()
    {
        var session = PharmacyWorkstationCallSession.Idle(" APT-RCV-01 ");

        session.WorkstationId.Should().Be("APT-RCV-01");
        session.AntrianId.Should().BeEmpty();
        session.NoUrut.Should().Be(0);
        session.CalledServicePointId.Should().BeEmpty();
        session.ClaimState.Should().Be(WorkstationClaimStateEnum.Idle);
        session.IsActive.Should().BeFalse();
        session.HasActiveClaim.Should().BeFalse();
    }

    [Fact]
    public void HasActiveClaim_is_true_only_when_active_with_ticket()
    {
        var now = new DateTime(2026, 12, 18, 10, 0, 0);
        var active = new PharmacyWorkstationCallSession(
            "APT-RCV-01",
            "ANT-01",
            5,
            "SP-FAR-BPJS",
            WorkstationClaimStateEnum.Called,
            true,
            1,
            now,
            new DateTime(3000, 1, 1),
            new DateTime(3000, 1, 1),
            new byte[] { 1, 2, 3, 4 });

        active.HasActiveClaim.Should().BeTrue();
        active.CalledServicePointId.Should().Be("SP-FAR-BPJS");
    }

    [Fact]
    public void Idle_throws_when_workstationId_blank()
    {
        Action act = () => PharmacyWorkstationCallSession.Idle(" ");
        act.Should().Throw<ArgumentException>().WithParameterName("workstationId");
    }
}
