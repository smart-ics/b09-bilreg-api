using Bilreg.Domain.AccountingContext.JurnalFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BedUsageContext.BedOperationalFeature;
using Bilreg.Domain.BedUsageContext.PakaiBedFeature;
using Bilreg.Domain.PaymentContext.TrsBillFeature;
using Bilreg.Infrastructure.AccountingContext.JurnalFeature;
using Bilreg.Infrastructure.BedUsageContext.BedOperationalFeature;
using Bilreg.Infrastructure.BedUsageContext.PakaiBedFeature;
using Bilreg.Infrastructure.ChargeContext.RoomChargeFeature;
using Bilreg.Infrastructure.PaymentContext.TataRekeningFeature;
using Bilreg.Infrastructure.PaymentContext.TrsBillingFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using FluentAssertions;
using Nuna.Lib.TransactionHelper;
using Xunit;

namespace Bilreg.Test.Shared.Helpers;

public class AmbientTransactionMultiDalTest
{
    [Fact]
    public void TrsBillingDal_And_JurnalDal_InsideAmbientTransactionScope_DoNotEscalateToMsdtc()
    {
        var testEnv = ConnStringHelper.GetTestEnv();
        var trsBillingDal = new TrsBillingDal(testEnv);
        var jurnalDal = new JurnalDal(testEnv);
        var tataRekeningDal = new BilrgTataRekeningDal(testEnv);

        var act = () =>
        {
            using var trans = TransHelper.NewScope();
            trsBillingDal.Delete(TrsBillType.Key("NON_EXISTENT_TEST"));
            jurnalDal.Delete(new TestJurnalKey("NON_EXISTENT_TEST"));
            tataRekeningDal.Delete(RegModel.Key("NON_EXISTENT"));
            trsBillingDal.ListData(RegModel.Key("NON_EXISTENT"));
        };

        act.Should().NotThrow();
    }

    [Fact]
    public void BedUsageDals_And_RoomChargeDal_InsideAmbientTransactionScope_DoNotEscalateToMsdtc()
    {
        var testEnv = ConnStringHelper.GetTestEnv();
        var bedOperationalDal = new BedOperationalDal(testEnv);
        var pakaiBedDal = new PakaiBedDal(testEnv);
        var roomChargeDal = new RoomChargeDal(testEnv);

        var act = () =>
        {
            using var trans = TransHelper.NewScope();
            bedOperationalDal.GetData(BedOperationalModel.Key("NON_EXISTENT_BED"));
            pakaiBedDal.Delete(PakaiBedModel.Key("NON_EXISTENT"));
            roomChargeDal.ListDataByReg("NON_EXISTENT");
            pakaiBedDal.ListData(RegModel.Key("NON_EXISTENT"));
        };

        act.Should().NotThrow();
    }

    private sealed record TestJurnalKey(string JurnalId) : IJurnalKey;
}
