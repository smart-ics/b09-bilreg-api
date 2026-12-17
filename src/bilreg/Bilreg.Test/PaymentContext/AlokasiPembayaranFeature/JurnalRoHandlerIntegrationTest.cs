using Bilreg.Application.AccountingContext.JurnalFeature;
using Bilreg.Application.AdmisiContext.JaminanFeature;
using Bilreg.Application.AdmisiContext.JaminanFeature.JaminanAgg;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.PaymentContext.AlokasiPembayaranFeature;
using Bilreg.Application.PaymentContext.DepositFeature;
using Bilreg.Application.PaymentContext.RegOutFeature.RegOutAgg;
using Bilreg.Application.PaymentContext.TataRekeningFeature;
using Bilreg.Application.PaymentContext.TataRekeningFeature.Dtos;
using Bilreg.Application.PaymentContext.TataRekeningFeature.UseCases;
using Bilreg.Application.PaymentContext.TrsBillingFeature;
using Bilreg.Application.Shared;
using Bilreg.Application.Shared.AuditLogFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.PaymentContext.RegOutFeature;
using Bilreg.Domain.PaymentContext.TataRekeningFeature;
using Bilreg.Domain.Shared.AuditLogFeature;
using Bilreg.Test.PaymentContext.TataRekeningFeature;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Test.PaymentContext.AlokasiPembayaranFeature;

public class JurnalRoHandlerIntegrationTest
{
    private const string RegId = "RG00000123";
    private const string UserId = "USER-01";
    private const string SupervisorUserId = "SPV-01";
    private static readonly DateTime TestDate = new(2026, 6, 16, 10, 0, 0);

    [Fact]
    public async Task AllocateFinalizeHandler_WhenFinalized_CallsJurnalRoServiceGenerateBeforeScopeComplete()
    {
        var tataRekeningRepo = new Mock<ITataRekeningRepo>();
        var trsBillingRepo = new Mock<ITrsBillingRepo>();
        var depositRepo = new Mock<IDepositRepo>();
        var regJaminanPolicy = new Mock<IRegJaminanPolicy>();
        var regRepo = new Mock<IRegRepo>();
        var unitOfWork = new Mock<IUnitOfWork>();
        var unitOfWorkScope = new Mock<IUnitOfWorkScope>();
        var regBiayaRepo = new Mock<IRegBiayaRepo>();
        var trsDirectDal = new Mock<ITrsDirectDal>();
        var jurnalDal = new Mock<IJurnalDal>();
        var regAktifRepo = new Mock<IRegAktifRepo>();
        var jurnalRoService = new Mock<IJurnalRoService>();

        unitOfWork.Setup(u => u.Begin()).Returns(unitOfWorkScope.Object);
        regBiayaRepo.Setup(r => r.ListData(It.IsAny<IRegKey>())).Returns([]);

        var bill = TataRekeningTestDataBuilder.CreateBill("BILL-01", RegId, 100_000m);
        var tataRekening = TataRekeningTestDataBuilder.HydrateClosed(RegId, bill);
        tataRekening.CompleteFinancialVerification(UserId, TestDate);

        var reg = RegModel.Default;
        tataRekeningRepo.Setup(r => r.LoadEntity(It.Is<IRegKey>(k => k.RegId == RegId)))
            .Returns(MayBe.From(tataRekening));
        regRepo.Setup(r => r.LoadEntity(It.Is<IRegKey>(k => k.RegId == RegId)))
            .Returns(MayBe.From(reg));

        var callOrder = new List<string>();
        regRepo.Setup(r => r.SaveChanges(It.IsAny<RegModel>())).Callback(() => callOrder.Add("RegSave"));
        regAktifRepo.Setup(r => r.Delete(It.IsAny<IRegKey>())).Callback(() => callOrder.Add("RegAktifDelete"));
        jurnalRoService.Setup(s => s.Generate(RegId, UserId)).Callback(() => callOrder.Add("JurnalRoGenerate"));
        unitOfWorkScope.Setup(s => s.Complete()).Callback(() => callOrder.Add("ScopeComplete"));

        var handler = new AllocateFinalizeHandler(
            tataRekeningRepo.Object,
            trsBillingRepo.Object,
            depositRepo.Object,
            regJaminanPolicy.Object,
            regRepo.Object,
            unitOfWork.Object,
            TestTglJamProvider.Instance,
            regBiayaRepo.Object,
            trsDirectDal.Object,
            jurnalDal.Object,
            regAktifRepo.Object,
            null,
            null,
            jurnalRoService.Object);

        await handler.Handle(
            new AllocateFinalizeCommand(RegId, [new PaymentAllocationInputDto("BYKAS", "Kas", false, 100_000m, 0m)], UserId, TestDate),
            CancellationToken.None);

        jurnalRoService.Verify(s => s.Generate(RegId, UserId), Times.Once);
        unitOfWorkScope.Verify(s => s.Complete(), Times.Once);
        callOrder.Should().ContainInOrder("RegSave", "RegAktifDelete", "JurnalRoGenerate", "ScopeComplete");
    }

    [Fact]
    public async Task FinalizeFinancialResponsibilityHandler_WhenFinalized_SyncsBlAndCallsJurnalRoServiceGenerateBeforeScopeComplete()
    {
        var tataRekeningRepo = new Mock<ITataRekeningRepo>();
        var trsBillingRepo = new Mock<ITrsBillingRepo>();
        var regRepo = new Mock<IRegRepo>();
        var unitOfWork = new Mock<IUnitOfWork>();
        var unitOfWorkScope = new Mock<IUnitOfWorkScope>();
        var regAktifRepo = new Mock<IRegAktifRepo>();
        var regBiayaRepo = new Mock<IRegBiayaRepo>();
        var trsDirectDal = new Mock<ITrsDirectDal>();
        var jurnalDal = new Mock<IJurnalDal>();
        var jurnalRoService = new Mock<IJurnalRoService>();
        var currentUser = new FixedCurrentUserContext(UserId);

        unitOfWork.Setup(u => u.Begin()).Returns(unitOfWorkScope.Object);
        regBiayaRepo.Setup(r => r.ListData(It.IsAny<IRegKey>()))
            .Returns([new RegBiayaType(RegId, "ADM", "BL00000001", 10_000m)]);

        var bill = TataRekeningTestDataBuilder.CreateBill("BILL-01", RegId, 100_000m);
        var tataRekening = TataRekeningTestDataBuilder.HydrateClosed(RegId, bill);
        tataRekening.CompleteFinancialVerification(UserId, TestDate);
        tataRekening.AllocateFinancialResponsibility(
            [TataRekeningTestDataBuilder.BuildPayment(PaymentType.ByKas, 100_000m, 0m)]);

        var reg = RegModel.Default;
        tataRekeningRepo.Setup(r => r.LoadEntity(It.Is<IRegKey>(k => k.RegId == RegId)))
            .Returns(MayBe.From(tataRekening));
        regRepo.Setup(r => r.LoadEntity(It.Is<IRegKey>(k => k.RegId == RegId)))
            .Returns(MayBe.From(reg));

        var callOrder = new List<string>();
        trsDirectDal.Setup(d => d.UpdateTimestamp("BL00000001", TestDate, 5m)).Callback(() => callOrder.Add("TrsDirectUpdate"));
        jurnalDal.Setup(d => d.UpdateTimestamp("BL00000001", TestDate)).Callback(() => callOrder.Add("JurnalUpdate"));
        regRepo.Setup(r => r.SaveChanges(It.IsAny<RegModel>())).Callback(() => callOrder.Add("RegSave"));
        jurnalRoService.Setup(s => s.Generate(RegId, UserId)).Callback(() => callOrder.Add("JurnalRoGenerate"));
        unitOfWorkScope.Setup(s => s.Complete()).Callback(() => callOrder.Add("ScopeComplete"));

        var handler = new FinalizeFinancialResponsibilityHandler(
            tataRekeningRepo.Object,
            trsBillingRepo.Object,
            regRepo.Object,
            unitOfWork.Object,
            currentUser,
            TestTglJamProvider.Instance,
            null,
            regAktifRepo.Object,
            regBiayaRepo.Object,
            trsDirectDal.Object,
            jurnalDal.Object,
            jurnalRoService.Object);

        await handler.Handle(
            new FinalizeFinancialResponsibilityCommand(RegId, UserId, TestDate),
            CancellationToken.None);

        trsDirectDal.Verify(d => d.UpdateTimestamp("BL00000001", TestDate, 5m), Times.Once);
        jurnalDal.Verify(d => d.UpdateTimestamp("BL00000001", TestDate), Times.Once);
        jurnalRoService.Verify(s => s.Generate(RegId, UserId), Times.Once);
        unitOfWorkScope.Verify(s => s.Complete(), Times.Once);
        callOrder.Should().ContainInOrder("TrsDirectUpdate", "JurnalUpdate", "RegSave", "JurnalRoGenerate", "ScopeComplete");
    }

    [Fact]
    public async Task CancelFinalizationHandler_WhenSucceeds_CallsJurnalRoServiceCancelBeforeScopeComplete()
    {
        var tataRekeningRepo = new Mock<ITataRekeningRepo>();
        var trsBillingRepo = new Mock<ITrsBillingRepo>();
        var regRepo = new Mock<IRegRepo>();
        var auditRepo = new Mock<IAuditRepo>();
        var cancellationLogRepo = new Mock<ITataRekeningCancellationLogRepo>();
        var settlementInspector = new Mock<IDownstreamSettlementInspector>();
        var unitOfWork = new Mock<IUnitOfWork>();
        var unitOfWorkScope = new Mock<IUnitOfWorkScope>();
        var regBiayaRepo = new Mock<IRegBiayaRepo>();
        var trsDirectDal = new Mock<ITrsDirectDal>();
        var jurnalDal = new Mock<IJurnalDal>();
        var regAktifRepo = new Mock<IRegAktifRepo>();
        var jurnalRoService = new Mock<IJurnalRoService>();
        var currentUser = new FixedCurrentUserContext(UserId, TataRekeningSupervisorRole.TataRekeningSupervisor);

        unitOfWork.Setup(u => u.Begin()).Returns(unitOfWorkScope.Object);
        regBiayaRepo.Setup(r => r.ListData(It.IsAny<IRegKey>())).Returns([]);

        var bill = TataRekeningTestDataBuilder.CreateBill("BILL-CF", RegId, 60_000m);
        var tataRekening = TataRekeningTestDataBuilder.Hydrate(RegId, TataRekeningStatusEnum.Opened, bill);
        TataRekeningDomainTestHelper.CloseVerifyAllocateFinalize(
            tataRekening,
            [TataRekeningTestDataBuilder.BuildPayment(PaymentType.ByKas, 60_000m, 0m)]);

        var reg = RegModel.Default;
        reg.SetKeluar(UserId, TestDate);
        tataRekeningRepo.Setup(r => r.LoadEntity(It.Is<IRegKey>(k => k.RegId == RegId)))
            .Returns(MayBe.From(tataRekening));
        regRepo.Setup(r => r.LoadEntity(It.Is<IRegKey>(k => k.RegId == RegId)))
            .Returns(MayBe.From(reg));

        var callOrder = new List<string>();
        auditRepo.Setup(r => r.SaveChanges(It.IsAny<AuditLog>())).Callback(() => callOrder.Add("AuditSave"));
        jurnalRoService.Setup(s => s.Cancel(RegId)).Callback(() => callOrder.Add("JurnalRoCancel"));
        unitOfWorkScope.Setup(s => s.Complete()).Callback(() => callOrder.Add("ScopeComplete"));

        var handler = new CancelFinalizationHandler(
            tataRekeningRepo.Object,
            trsBillingRepo.Object,
            regRepo.Object,
            auditRepo.Object,
            cancellationLogRepo.Object,
            settlementInspector.Object,
            unitOfWork.Object,
            currentUser,
            TestTglJamProvider.Instance,
            regBiayaRepo.Object,
            trsDirectDal.Object,
            jurnalDal.Object,
            regAktifRepo.Object,
            jurnalRoService.Object);

        await handler.Handle(
            new CancelFinalizationCommand(RegId, UserId, SupervisorUserId, "Koreksi alokasi pembayaran"),
            CancellationToken.None);

        jurnalRoService.Verify(s => s.Cancel(RegId), Times.Once);
        unitOfWorkScope.Verify(s => s.Complete(), Times.Once);
        callOrder.Should().ContainInOrder("AuditSave", "JurnalRoCancel", "ScopeComplete");
    }

    [Fact]
    public async Task CancelFinalizationHandler_WhenRejectedByDownstreamGuard_DoesNotCallJurnalRoServiceCancel()
    {
        var tataRekeningRepo = new Mock<ITataRekeningRepo>();
        var trsBillingRepo = new Mock<ITrsBillingRepo>();
        var regRepo = new Mock<IRegRepo>();
        var auditRepo = new Mock<IAuditRepo>();
        var cancellationLogRepo = new Mock<ITataRekeningCancellationLogRepo>();
        var settlementInspector = new FakeDownstreamSettlementInspector(hasFinanceDownstreamProcessing: true);
        var unitOfWork = new Mock<IUnitOfWork>();
        var unitOfWorkScope = new Mock<IUnitOfWorkScope>();
        var regBiayaRepo = new Mock<IRegBiayaRepo>();
        var trsDirectDal = new Mock<ITrsDirectDal>();
        var jurnalDal = new Mock<IJurnalDal>();
        var regAktifRepo = new Mock<IRegAktifRepo>();
        var jurnalRoService = new Mock<IJurnalRoService>();
        var currentUser = new FixedCurrentUserContext(UserId, TataRekeningSupervisorRole.TataRekeningSupervisor);

        unitOfWork.Setup(u => u.Begin()).Returns(unitOfWorkScope.Object);
        regBiayaRepo.Setup(r => r.ListData(It.IsAny<IRegKey>())).Returns([]);

        var bill = TataRekeningTestDataBuilder.CreateBill("BILL-CF", RegId, 60_000m);
        var tataRekening = TataRekeningTestDataBuilder.Hydrate(RegId, TataRekeningStatusEnum.Opened, bill);
        TataRekeningDomainTestHelper.CloseVerifyAllocateFinalize(
            tataRekening,
            [TataRekeningTestDataBuilder.BuildPayment(PaymentType.ByKas, 60_000m, 0m)]);

        tataRekeningRepo.Setup(r => r.LoadEntity(It.Is<IRegKey>(k => k.RegId == RegId)))
            .Returns(MayBe.From(tataRekening));

        var handler = new CancelFinalizationHandler(
            tataRekeningRepo.Object,
            trsBillingRepo.Object,
            regRepo.Object,
            auditRepo.Object,
            cancellationLogRepo.Object,
            settlementInspector,
            unitOfWork.Object,
            currentUser,
            TestTglJamProvider.Instance,
            regBiayaRepo.Object,
            trsDirectDal.Object,
            jurnalDal.Object,
            regAktifRepo.Object,
            jurnalRoService.Object);

        var act = () => handler.Handle(
            new CancelFinalizationCommand(RegId, UserId, SupervisorUserId, "Koreksi alokasi pembayaran"),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        jurnalRoService.Verify(s => s.Cancel(It.IsAny<string>()), Times.Never);
        unitOfWorkScope.Verify(s => s.Complete(), Times.Never);
    }
}
