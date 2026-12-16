using System.Text.Json;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.LabContext.LabOrderFeature;

public class LabOrderEmrLabelPayloadBuilderTest
{
    private readonly LabOrderEmrLabelPayloadBuilder _sut = new();

    private static LabOrderModel CreateSampleOrder(
        string orderId = "LBO0000001",
        string patientRegId = "RG00000001",
        string executionRegId = "",
        LabOrderItemModel? item = null)
    {
        var orderItem = item ?? CreateSampleItem();
        var patient = new PatientSnapshotType(
            RegId: patientRegId,
            PatientId: "PS000001",
            PatientName: "Budi Santoso",
            BirthDate: new DateTime(1990, 5, 10),
            Gender: "L",
            AgeAtOrder: 36);

        return LabOrderModel.Load(
            orderId: orderId,
            emrOrderId: "EMR0001",
            orderNo: "LAB-2026-0001",
            orderSource: LabOrderSourceEnum.Emr,
            labOrderStatus: LabOrderStatusEnum.Charged,
            lastBillingReleaseStatus: BillingReleaseValidationStatusEnum.NotChecked,
            owareStatus: OwareStatusEnum.Pending,
            patient: patient,
            executionRegId: executionRegId,
            deferredInfo: DeferredInfoType.Default,
            billingTindakanId: "LBO0000001-01",
            billingLastError: "",
            collectionInfo: CollectionInfoType.Default,
            lastBillingReleaseCheckAt: LabOrderModel.EmptyDate,
            lastBillingReleaseCheckUserId: "",
            lastBillingReleaseMessage: "",
            releasedDate: LabOrderModel.EmptyDate,
            releasedUserId: "",
            releaseNote: "",
            cancelledReason: "",
            cancelledDate: LabOrderModel.EmptyDate,
            cancelledUserId: "",
            terminationReason: "",
            terminationDate: LabOrderModel.EmptyDate,
            terminationUserId: "",
            auditTrail: AuditTrailType.Create("USER-01", new DateTime(2026, 12, 3, 10, 0, 0)),
            items: [orderItem],
            itemComponents: []);
    }

    private static LabOrderItemModel CreateSampleItem(
        int itemNo = 1,
        string labTestName = "Darah Rutin",
        string tarifId = "TRF0010",
        string tarifName = "Pemeriksaan Darah Rutin")
        => new(
            ItemNo: itemNo,
            TestDefinitionId: "TD001",
            LabTestCode: "DL",
            LabTestName: labTestName,
            TarifId: tarifId,
            TarifCode: "LAB-DL",
            TarifName: tarifName,
            TubeType: VacutainerTypeEnum.Edta,
            SpecimenType: "Whole Blood",
            RequiredTubeCount: 1);

    [Theory]
    [InlineData("LBO0000001", 1, "LBO0000001-01")]
    [InlineData("LBO0000001", 9, "LBO0000001-09")]
    [InlineData("LBO0000001", 12, "LBO0000001-12")]
    public void BuildReffId_FormatsOrderIdAndTwoDigitItemNo(string orderId, int itemNo, string expected)
    {
        var result = _sut.BuildReffId(orderId, itemNo);

        result.Should().Be(expected);
    }

    [Fact]
    public void Build_MapsLabOrderAndItemToEmrLabelGenPayload()
    {
        var item = CreateSampleItem(itemNo: 2, labTestName: "Glukosa Puasa", tarifId: "TRF0025", tarifName: "Gula Darah Puasa");
        var order = CreateSampleOrder(orderId: "LBO0000123", patientRegId: "RG00000099", executionRegId: "", item: item);
        var occurredAt = new DateTime(2026, 12, 3, 14, 25, 30);

        var result = _sut.Build(order, item, "4LB01", "Laboratorium", "USER-01", occurredAt);

        result.RegId.Should().Be("RG00000099");
        result.ReffId.Should().Be("LBO0000123-02");
        result.LabelTypeId.Should().Be("09");
        result.TglJam.Should().Be("2026-12-03 14:25:30");
        result.Keterangan.Should().Be("Gula Darah Puasa");
        result.UserrId.Should().Be("USER-01");
        result.Content.ContentType.Should().Be("json");

        var value = result.Content.Value.Should().BeOfType<TindakanEmrLabelValuePayload>().Subject;
        value.TindakanId.Should().Be("LBO0000123-02");
        value.TarifId.Should().Be("TRF0025");
        value.TarifName.Should().Be("Gula Darah Puasa");
        value.LayananId.Should().Be("4LB01");
        value.LayananName.Should().Be("Laboratorium");
        value.Qty.Should().Be(1);
        value.ListPpa.Should().BeEmpty();
    }

    [Fact]
    public void Build_WhenExecutionRegIdIsPresent_PrefersExecutionRegIdOverPatientRegId()
    {
        var item = CreateSampleItem();
        var order = CreateSampleOrder(patientRegId: "RG00000001", executionRegId: "RG00000055", item: item);

        var result = _sut.Build(order, item, "4LB01", "Laboratorium", "USER-01", new DateTime(2026, 12, 3, 9, 15, 0));

        result.RegId.Should().Be("RG00000055");
    }

    [Fact]
    public void Build_WhenExecutionRegIdIsWhitespace_FallsBackToPatientRegId()
    {
        var item = CreateSampleItem();
        var order = CreateSampleOrder(patientRegId: "RG00000001", executionRegId: "   ", item: item);

        var result = _sut.Build(order, item, "4LB01", "Laboratorium", "USER-01", new DateTime(2026, 12, 3, 9, 15, 0));

        result.RegId.Should().Be("RG00000001");
    }

    [Fact]
    public void Build_WhenTarifNameIsBlank_FallsBackToLabTestName()
    {
        var item = CreateSampleItem(labTestName: "Hematologi Lengkap", tarifName: "   ");
        var order = CreateSampleOrder(item: item);

        var result = _sut.Build(order, item, "4LB01", "Laboratorium", "USER-01", new DateTime(2026, 12, 3, 9, 15, 0));

        result.Keterangan.Should().Be("Hematologi Lengkap");
        var value = result.Content.Value.Should().BeOfType<TindakanEmrLabelValuePayload>().Subject;
        value.TarifName.Should().Be("Hematologi Lengkap");
    }

    [Fact]
    public void Build_WhenUserIdOrTarifIdIsNull_NormalizesToEmptyString()
    {
        var item = CreateSampleItem(tarifId: null!, tarifName: "Darah Rutin");
        var order = CreateSampleOrder(item: item);

        var result = _sut.Build(order, item, "4LB01", "Laboratorium", null!, new DateTime(2026, 12, 3, 9, 15, 0));

        result.UserrId.Should().BeEmpty();
        var value = result.Content.Value.Should().BeOfType<TindakanEmrLabelValuePayload>().Subject;
        value.TarifId.Should().BeEmpty();
    }

    [Fact]
    public void BuildJson_SerializesExpectedCamelCaseStructureIdenticalToTindakanPayload()
    {
        var item = CreateSampleItem(itemNo: 3, labTestName: "Urinalisis", tarifId: "TRF0030", tarifName: "Pemeriksaan Urine Lengkap");
        var order = CreateSampleOrder(orderId: "LBO0000456", patientRegId: "RG00000077", executionRegId: "RG00000088", item: item);
        var occurredAt = new DateTime(2026, 12, 3, 8, 5, 9);

        var json = _sut.BuildJson(order, item, "4LB01", "Laboratorium", "USER-02", occurredAt);

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        root.GetProperty("regId").GetString().Should().Be("RG00000088");
        root.GetProperty("reffId").GetString().Should().Be("LBO0000456-03");
        root.GetProperty("labelTypeId").GetString().Should().Be("09");
        root.GetProperty("tglJam").GetString().Should().Be("2026-12-03 08:05:09");
        root.GetProperty("keterangan").GetString().Should().Be("Pemeriksaan Urine Lengkap");
        root.GetProperty("userrId").GetString().Should().Be("USER-02");

        var content = root.GetProperty("content");
        content.GetProperty("contentType").GetString().Should().Be("json");

        var val = content.GetProperty("value");
        val.GetProperty("tindakanId").GetString().Should().Be("LBO0000456-03");
        val.GetProperty("tarifId").GetString().Should().Be("TRF0030");
        val.GetProperty("tarifName").GetString().Should().Be("Pemeriksaan Urine Lengkap");
        val.GetProperty("layananId").GetString().Should().Be("4LB01");
        val.GetProperty("layananName").GetString().Should().Be("Laboratorium");
        val.GetProperty("qty").GetInt32().Should().Be(1);

        var listPpa = val.GetProperty("listPpa");
        listPpa.ValueKind.Should().Be(JsonValueKind.Array);
        listPpa.GetArrayLength().Should().Be(0);
    }

    [Fact]
    public void Build_WhenOrderIsNull_ThrowsArgumentNullException()
    {
        var item = CreateSampleItem();

        var act = () => _sut.Build(null!, item, "4LB01", "Laboratorium", "USER-01", DateTime.Now);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Build_WhenItemIsNull_ThrowsArgumentNullException()
    {
        var order = CreateSampleOrder();

        var act = () => _sut.Build(order, null!, "4LB01", "Laboratorium", "USER-01", DateTime.Now);

        act.Should().Throw<ArgumentNullException>();
    }
}
