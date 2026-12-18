using Bilreg.Domain.ApotekContext.QueueFeature;
using Bilreg.Test.ApotekContext.Support;
using FluentAssertions;

namespace Bilreg.Test.ApotekContext.QueueFeature;

public class PharmacyQueueOperationRepoTest
{
    [Fact]
    public void WorkstationCall_CombinedStage_TracksCalledServicePointId_And_EnforcesRowVersionConcurrency()
    {
        var repo = new InMemoryPharmacyQueueOperationRepo();
        var spIntake = PharmacyServicePointModel.Create("SP-IGD-IN", "LYIGD", "Intake IGD", "G", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        var spHandover = PharmacyServicePointModel.Create("SP-IGD-SRH", "LYIGD", "Serah IGD", "", ServiceStageEnum.Handover, IntakeScopeEnum.None);
        var wsCombined = PharmacyWorkstationModel.Create("WS-IGD-01", "LYIGD", WorkstationTypeEnum.Operator, "Loket IGD 1");
        repo.SeedWorkstation(wsCombined, spIntake, spHandover);

        var now = new DateTime(2026, 12, 18, 10, 0, 0);
        var entry = ApotekQueueEntryModel.Create("ANT-1", 1, "SP-IGD-IN", "G", now, "REG-1", "PAS-1");
        repo.SeedEntry(entry);

        // 1. CallNext (Intake) writes CalledServicePointId = SP-IGD-IN
        var callIntake = repo.CallNextWorkstation("WS-IGD-01", null, null, Array.Empty<byte>(), "petugas1", now);
        callIntake.Success.Should().BeTrue();
        callIntake.CalledServicePointId.Should().Be("SP-IGD-IN");
        callIntake.AnnouncementVersion.Should().Be(1);

        // Stale RowVersion is rejected
        var staleRecall = repo.RecallWorkstation("WS-IGD-01", new byte[] { 9, 9, 9 }, "petugas1", now.AddSeconds(5));
        staleRecall.Success.Should().BeFalse();

        // Valid Recall increments AnnouncementVersion & CallCountPenerimaan
        var recall = repo.RecallWorkstation("WS-IGD-01", callIntake.RowVersion, "petugas1", now.AddSeconds(5));
        recall.Success.Should().BeTrue();
        recall.AnnouncementVersion.Should().Be(2);
        entry.CallCountPenerimaan.Should().Be(2);

        // StartService & Release
        var start = repo.StartServiceWorkstation("WS-IGD-01", recall.RowVersion, "petugas1", now.AddSeconds(10));
        start.Success.Should().BeTrue();
        var release = repo.ReleaseWorkstation("WS-IGD-01", start.RowVersion, "petugas1", now.AddSeconds(20));
        release.Success.Should().BeTrue();

        // Transition entry to SIAP_SERAH and call via same combined Workstation (Handover stage)
        entry.TransitionToPenyiapan();
        entry.ConsolidateToSiapSerah(now.AddSeconds(40));

        var callSerah = repo.CallSerahWorkstation("WS-IGD-01", null, null, release.RowVersion, "petugas1", now.AddSeconds(50));
        callSerah.Success.Should().BeTrue();
        callSerah.CalledServicePointId.Should().Be("SP-IGD-SRH");
        entry.CallCountSerah.Should().Be(1);

        var complete = repo.CompleteHandoverWorkstation("WS-IGD-01", callSerah.RowVersion, "petugas1", now.AddSeconds(60));
        complete.Success.Should().BeTrue();
        entry.ApotekPhase.Should().Be(ApotekPhaseEnum.SELESAI);
        repo.ListActiveWorkstationCalls("LYIGD").Should().BeEmpty();
    }

    [Fact]
    public async Task WorkstationCall_RaceCondition_OnlyOneOperatorClaimsSameTicket()
    {
        var repo = new InMemoryPharmacyQueueOperationRepo();
        var sp = PharmacyServicePointModel.Create("SP-BPJS", "LYAPT", "BPJS", "A", ServiceStageEnum.Intake, IntakeScopeEnum.Bpjs);
        var wsA = PharmacyWorkstationModel.Create("WS-A", "LYAPT", WorkstationTypeEnum.Operator, "Loket A");
        var wsB = PharmacyWorkstationModel.Create("WS-B", "LYAPT", WorkstationTypeEnum.Operator, "Loket B");
        repo.SeedWorkstation(wsA, sp);
        repo.SeedWorkstation(wsB, sp);

        var now = new DateTime(2026, 12, 18, 10, 0, 0);
        repo.SeedEntry(ApotekQueueEntryModel.Create("ANT-1", 1, "SP-BPJS", "A", now, "REG-1", "PAS-1"));

        var results = await Task.WhenAll(
            Task.Run(() => repo.CallNextWorkstation("WS-A", "ANT-1", 1, Array.Empty<byte>(), "u1", now)),
            Task.Run(() => repo.CallNextWorkstation("WS-B", "ANT-1", 1, Array.Empty<byte>(), "u2", now)));

        results.Count(r => r.Success).Should().Be(1);
        results.Count(r => !r.Success).Should().Be(1);
        repo.ListActiveWorkstationCalls("LYAPT").Should().ContainSingle();
    }
}
