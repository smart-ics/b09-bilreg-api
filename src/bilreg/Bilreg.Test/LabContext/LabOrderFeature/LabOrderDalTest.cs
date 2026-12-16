using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Infrastructure.LabContext.LabOrderFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using FluentAssertions;
using Nuna.Lib.TransactionHelper;

namespace Bilreg.Test.LabContext.LabOrderFeature;

public class LabOrderDalTest
{
    private readonly LabOrderDal _sut = new(ConnStringHelper.GetTestEnv());
    private readonly LabOrderItemDal _itemDal = new(ConnStringHelper.GetTestEnv());

    private static LabOrderDto FakerHeader(string orderId = "LBO000000001")
        => new(
            OrderId: orderId,
            EmrOrderId: "EMR-001",
            OrderNo: "LAB00000001",
            OrderSource: 1,
            LabOrderStatus: 1,
            LastBillingReleaseStatus: 0,
            OwareStatus: 0,
            RegId: "REG001",
            PatientId: "MR0001",
            PatientName: "Pasien Tes",
            BirthDate: new DateTime(1990, 1, 15),
            Gender: "L",
            AgeAtOrder: 36,
            ExecutionRegId: "",
            DeferredReason: "",
            DeferredUntil: new DateTime(3000, 1, 1),
            BillingTindakanId: "",
            BillingLastError: "",
            CollectedDate: new DateTime(3000, 1, 1),
            CollectedUserId: "",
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
            CrtDate: new DateTime(2026, 5, 18, 10, 0, 0),
            UpdUser: "",
            UpdDate: new DateTime(3000, 1, 1),
            VodUser: "",
            VodDate: new DateTime(3000, 1, 1));

    private static LabOrderItemDto FakerItem(string orderId = "LBO000000001")
        => new(
            orderId,
            1,
            "LTD0001",
            "HB",
            "Hemoglobin",
            "TR1",
            "T-HB",
            "Tarif HB",
            1,
            "Blood",
            1);

    private static ILabOrderKey FakerKey(string orderId = "LBO000000001")
        => LabOrderModel.Key(orderId);

    [Fact]
    public void InsertAndGetData_RoundTripsBillingReleaseTraceAndReleaseColumns()
    {
        using var trans = TransHelper.NewScope();
        var checkAt = new DateTime(2026, 5, 18, 11, 0, 0);
        var releasedAt = new DateTime(2026, 5, 18, 15, 0, 0);
        var dto = FakerHeader("LBO000000088") with
        {
            LabOrderStatus = (int)LabOrderStatusEnum.Verified,
            LastBillingReleaseStatus = (int)BillingReleaseValidationStatusEnum.Clear,
            LastBillingReleaseCheckAt = checkAt,
            LastBillingReleaseCheckUserId = "CHK9",
            LastBillingReleaseMessage = "",
            ReleasedDate = releasedAt,
            ReleasedUserId = "REL9",
            ReleaseNote = "Ok"
        };
        _sut.Insert(dto);
        var actual = _sut.GetData(LabOrderModel.Key("LBO000000088"));
        actual.LastBillingReleaseStatus.Should().Be((int)BillingReleaseValidationStatusEnum.Clear);
        actual.LastBillingReleaseCheckAt.Should().Be(checkAt);
        actual.LastBillingReleaseCheckUserId.Should().Be("CHK9");
        actual.ReleasedDate.Should().Be(releasedAt);
        actual.ReleasedUserId.Should().Be("REL9");
        actual.ReleaseNote.Should().Be("Ok");
    }

    [Fact]
    public void InsertAndGetData_RoundTripsCancelTerminateColumns()
    {
        using var trans = TransHelper.NewScope();
        var cancelledAt = new DateTime(2026, 5, 18, 9, 0, 0);
        var terminatedAt = new DateTime(2026, 5, 18, 16, 0, 0);
        var dto = FakerHeader("LBO000000089") with
        {
            LabOrderStatus = (int)LabOrderStatusEnum.Cancelled,
            CancelledReason = "Batal admisi",
            CancelledDate = cancelledAt,
            CancelledUserId = "ADM9",
            TerminationReason = "",
            TerminationDate = new DateTime(3000, 1, 1),
            TerminationUserId = ""
        };
        _sut.Insert(dto);
        var actual = _sut.GetData(LabOrderModel.Key("LBO000000089"));
        actual.LabOrderStatus.Should().Be((int)LabOrderStatusEnum.Cancelled);
        actual.CancelledReason.Should().Be("Batal admisi");
        actual.CancelledDate.Should().Be(cancelledAt);
        actual.CancelledUserId.Should().Be("ADM9");

        var dtoTerm = FakerHeader("LBO000000090") with
        {
            LabOrderStatus = (int)LabOrderStatusEnum.Terminated,
            CancelledReason = "",
            CancelledDate = new DateTime(3000, 1, 1),
            CancelledUserId = "",
            TerminationReason = "Analyzer error",
            TerminationDate = terminatedAt,
            TerminationUserId = "LAB9"
        };
        _sut.Insert(dtoTerm);
        var actualTerm = _sut.GetData(LabOrderModel.Key("LBO000000090"));
        actualTerm.TerminationReason.Should().Be("Analyzer error");
        actualTerm.TerminationDate.Should().Be(terminatedAt);
        actualTerm.TerminationUserId.Should().Be("LAB9");
    }

    [Fact]
    public void InsertAndGetData_RoundTripsHeader()
    {
        using var trans = TransHelper.NewScope();
        var dto = FakerHeader();
        _sut.Insert(dto);
        var actual = _sut.GetData(FakerKey());
        actual.Should().BeEquivalentTo(dto);
    }

    [Fact]
    public void InsertAndGetData_RoundTripsDeferredFields()
    {
        using var trans = TransHelper.NewScope();
        var until = new DateTime(2026, 5, 20, 8, 0, 0);
        var dto = FakerHeader("LBO000000099") with
        {
            LabOrderStatus = 2,
            DeferredReason = "Puasa 12 jam",
            DeferredUntil = until
        };
        _sut.Insert(dto);
        var actual = _sut.GetData(LabOrderModel.Key("LBO000000099"));
        actual.DeferredReason.Should().Be("Puasa 12 jam");
        actual.DeferredUntil.Should().Be(until);
    }

    [Fact]
    public void Update_PersistsChanges()
    {
        using var trans = TransHelper.NewScope();
        var dto = FakerHeader();
        _sut.Insert(dto);
        var updated = dto with { PatientName = "Updated Name", UpdUser = "U2", UpdDate = DateTime.Now };
        _sut.Update(updated);
        var actual = _sut.GetData(FakerKey());
        actual.PatientName.Should().Be("Updated Name");
        actual.UpdUser.Should().Be("U2");
    }

    [Fact]
    public void ItemDal_InsertAndListData_RoundTrips()
    {
        using var trans = TransHelper.NewScope();
        _sut.Insert(FakerHeader());
        _itemDal.Insert([FakerItem()]);
        var items = _itemDal.ListData(FakerKey()).ToList();
        items.Should().HaveCount(1);
        items[0].LabTestName.Should().Be("Hemoglobin");
    }

    [Fact]
    public void InsertAndGetData_RoundTripsServiceType()
    {
        using var trans = TransHelper.NewScope();
        var dto = FakerHeader("LBO000000095") with
        {
            ServiceType = (int)LaboratoryServiceType.AnatomicalPathology
        };
        _sut.Insert(dto);
        var actual = _sut.GetData(LabOrderModel.Key("LBO000000095"));
        actual.ServiceType.Should().Be((int)LaboratoryServiceType.AnatomicalPathology);
    }

    [Fact]
    public void ItemDal_InsertAndListData_RoundTripsClassificationSnapshot()
    {
        using var trans = TransHelper.NewScope();
        const string orderId = "LBO000000096";
        _sut.Insert(FakerHeader(orderId) with
        {
            ServiceType = (int)LaboratoryServiceType.Microbiology
        });

        var item = new LabOrderItemDto(
            OrderId: orderId,
            ItemNo: 1,
            TestDefinitionId: "LTD0002",
            LabTestCode: "MIC-01",
            LabTestName: "Kultur Urin",
            TarifId: "TR-MIC",
            TarifCode: "T-MIC",
            TarifName: "Tarif Kultur Urin",
            TubeType: 0,
            SpecimenType: "Urin",
            RequiredTubeCount: 0,
            Urgency: 1,
            ServiceType: (int)LaboratoryServiceType.Microbiology,
            DisciplineId: "DISC-MIK",
            DisciplineName: "Mikrobiologi Klinik",
            TestGroupId: "GRP-KULTUR",
            TestGroupName: "Kultur dan Sensitivitas");

        _itemDal.Insert([item]);
        var items = _itemDal.ListData(LabOrderModel.Key(orderId)).ToList();
        items.Should().HaveCount(1);
        items[0].ServiceType.Should().Be((int)LaboratoryServiceType.Microbiology);
        items[0].DisciplineId.Should().Be("DISC-MIK");
        items[0].DisciplineName.Should().Be("Mikrobiologi Klinik");
        items[0].TestGroupId.Should().Be("GRP-KULTUR");
        items[0].TestGroupName.Should().Be("Kultur dan Sensitivitas");
    }

    [Fact]
    public void ItemDal_InsertAndListData_RoundTripsTerminologySnapshot()
    {
        using var trans = TransHelper.NewScope();
        const string orderId = "LBO000000097";
        _sut.Insert(FakerHeader(orderId));

        var item = FakerItem(orderId) with
        {
            SpecimenId = "SPM-WB",
            SnomedSpecimenCode = "119297000"
        };

        _itemDal.Insert([item]);
        var items = _itemDal.ListData(LabOrderModel.Key(orderId)).ToList();
        items.Should().HaveCount(1);
        items[0].SpecimenId.Should().Be("SPM-WB");
        items[0].SnomedSpecimenCode.Should().Be("119297000");

        var compDal = new LabOrderItemComponentDal(Microsoft.Extensions.Options.Options.Create(new Bilreg.Infrastructure.Shared.Helpers.DatabaseOptions { ServerName = "dev.smart-ics.com", DbName = "HOSPITAL_PKL" }));
        var comp = new LabOrderItemComponentDto(
            orderId, 1, 1, "MLC0001", "HB", "Hemoglobin", 1, "g/dL", "12-16", 1, true, "718-7", "Quantitative");
        compDal.Insert([comp]);
        var comps = compDal.ListData(LabOrderModel.Key(orderId)).ToList();
        comps.Should().HaveCount(1);
        comps[0].LoincCode.Should().Be("718-7");
        comps[0].LoincScale.Should().Be("Quantitative");
    }

    [Fact]
    public void Delete_RemovesHeader()
    {
        using var trans = TransHelper.NewScope();
        _sut.Insert(FakerHeader());
        _sut.Delete(FakerKey());
        var actual = _sut.GetData(FakerKey());
        actual.Should().BeNull();
    }

    [Fact]
    public void ListActiveTestsByPatientWithinHours_ReturnsOrdersWithinCutoff_AndExcludesOlderOrders()
    {
        using var trans = TransHelper.NewScope();
        var asOf = new DateTime(2026, 5, 18, 12, 0, 0);
        var patientId = "MR-TEST-DUP-01";

        // Order 1: within 24 hours (2 hours before asOf) -> should be included
        var order1Id = "LBO000000091";
        var order1 = FakerHeader(order1Id) with
        {
            PatientId = patientId,
            CrtDate = asOf.AddHours(-2),
            LabOrderStatus = (int)LabOrderStatusEnum.Ordered
        };
        _sut.Insert(order1);
        _itemDal.Insert([FakerItem(order1Id)]);

        // Order 2: older than 24 hours (25 hours before asOf) -> should be excluded
        var order2Id = "LBO000000092";
        var order2 = FakerHeader(order2Id) with
        {
            PatientId = patientId,
            CrtDate = asOf.AddHours(-25),
            LabOrderStatus = (int)LabOrderStatusEnum.Ordered
        };
        _sut.Insert(order2);
        _itemDal.Insert([FakerItem(order2Id)]);

        // Act
        var activeTests = _sut.ListActiveTestsByPatientWithinHours(patientId, 24, asOf).ToList();

        // Assert
        activeTests.Should().ContainSingle();
        activeTests[0].OrderId.Should().Be(order1Id);
        activeTests[0].LabTestName.Should().Be("Hemoglobin");
    }
[Fact]
    public void GetByEmrOrderId_WhenNotExists_ReturnsNullWithoutThrowing()
    {
        var actual = _sut.GetByEmrOrderId($"NON_EXISTENT_{Guid.NewGuid():N}");
        actual.Should().BeNull();
    }

    [Fact]
    public void GetByEmrOrderId_WhenExists_ReturnsMatchingOrder()
    {
        using var trans = TransHelper.NewScope();
        var emrOrderId = $"EMR-ORD-{Guid.NewGuid():N}";
        const string orderId = "LBO000000097";
        var dto = FakerHeader(orderId) with { EmrOrderId = emrOrderId };
        _sut.Insert(dto);

        var actual = _sut.GetByEmrOrderId(emrOrderId);
        actual.Should().NotBeNull();
        actual!.OrderId.Should().Be(orderId);
        actual.EmrOrderId.Should().Be(emrOrderId);
    }
}
