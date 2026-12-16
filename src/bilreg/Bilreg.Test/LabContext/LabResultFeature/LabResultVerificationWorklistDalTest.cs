using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Infrastructure.LabContext.LabOrderFeature;
using Bilreg.Infrastructure.LabContext.LabResultFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using FluentAssertions;
using Nuna.Lib.TransactionHelper;

namespace Bilreg.Test.LabContext.LabResultFeature;

public class LabResultVerificationWorklistDalTest
{
    private readonly LabOrderDal _orderDal = new(ConnStringHelper.GetTestEnv());
    private readonly LabResultDocumentDal _resultDocDal = new(ConnStringHelper.GetTestEnv());
    private readonly LabResultItemDal _resultItemDal = new(ConnStringHelper.GetTestEnv());
    private readonly LabResultVerificationWorklistDal _sut = new(ConnStringHelper.GetTestEnv());

    private static LabOrderDto FakerOrder(string orderId, string patientName)
        => new(
            OrderId: orderId,
            EmrOrderId: "",
            OrderNo: "LAB" + orderId,
            OrderSource: 1,
            LabOrderStatus: (int)LabOrderStatusEnum.Recorded,
            LastBillingReleaseStatus: 0,
            OwareStatus: 0,
            RegId: "REG001",
            PatientId: "MR0001",
            PatientName: patientName,
            BirthDate: new DateTime(1990, 1, 15),
            Gender: "L",
            AgeAtOrder: 36,
            ExecutionRegId: "",
            DeferredReason: "",
            DeferredUntil: new DateTime(3000, 1, 1),
            BillingTindakanId: "",
            BillingLastError: "",
            CollectedDate: new DateTime(2026, 5, 18, 9, 0, 0),
            CollectedUserId: "ANALIS1",
            CollectionNote: "",
            LastBillingReleaseCheckAt: new DateTime(3000, 1, 1),
            LastBillingReleaseCheckUserId: "",
            LastBillingReleaseMessage: "",
            ReleasedDate: new DateTime(3000, 1, 1),
            ReleasedUserId: "",
            ReleaseNote: "",
            CancelledReason: "",
            CancelledDate: new DateTime(3000, 1, 1),
            CancelledUserId: "",
            TerminationReason: "",
            TerminationDate: new DateTime(3000, 1, 1),
            TerminationUserId: "",
            CrtUser: "U1",
            CrtDate: new DateTime(2026, 5, 18, 8, 0, 0),
            UpdUser: "",
            UpdDate: new DateTime(3000, 1, 1),
            VodUser: "",
            VodDate: new DateTime(3000, 1, 1),
            Urgency: 0);

    private static LabResultDocumentDto FakerDoc(string docId, string orderId)
    {
        var sentinel = new DateTime(3000, 1, 1);
        return new LabResultDocumentDto(
            ResultDocumentId: docId,
            OrderId: orderId,
            VersionNo: 1,
            IsCurrentVersion: true,
            ResultSource: (int)LabResultSourceEnum.Manual,
            ResultStatus: (int)LabResultStatusEnum.Recorded,
            RecordedDate: new DateTime(2026, 5, 18, 10, 0, 0),
            RecordedUserId: "ANALIS1",
            VerifiedDate: sentinel,
            VerifiedUserId: "",
            AmendmentReason: "",
            AmendedDate: sentinel,
            AmendedUserId: "",
            PreviousVersionId: "",
            ExpertiseNote: "",
            CriticalNote: "",
            CrtUser: "ANALIS1",
            CrtDate: new DateTime(2026, 5, 18, 10, 0, 0),
            UpdUser: "",
            UpdDate: sentinel,
            VodUser: "",
            VodDate: sentinel);
    }

    [Fact]
    public void List_ExcludesRecordedOrdersWithPendingMandatoryItems_IncludesCompleteMandatoryOrders()
    {
        using var trans = TransHelper.NewScope();
        const string pendingOrderId = "LBO_VER_01";
        const string readyOrderId = "LBO_VER_02";

        _orderDal.Insert(FakerOrder(pendingOrderId, "VerifyFilter PendingMandatory"));
        _resultDocDal.Insert(FakerDoc("LRD_VER_01", pendingOrderId));
        _resultItemDal.Insert([
            new LabResultItemDto("LRD_VER_01", 1, "C01", "T01", "DL", "HB", "Hemoglobin", 1, 1, 13.5m, "", "", "", "g/dL", "12-16", true, 1, true),
            new LabResultItemDto("LRD_VER_01", 2, "C02", "T01", "DL", "LEU", "Leukosit", 2, 1, 0m, "", "", "", "/uL", "4000-10000", true, 1, false)
        ]);

        _orderDal.Insert(FakerOrder(readyOrderId, "VerifyFilter ReadyOptionalPending"));
        _resultDocDal.Insert(FakerDoc("LRD_VER_02", readyOrderId));
        _resultItemDal.Insert([
            new LabResultItemDto("LRD_VER_02", 1, "C01", "T01", "DL", "HB", "Hemoglobin", 1, 1, 13.5m, "", "", "", "g/dL", "12-16", true, 1, true),
            new LabResultItemDto("LRD_VER_02", 2, "C03", "T01", "DL", "TROM", "Trombosit", 2, 1, 0m, "", "", "", "/uL", "150000-400000", false, 1, false)
        ]);

        var filter = new LabResultVerificationWorklistFilter(
            SearchTerm: "VerifyFilter",
            Date1: null,
            Date2: null);

        var result = _sut.List(filter).ToList();

        result.Should().NotContain(x => x.OrderId == pendingOrderId);
        result.Should().ContainSingle(x => x.OrderId == readyOrderId);
    }
}
