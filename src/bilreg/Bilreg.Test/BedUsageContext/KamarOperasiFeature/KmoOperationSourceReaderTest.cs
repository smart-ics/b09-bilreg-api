using Bilreg.Infrastructure.BedUsageContext.KamarOperasiFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using FluentAssertions;
using Nuna.Lib.TransactionHelper;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature;

public class KmoOperationSourceReaderTest
{
    private readonly KmoOperationSourceReader _sut = new(ConnStringHelper.GetTestEnv());
    private readonly OpCaseDal _opCaseDal = new(ConnStringHelper.GetTestEnv());

    private static OpCaseDto CreateOpCase(
        string orderOpId,
        DateTime orderDate,
        DateTime scheduledDate,
        int orderOpState = 1,
        string statusMaterialUsage = "NO_MATERIAL")
        => new(
            OrderOpId: orderOpId,
            OrderDate: orderDate,
            NamaOperasi: "Appendectomy Test",
            PasienId: "MR-TEST-01",
            RegId: "RG-TEST-01",
            UrgencyLevel: 0,
            ScheduleOpId: "-",
            ScheduledDate: scheduledDate,
            DischargeOpId: "-",
            DischargedDate: new DateTime(3000, 1, 1),
            StartedDate: new DateTime(3000, 1, 1),
            FinishedDate: new DateTime(3000, 1, 1),
            OrderOpState: orderOpState,
            PasienName: "",
            TglLahir: "2000-01-01",
            Gender: "",
            StatusMaterialUsage: statusMaterialUsage,
            StatusBilling: "PENDING",
            StatusEmr: "NOT_STARTED",
            WhoChecklistJson: "",
            ActualTeamJson: "",
            RoomInDate: new DateTime(3000, 1, 1),
            RoomOutDate: new DateTime(3000, 1, 1),
            EarlyExitReason: "",
            EmrReferenceId: "");

    [Fact]
    public void ListCockpitSourceCases_WithBusinessDate_ShouldExecuteAndReturnMatchingCase()
    {
        using var trans = TransHelper.NewScope();
        var businessDate = new DateOnly(2099, 12, 14);
        var orderOpId = "KMO-SRC-TEST-01";
        _opCaseDal.Insert(CreateOpCase(
            orderOpId,
            orderDate: new DateTime(2099, 12, 14, 9, 30, 0),
            scheduledDate: new DateTime(2099, 12, 14, 11, 0, 0)));

        var actual = _sut.ListCockpitSourceCases(businessDate, includeOvernight: true, includePendingMaterial: true);

        actual.Should().ContainSingle(x => x.OrderOpId == orderOpId);
    }

    [Fact]
    public void ListCockpitSourceCases_WithPendingMaterialFlag_ShouldRespectIncludePendingMaterial()
    {
        using var trans = TransHelper.NewScope();
        var businessDate = new DateOnly(2099, 12, 14);
        var orderOpId = "KMO-SRC-TEST-02";
        _opCaseDal.Insert(CreateOpCase(
            orderOpId,
            orderDate: new DateTime(2099, 12, 10, 8, 0, 0),
            scheduledDate: new DateTime(2099, 12, 10, 10, 0, 0),
            orderOpState: 5,
            statusMaterialUsage: "PENDING_MATERIAL_FINALIZATION"));

        var withoutPending = _sut.ListCockpitSourceCases(businessDate, includeOvernight: false, includePendingMaterial: false);
        var withPending = _sut.ListCockpitSourceCases(businessDate, includeOvernight: false, includePendingMaterial: true);

        withoutPending.Should().NotContain(x => x.OrderOpId == orderOpId);
        withPending.Should().ContainSingle(x => x.OrderOpId == orderOpId);
    }
}
