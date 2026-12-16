using Bilreg.Application.AdmisiContext.JaminanFeature.JaminanAgg;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.ChargeContext.TarifFeature;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.LabContext.LabExternalFeature;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Application.LabContext.LabOrderFeature.Integration;
using Bilreg.Application.PaymentContext.TataRekeningFeature;
using Bilreg.Application.PaymentContext.TrsBillingFeature;
using Bilreg.Domain.AdmisiContext.JaminanFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.AdmisiContext.RujukanFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.LabContext.LabExternalFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.PaymentContext.TataRekeningFeature;
using Bilreg.Domain.PaymentContext.TrsBillFeature;
using Bilreg.Domain.PaymentContext.TrsBillingFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Infrastructure.LabContext.Integration;
using Bilreg.Test.PaymentContext.TataRekeningFeature;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.LabContext.LabOrderFeature;

public class LabBillingIntegrationTest
{
    private readonly Mock<IRegRepo> _regRepo = new();
    private readonly Mock<IJaminanRepo> _jaminanRepo = new();
    private readonly Mock<ITarifRepo> _tarifRepo = new();
    private readonly Mock<INilaiTarifRepo> _nilaiTarifRepo = new();
    private readonly Mock<IKomponenRepo> _komponenRepo = new();
    private readonly Mock<ILabExternalRepo> _labExternalRepo = new();
    private readonly Mock<IAddBillAppService> _addBillAppService = new();
    private readonly Mock<ITataRekeningRepo> _tataRekeningRepo = new();
    private readonly Mock<ILayananRepo> _layananRepo = new();
    private readonly IOptions<LabOptions> _labOptions = Options.Create(new LabOptions { LayananLabId = "4LB01" });

    private LabBillingIntegration CreateSut() => new(
        _regRepo.Object,
        _jaminanRepo.Object,
        _tarifRepo.Object,
        _nilaiTarifRepo.Object,
        _komponenRepo.Object,
        _labExternalRepo.Object,
        _addBillAppService.Object,
        _tataRekeningRepo.Object,
        _layananRepo.Object,
        _labOptions);

    private static RegModel SampleReg(string regId = "REG001") =>
        new(
            regId,
            new DateOnly(2026, 1, 1),
            AuditInfoType.Default,
            AuditInfoType.Default,
            AuditInfoType.Default,
            AuditInfoType.Default,
            JenisRegEnum.RegJalan,
            PasienModel.Default.ToReff(),
            new TipeJaminanReff("00000", "Umum"),
            PolisModel.Default.ToReff(),
            new KelasReff("III", "Kelas III"),
            CaraMasukDkType.Default,
            RujukanType.Default.ToReff(),
            PpaType.Default.ToReff(),
            LayananType.Default.ToReff(),
            KarcisType.Default.ToReff(),
            new RegEligibilityType("-", "-", "-"),
            []);

    private static LabExternalModel SampleLabExternal(string regExternalId = "LX26A14B8C") =>
        LabExternalModel.Create(
            regExternalId,
            "EX-202610-00001",
            new LabExternalDemographicsType("Pasien Luar", "3201010101010001", new DateTime(1995, 5, 20), "P", "08123456789", "Alamat"),
            new LabExternalReferralInfoType(LabReferralTypeEnum.Aps, "", "", ""),
            regExternalId,
            new AuditInfoType("U1", DateTime.Now));

    [Fact]
    public void CreateTindakan_ReturnsFakeTindakanId()
    {
        var sut = CreateSut();

        var tindakanId = sut.CreateTindakan(new LabBillingChargeRequest(
            "LBO000000001",
            "U1",
            [new LabBillingTarifLine("TR1", "T-HB", "Tarif HB")]));

        tindakanId.Should().StartWith("TDK-FAKE-");
    }

    [Fact]
    public void ChargeOrder_AdmissionPatient_ChargesItemsAndReturnsRefId()
    {
        var sut = CreateSut();
        var order = LabOrderTestSupport.CreateEmrOrder();

        _regRepo.Setup(r => r.LoadEntity(It.IsAny<IRegKey>()))
            .Returns(MayBe.From(SampleReg(order.Patient.RegId)));
        _jaminanRepo.Setup(r => r.LoadEntity(It.IsAny<IJaminanKey>()))
            .Returns(MayBe.From(JaminanType.Umum));
        _tarifRepo.Setup(r => r.LoadEntity(It.IsAny<ITarifKey>()))
            .Returns(MayBe.From(TarifType.Default));
        _nilaiTarifRepo.Setup(r => r.LoadEntity(It.IsAny<INilaiTarifCompositKey>()))
            .Returns(MayBe.From(NilaiTarifType.Default));
        _komponenRepo.Setup(r => r.ListData(It.IsAny<IEnumerable<IKomponenKey>>()))
            .Returns([]);

        var billingId = sut.ChargeOrder(order, "U1", DateTime.Now);

        var expectedId = order.OrderId.Length > 12 ? order.OrderId[..12] : order.OrderId;
        billingId.Should().Be(expectedId);

        _addBillAppService.Verify(a => a.FromLabOrderItem(
            order,
            It.IsAny<LabOrderItemModel>(),
            It.IsAny<RegModel>(),
            It.IsAny<JaminanType>(),
            It.IsAny<TarifType>(),
            It.IsAny<NilaiTarifType>(),
            It.IsAny<IEnumerable<KomponenType>>(),
            It.Is<LayananReff>(l => l.LayananId == "4LB01"),
            It.IsAny<DateTime>()), Times.Exactly(order.Items.Count));
    }

    [Fact]
    public void ChargeOrder_AdmissionPatient_WithExecutionRegId_ChargesAgainstExecutionRegistration()
    {
        var sut = CreateSut();
        var order = LabOrderTestSupport.CreateEmrOrder();
        order.Defer("Reagen habis", DateTime.Now.AddDays(1), "U1", DateTime.Now.AddHours(-1));
        order.ActivateFromDeferred("REG-EXEC-001", "U1", DateTime.Now);

        _regRepo.Setup(r => r.LoadEntity(It.Is<IRegKey>(k => k.RegId == "REG-EXEC-001")))
            .Returns(MayBe.From(SampleReg("REG-EXEC-001")));
        _jaminanRepo.Setup(r => r.LoadEntity(It.IsAny<IJaminanKey>()))
            .Returns(MayBe.From(JaminanType.Umum));
        _tarifRepo.Setup(r => r.LoadEntity(It.IsAny<ITarifKey>()))
            .Returns(MayBe.From(TarifType.Default));
        _nilaiTarifRepo.Setup(r => r.LoadEntity(It.IsAny<INilaiTarifCompositKey>()))
            .Returns(MayBe.From(NilaiTarifType.Default));
        _komponenRepo.Setup(r => r.ListData(It.IsAny<IEnumerable<IKomponenKey>>()))
            .Returns([]);

        var billingId = sut.ChargeOrder(order, "U1", DateTime.Now);

        var expectedId = order.OrderId.Length > 12 ? order.OrderId[..12] : order.OrderId;
        billingId.Should().Be(expectedId);

        _regRepo.Verify(r => r.LoadEntity(It.Is<IRegKey>(k => k.RegId == "REG-EXEC-001")), Times.Once);
        _regRepo.Verify(r => r.LoadEntity(It.Is<IRegKey>(k => k.RegId == order.Patient.RegId)), Times.Never);
        _addBillAppService.Verify(a => a.FromLabOrderItem(
            order,
            It.IsAny<LabOrderItemModel>(),
            It.Is<RegModel>(r => r.RegId == "REG-EXEC-001"),
            It.IsAny<JaminanType>(),
            It.IsAny<TarifType>(),
            It.IsAny<NilaiTarifType>(),
            It.IsAny<IEnumerable<KomponenType>>(),
            It.Is<LayananReff>(l => l.LayananId == "4LB01"),
            It.IsAny<DateTime>()), Times.Exactly(order.Items.Count));
    }

    [Fact]
    public void ChargeOrder_ExternalPatient_LoadsExternalAndChargesItems()
    {
        var sut = CreateSut();
        var snapshot = new PatientSnapshotType(
            "LX26A14B8C", "EX-202610-00001", "Pasien Luar", new DateTime(1995, 5, 20), "P", 31);
        var item = LabOrderTestSupport.SampleItem();
        var order = LabOrderModel.CreateExternal(
            null,
            snapshot,
            [LabOrderTestSupport.ResolvedLine(item)],
            "LAB00000002",
            new AuditInfoType("U1", DateTime.Now));

        _labExternalRepo.Setup(r => r.LoadEntity(It.IsAny<ILabExternalKey>()))
            .Returns(MayBe.From(SampleLabExternal("LX26A14B8C")));
        _jaminanRepo.Setup(r => r.LoadEntity(It.IsAny<IJaminanKey>()))
            .Returns(MayBe.From(JaminanType.Umum));
        _tarifRepo.Setup(r => r.LoadEntity(It.IsAny<ITarifKey>()))
            .Returns(MayBe.From(TarifType.Default));
        _nilaiTarifRepo.Setup(r => r.LoadEntity(It.IsAny<INilaiTarifCompositKey>()))
            .Returns(MayBe.From(NilaiTarifType.Default));
        _komponenRepo.Setup(r => r.ListData(It.IsAny<IEnumerable<IKomponenKey>>()))
            .Returns([]);

        var billingId = sut.ChargeOrder(order, "U1", DateTime.Now);

        var expectedId = order.OrderId.Length > 12 ? order.OrderId[..12] : order.OrderId;
        billingId.Should().Be(expectedId);

        _labExternalRepo.Verify(r => r.LoadEntity(It.IsAny<ILabExternalKey>()), Times.Once);
        _addBillAppService.Verify(a => a.FromLabOrderItem(
            order,
            It.IsAny<LabOrderItemModel>(),
            It.Is<RegModel>(reg => reg.RegId == "LX26A14B8C" && reg.RegId.Length == 10),
            It.IsAny<JaminanType>(),
            It.IsAny<TarifType>(),
            It.IsAny<NilaiTarifType>(),
            It.IsAny<IEnumerable<KomponenType>>(),
            It.Is<LayananReff>(l => l.LayananId == "4LB01"),
            It.IsAny<DateTime>()), Times.Once);
    }

    [Fact]
    public void ChargeOrder_ExternalPatient_RegIdWithin10Chars_FitsLegacyBillingSchema()
    {
        var sut = CreateSut();
        var snapshot = new PatientSnapshotType(
            "LX26A14B8C", "EX-202610-00001", "Pasien Luar", new DateTime(1995, 5, 20), "P", 31);
        var item = LabOrderTestSupport.SampleItem();
        var order = LabOrderModel.CreateExternal(
            null,
            snapshot,
            [LabOrderTestSupport.ResolvedLine(item)],
            "LAB00000002",
            new AuditInfoType("U1", DateTime.Now));

        _labExternalRepo.Setup(r => r.LoadEntity(It.IsAny<ILabExternalKey>()))
            .Returns(MayBe.From(SampleLabExternal("LX26A14B8C")));
        _jaminanRepo.Setup(r => r.LoadEntity(It.IsAny<IJaminanKey>()))
            .Returns(MayBe.From(JaminanType.Umum));
        _tarifRepo.Setup(r => r.LoadEntity(It.IsAny<ITarifKey>()))
            .Returns(MayBe.From(TarifType.Default));
        _nilaiTarifRepo.Setup(r => r.LoadEntity(It.IsAny<INilaiTarifCompositKey>()))
            .Returns(MayBe.From(NilaiTarifType.Default));
        _komponenRepo.Setup(r => r.ListData(It.IsAny<IEnumerable<IKomponenKey>>()))
            .Returns([]);

        RegModel? capturedReg = null;
        LayananReff? capturedLayanan = null;
        _addBillAppService.Setup(a => a.FromLabOrderItem(
            order,
            It.IsAny<LabOrderItemModel>(),
            It.IsAny<RegModel>(),
            It.IsAny<JaminanType>(),
            It.IsAny<TarifType>(),
            It.IsAny<NilaiTarifType>(),
            It.IsAny<IEnumerable<KomponenType>>(),
            It.IsAny<LayananReff>(),
            It.IsAny<DateTime>()))
            .Callback<LabOrderModel, LabOrderItemModel, RegModel, JaminanType, TarifType, NilaiTarifType, IEnumerable<KomponenType>, LayananReff, DateTime>(
                (_, _, reg, _, _, _, _, lay, _) =>
                {
                    capturedReg = reg;
                    capturedLayanan = lay;
                });

        sut.ChargeOrder(order, "U1", DateTime.Now);

        capturedReg.Should().NotBeNull();
        capturedReg!.RegId.Should().StartWith(LabExternalModel.IdPrefix);
        capturedReg.RegId.Length.Should().Be(10);
        capturedLayanan.Should().NotBeNull();
        capturedLayanan!.LayananId.Should().Be("4LB01");
    }

    [Fact]
    public void ChargeOrder_OrderIdLongerThan12Chars_TruncatedTo12Chars()
    {
        var sut = CreateSut();
        var order = LabOrderTestSupport.CreateEmrOrder();

        _regRepo.Setup(r => r.LoadEntity(It.IsAny<IRegKey>()))
            .Returns(MayBe.From(SampleReg(order.Patient.RegId)));
        _jaminanRepo.Setup(r => r.LoadEntity(It.IsAny<IJaminanKey>()))
            .Returns(MayBe.From(JaminanType.Umum));
        _tarifRepo.Setup(r => r.LoadEntity(It.IsAny<ITarifKey>()))
            .Returns(MayBe.From(TarifType.Default));
        _nilaiTarifRepo.Setup(r => r.LoadEntity(It.IsAny<INilaiTarifCompositKey>()))
            .Returns(MayBe.From(NilaiTarifType.Default));
        _komponenRepo.Setup(r => r.ListData(It.IsAny<IEnumerable<IKomponenKey>>()))
            .Returns([]);

        var billingId = sut.ChargeOrder(order, "U1", DateTime.Now);

        billingId.Length.Should().BeLessThanOrEqualTo(12);
    }

    [Fact]
    public void ChargeOrder_WhenRepoOrBillingThrows_WrapsInLabBillingChargeException()
    {
        var sut = CreateSut();
        var order = LabOrderTestSupport.CreateEmrOrder();

        _regRepo.Setup(r => r.LoadEntity(It.IsAny<IRegKey>()))
            .Returns(MayBe<RegModel>.None);

        var act = () => sut.ChargeOrder(order, "U1", DateTime.Now);

        act.Should().Throw<LabBillingChargeException>()
            .WithMessage($"Register {order.Patient.RegId} not found");
    }

    [Fact]
    public void ChargeOrder_WhenDependenciesNotConfigured_ThrowsLabBillingChargeException()
    {
        var sut = new LabBillingIntegration();
        var order = LabOrderTestSupport.CreateEmrOrder();

        var act = () => sut.ChargeOrder(order, "U1", DateTime.Now);

        act.Should().Throw<LabBillingChargeException>()
            .WithMessage("Billing dependencies are not configured.");
    }

    [Fact]
    public void CancelCharge_WhenTataRekeningNotFound_DoesNotThrow()
    {
        var sut = CreateSut();
        _tataRekeningRepo.Setup(r => r.LoadEntity(It.IsAny<IRegKey>()))
            .Returns(MayBe<TataRekeningModel>.None);

        var act = () => sut.CancelCharge("LBO001", "REG001", "U1", "Cancellation test", DateTime.Now);

        act.Should().NotThrow();
        _tataRekeningRepo.Verify(r => r.SaveChanges(It.IsAny<TataRekeningModel>()), Times.Never);
    }

    [Fact]
    public void CancelCharge_WhenTataRekeningFinalized_ThrowsInvalidOperationException()
    {
        var sut = CreateSut();
        var tataRekening = TataRekeningTestDataBuilder.Hydrate("REG001", TataRekeningStatusEnum.Finalized);
        _tataRekeningRepo.Setup(r => r.LoadEntity(It.IsAny<IRegKey>()))
            .Returns(MayBe.From(tataRekening));

        var act = () => sut.CancelCharge("LBO001", "REG001", "U1", "Cancellation test", DateTime.Now);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("Order laboratorium tidak dapat dibatalkan karena transaksi penagihan kasir telah Final/Lunas.");
    }

    [Fact]
    public void CancelCharge_WhenTataRekeningLunas_ThrowsInvalidOperationException()
    {
        var sut = CreateSut();
        var tataRekening = TataRekeningTestDataBuilder.Hydrate("REG001", TataRekeningStatusEnum.Lunas);
        _tataRekeningRepo.Setup(r => r.LoadEntity(It.IsAny<IRegKey>()))
            .Returns(MayBe.From(tataRekening));

        var act = () => sut.CancelCharge("LBO001", "REG001", "U1", "Cancellation test", DateTime.Now);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("Order laboratorium tidak dapat dibatalkan karena transaksi penagihan kasir telah Final/Lunas.");
    }

    [Fact]
    public void CancelCharge_WhenTataRekeningHasPayment_ThrowsInvalidOperationException()
    {
        var sut = CreateSut();
        var payment = TataRekeningTestDataBuilder.BuildPayment(PaymentType.ByKas, 10000m, 0m);
        var tataRekening = new TataRekeningModel("REG001", TataRekeningStatusEnum.Opened, TataRekeningFinalizationType.Default, [payment], []);
        _tataRekeningRepo.Setup(r => r.LoadEntity(It.IsAny<IRegKey>()))
            .Returns(MayBe.From(tataRekening));

        var act = () => sut.CancelCharge("LBO001", "REG001", "U1", "Cancellation test", DateTime.Now);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("Order laboratorium tidak dapat dibatalkan karena transaksi penagihan kasir telah Final/Lunas.");
    }

    [Fact]
    public void CancelCharge_WhenOpened_DeletesMatchingBillsAndSaves()
    {
        var sut = CreateSut();
        var bill1 = TataRekeningTestDataBuilder.CreateBill("LBO001-01", "REG001", 10000m);
        var bill2 = TataRekeningTestDataBuilder.CreateBill("LBO001-02", "REG001", 20000m);
        var exactBill = TataRekeningTestDataBuilder.CreateBill("LBO001", "REG001", 15000m);
        var otherBill = TataRekeningTestDataBuilder.CreateBill("OTHER-01", "REG001", 30000m);
        var tataRekening = TataRekeningTestDataBuilder.Hydrate("REG001", TataRekeningStatusEnum.Opened, bill1, bill2, exactBill, otherBill);

        _tataRekeningRepo.Setup(r => r.LoadEntity(It.IsAny<IRegKey>()))
            .Returns(MayBe.From(tataRekening));

        sut.CancelCharge("LBO001", "REG001", "U1", "Cancellation test", DateTime.Now);

        _tataRekeningRepo.Verify(r => r.SaveChanges(tataRekening), Times.Once);
        tataRekening.ListTrsBill.Should().HaveCount(1);
        tataRekening.ListTrsBill.Single().TrsBillingId.Should().Be("OTHER-01");
    }

    [Fact]
    public void CancelCharge_WhenOpened_NoMatchingBills_DoesNotCallSaveChanges()
    {
        var sut = CreateSut();
        var otherBill = TataRekeningTestDataBuilder.CreateBill("OTHER-01", "REG001", 30000m);
        var tataRekening = TataRekeningTestDataBuilder.Hydrate("REG001", TataRekeningStatusEnum.Opened, otherBill);

        _tataRekeningRepo.Setup(r => r.LoadEntity(It.IsAny<IRegKey>()))
            .Returns(MayBe.From(tataRekening));

        sut.CancelCharge("LBO001", "REG001", "U1", "Cancellation test", DateTime.Now);

        _tataRekeningRepo.Verify(r => r.SaveChanges(It.IsAny<TataRekeningModel>()), Times.Never);
        tataRekening.ListTrsBill.Should().HaveCount(1);
    }

    [Fact]
    public void CancelCharge_WithRequestDto_DelegatesToParameterCancelCharge()
    {
        var sut = CreateSut();
        var bill = TataRekeningTestDataBuilder.CreateBill("LBO001-01", "REG001", 10000m);
        var tataRekening = TataRekeningTestDataBuilder.Hydrate("REG001", TataRekeningStatusEnum.Opened, bill);

        _tataRekeningRepo.Setup(r => r.LoadEntity(It.IsAny<IRegKey>()))
            .Returns(MayBe.From(tataRekening));

        var request = new LabBillingCancelRequest("LBO001", "REG001", "U1", "Cancellation test", DateTime.Now);
        sut.CancelCharge(request);

        _tataRekeningRepo.Verify(r => r.SaveChanges(tataRekening), Times.Once);
        tataRekening.ListTrsBill.Should().BeEmpty();
    }

    [Fact]
    public void ValidateReleaseEligibility_DefaultOrderNo_ReturnsClear()
    {
        var sut = CreateSut();
        var result = sut.ValidateReleaseEligibility(
            new LabBillingReleaseValidationRequest("LBO1", "LAB0001", "TDK1"));

        result.Code.Should().Be(BillingReleaseValidationCode.Clear);
    }

    [Fact]
    public void ValidateReleaseEligibility_BilBlockSuffix_ReturnsBlocked()
    {
        var sut = CreateSut();
        var result = sut.ValidateReleaseEligibility(
            new LabBillingReleaseValidationRequest("LBO1", "LAB-BILBLOCK", "TDK1"));

        result.Code.Should().Be(BillingReleaseValidationCode.Blocked);
        result.Message.Should().NotBeEmpty();
    }

    [Fact]
    public void ChargeOrder_AdmissionPatient_WhenExactRateNotFound_UsesFallbackAndChargesSuccessfully()
    {
        var sut = CreateSut();
        var order = LabOrderTestSupport.CreateEmrOrder();

        _regRepo.Setup(r => r.LoadEntity(It.IsAny<IRegKey>()))
            .Returns(MayBe.From(SampleReg(order.Patient.RegId)));
        _jaminanRepo.Setup(r => r.LoadEntity(It.IsAny<IJaminanKey>()))
            .Returns(MayBe.From(JaminanType.Umum));
        _tarifRepo.Setup(r => r.LoadEntity(It.IsAny<ITarifKey>()))
            .Returns(MayBe.From(TarifType.Default));

        // Exact composite key returns None
        _nilaiTarifRepo.Setup(r => r.LoadEntity(It.IsAny<INilaiTarifCompositKey>()))
            .Returns(MayBe<NilaiTarifType>.None);

        // First active rate returns valid rate with Nilai > 0
        var activeRate = NilaiTarifType.Default with { Nilai = 29500m };
        _nilaiTarifRepo.Setup(r => r.LoadFirstActiveRate(It.IsAny<ITarifKey>()))
            .Returns(MayBe.From(activeRate));

        _komponenRepo.Setup(r => r.ListData(It.IsAny<IEnumerable<IKomponenKey>>()))
            .Returns([]);

        var billingId = sut.ChargeOrder(order, "U1", DateTime.Now);

        var expectedId = order.OrderId.Length > 12 ? order.OrderId[..12] : order.OrderId;
        billingId.Should().Be(expectedId);

        _addBillAppService.Verify(a => a.FromLabOrderItem(
            order,
            It.IsAny<LabOrderItemModel>(),
            It.IsAny<RegModel>(),
            It.IsAny<JaminanType>(),
            It.IsAny<TarifType>(),
            It.Is<NilaiTarifType>(nt => nt.Nilai == 29500m),
            It.IsAny<IEnumerable<KomponenType>>(),
            It.Is<LayananReff>(l => l.LayananId == "4LB01"),
            It.IsAny<DateTime>()), Times.Exactly(order.Items.Count));
    }

    [Fact]
    public void ChargeOrder_WithOverrideLayananLabId_OverridesLabOptions()
    {
        var sut = CreateSut();
        var order = LabOrderTestSupport.CreateEmrOrder();

        _regRepo.Setup(r => r.LoadEntity(It.IsAny<IRegKey>()))
            .Returns(MayBe.From(SampleReg(order.Patient.RegId)));
        _jaminanRepo.Setup(r => r.LoadEntity(It.IsAny<IJaminanKey>()))
            .Returns(MayBe.From(JaminanType.Umum));
        _tarifRepo.Setup(r => r.LoadEntity(It.IsAny<ITarifKey>()))
            .Returns(MayBe.From(TarifType.Default));
        _nilaiTarifRepo.Setup(r => r.LoadEntity(It.IsAny<INilaiTarifCompositKey>()))
            .Returns(MayBe.From(NilaiTarifType.Default));
        _komponenRepo.Setup(r => r.ListData(It.IsAny<IEnumerable<IKomponenKey>>()))
            .Returns([]);

        var billingId = sut.ChargeOrder(order, "U1", DateTime.Now, " 4LB02 ");

        var expectedId = order.OrderId.Length > 12 ? order.OrderId[..12] : order.OrderId;
        billingId.Should().Be(expectedId);
        _addBillAppService.Verify(a => a.FromLabOrderItem(
            order,
            It.IsAny<LabOrderItemModel>(),
            It.IsAny<RegModel>(),
            It.IsAny<JaminanType>(),
            It.IsAny<TarifType>(),
            It.IsAny<NilaiTarifType>(),
            It.IsAny<IEnumerable<KomponenType>>(),
            It.Is<LayananReff>(l => l.LayananId == "4LB02"),
            It.IsAny<DateTime>()), Times.Exactly(order.Items.Count));
    }

    [Fact]
    public void ResolveLabLayanan_WhenOverrideIsWhitespace_UsesLabOptions()
    {
        var sut = CreateSut();

        var result = sut.ResolveLabLayanan("   ");

        result.LayananId.Should().Be("4LB01");
    }

    [Fact]
    public void ResolveLabLayanan_WhenBothOverrideAndOptionsEmpty_ThrowsInvalidOperationException()
    {
        var sut = new LabBillingIntegration(
            _regRepo.Object,
            _jaminanRepo.Object,
            _tarifRepo.Object,
            _nilaiTarifRepo.Object,
            _komponenRepo.Object,
            _labExternalRepo.Object,
            _addBillAppService.Object,
            _tataRekeningRepo.Object,
            _layananRepo.Object,
            Options.Create(new LabOptions { LayananLabId = "   " }));

        var act = () => sut.ResolveLabLayanan(null);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*LayananLabId tidak ditemukan*");
    }

    [Fact]
    public void ChargeOrder_WhenBothOverrideAndOptionsEmpty_ThrowsInvalidOperationException()
    {
        var sut = new LabBillingIntegration(
            _regRepo.Object,
            _jaminanRepo.Object,
            _tarifRepo.Object,
            _nilaiTarifRepo.Object,
            _komponenRepo.Object,
            _labExternalRepo.Object,
            _addBillAppService.Object,
            _tataRekeningRepo.Object,
            _layananRepo.Object,
            Options.Create(new LabOptions { LayananLabId = string.Empty }));
        var order = LabOrderTestSupport.CreateEmrOrder();

        var act = () => sut.ChargeOrder(order, "U1", DateTime.Now, " ");

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*LayananLabId tidak ditemukan*");
    }
}
