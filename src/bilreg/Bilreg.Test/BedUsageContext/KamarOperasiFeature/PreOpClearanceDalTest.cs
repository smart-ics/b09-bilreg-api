using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Infrastructure.BedUsageContext.KamarOperasiFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using FluentAssertions;
using Nuna.Lib.TransactionHelper;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature;

public class PreOpClearanceDalTest
{
    private readonly PreOpClearanceDal _sut = new(ConnStringHelper.GetTestEnv());

    private static PreOpClearanceDto Faker(
        string clearanceId = "CLR-TEST-001",
        string scheduleOpId = "SCH-TEST-001",
        string orderOpId = "ORD-TEST-001",
        int noUrut = 1,
        string dokterOverrideId = "",
        int statusSignOffOverrideEmr = 0,
        DateTime? completedAt = null,
        DateTime? vodDate = null)
        => new(
            ClearanceId: clearanceId,
            ScheduleOpId: scheduleOpId,
            OrderOpId: orderOpId,
            RegId: "REG-001",
            NoUrut: noUrut,
            ClearanceStatus: (int)PreOpClearanceStatusEnum.PendingClearance,
            VerifikatorPpaId: "PPA-VER-01",
            DokterPjId: "PPA-DOK-01",
            CompletedAt: completedAt ?? new DateTime(3000, 1, 1),
            DokterOverrideId: dokterOverrideId,
            OverrideRecordedByUserId: "",
            AlasanOverride: "",
            StatusSignOffOverrideEmr: statusSignOffOverrideEmr,
            EmrClinicalReason: "",
            EmrSignOffAt: new DateTime(3000, 1, 1),
            AlasanNotCleared: "",
            CrtUser: "CRT-USR",
            CrtDate: new DateTime(2026, 11, 24, 8, 0, 0),
            UpdUser: "UPD-USR",
            UpdDate: new DateTime(2026, 11, 24, 8, 15, 0),
            VodUser: vodDate.HasValue ? "VOD-USR" : "",
            VodDate: vodDate ?? new DateTime(3000, 1, 1)
        );

    [Fact]
    public void InsertTest()
    {
        using var trans = TransHelper.NewScope();
        _sut.Insert(Faker());
    }

    [Fact]
    public void UpdateTest()
    {
        using var trans = TransHelper.NewScope();
        var dto = Faker();
        _sut.Insert(dto);

        var updated = dto with
        {
            ClearanceStatus = (int)PreOpClearanceStatusEnum.EmergencyOverridden,
            CompletedAt = new DateTime(2026, 11, 24, 9, 0, 0),
            DokterOverrideId = "DOK-OVR-01",
            OverrideRecordedByUserId = "USR-REC-01",
            AlasanOverride = "CITO emergency override",
            StatusSignOffOverrideEmr = (int)PreOpOverrideEmrSignOffStatusEnum.VerifiedByDoctor,
            EmrClinicalReason = "Verified by DPJP in EMR",
            EmrSignOffAt = new DateTime(2026, 11, 24, 10, 0, 0),
            UpdUser = "UPD-USR-2",
            UpdDate = new DateTime(2026, 11, 24, 9, 0, 0)
        };
        _sut.Update(updated);

        var actual = _sut.GetData(dto.ClearanceId);
        actual.Should().BeEquivalentTo(updated);
    }

    [Fact]
    public void GetDataTest()
    {
        using var trans = TransHelper.NewScope();
        var expected = Faker();
        _sut.Insert(expected);

        var actualById = _sut.GetData(expected.ClearanceId);
        var actualByKey = _sut.GetData(PreOpClearanceModel.Key(expected.ClearanceId));

        actualById.Should().BeEquivalentTo(expected);
        actualByKey.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public void GetLatestByScheduleOpIdTest()
    {
        using var trans = TransHelper.NewScope();
        var item1 = Faker("CLR-TEST-001", "SCH-TEST-LATEST", noUrut: 1);
        var item2 = Faker("CLR-TEST-002", "SCH-TEST-LATEST", noUrut: 2);
        var item3Voided = Faker("CLR-TEST-003", "SCH-TEST-LATEST", noUrut: 3, vodDate: new DateTime(2026, 11, 24, 10, 0, 0));

        _sut.Insert(item1);
        _sut.Insert(item2);
        _sut.Insert(item3Voided);

        var actual = _sut.GetLatestByScheduleOpId("SCH-TEST-LATEST");

        actual.Should().BeEquivalentTo(item2);
    }

    [Fact]
    public void GetLatestByOrderOpIdTest()
    {
        using var trans = TransHelper.NewScope();
        var item1 = Faker("CLR-TEST-001", "SCH-TEST-ORD", "ORD-TEST-LATEST", noUrut: 1);
        var item2 = Faker("CLR-TEST-002", "SCH-TEST-ORD", "ORD-TEST-LATEST", noUrut: 2);
        var item3Voided = Faker("CLR-TEST-003", "SCH-TEST-ORD", "ORD-TEST-LATEST", noUrut: 3, vodDate: new DateTime(2026, 11, 24, 10, 0, 0));

        _sut.Insert(item1);
        _sut.Insert(item2);
        _sut.Insert(item3Voided);

        var actual = _sut.GetLatestByOrderOpId("ORD-TEST-LATEST");

        actual.Should().BeEquivalentTo(item2);
    }

    [Fact]
    public void ListByScheduleOpIdTest()
    {
        using var trans = TransHelper.NewScope();
        var item1 = Faker("CLR-TEST-001", "SCH-TEST-LIST", noUrut: 1);
        var item2 = Faker("CLR-TEST-002", "SCH-TEST-LIST", noUrut: 2);
        var item3Voided = Faker("CLR-TEST-003", "SCH-TEST-LIST", noUrut: 3, vodDate: new DateTime(2026, 11, 24, 10, 0, 0));

        _sut.Insert(item2);
        _sut.Insert(item1);
        _sut.Insert(item3Voided);

        var actual = _sut.ListByScheduleOpId("SCH-TEST-LIST").ToList();

        actual.Should().BeEquivalentTo([item1, item2], options => options.WithStrictOrdering());
    }

    [Fact]
    public void ListPendingEmrSignOffTest()
    {
        using var trans = TransHelper.NewScope();
        var pending1 = Faker(
            "CLR-TEST-001", "SCH-TEST-EMR-1", "ORD-EMR-1", 1,
            dokterOverrideId: "DOK-01",
            statusSignOffOverrideEmr: (int)PreOpOverrideEmrSignOffStatusEnum.PendingEmrSignOff,
            completedAt: new DateTime(2026, 11, 24, 8, 0, 0));
        var pending2 = Faker(
            "CLR-TEST-002", "SCH-TEST-EMR-2", "ORD-EMR-2", 1,
            dokterOverrideId: "DOK-02",
            statusSignOffOverrideEmr: (int)PreOpOverrideEmrSignOffStatusEnum.PendingEmrSignOff,
            completedAt: new DateTime(2026, 11, 24, 9, 0, 0));
        var verified = Faker(
            "CLR-TEST-003", "SCH-TEST-EMR-3", "ORD-EMR-3", 1,
            dokterOverrideId: "DOK-01",
            statusSignOffOverrideEmr: (int)PreOpOverrideEmrSignOffStatusEnum.VerifiedByDoctor,
            completedAt: new DateTime(2026, 11, 24, 10, 0, 0));

        _sut.Insert(pending1);
        _sut.Insert(pending2);
        _sut.Insert(verified);

        var allPending = _sut.ListPendingEmrSignOff().ToList();
        var filteredPending = _sut.ListPendingEmrSignOff("DOK-01").ToList();

        allPending.Should().ContainEquivalentOf(pending2);
        allPending.Should().ContainEquivalentOf(pending1);
        allPending.Should().NotContain(x => x.ClearanceId == verified.ClearanceId);
        filteredPending.Should().ContainEquivalentOf(pending1);
        filteredPending.Should().NotContain(x => x.ClearanceId == pending2.ClearanceId);
    }

    [Fact]
    public void CountByScheduleOpIdTest()
    {
        using var trans = TransHelper.NewScope();
        _sut.Insert(Faker("CLR-TEST-001", "SCH-TEST-COUNT", noUrut: 1));
        _sut.Insert(Faker("CLR-TEST-002", "SCH-TEST-COUNT", noUrut: 2));
        _sut.Insert(Faker("CLR-TEST-003", "SCH-TEST-COUNT", noUrut: 3, vodDate: new DateTime(2026, 11, 24, 10, 0, 0)));

        var actual = _sut.CountByScheduleOpId("SCH-TEST-COUNT");

        actual.Should().Be(2);
    }
}
