using Bilreg.Application.ApotekContext.PenjualanFeature;
using Bilreg.Domain.ApotekContext.PenjualanFeature;
using Bilreg.Domain.PaymentContext.TrsBillFeature;
using Bilreg.Infrastructure.PaymentContext.TrsBillingFeature;

namespace Bilreg.Infrastructure.ApotekContext.PenjualanFeature;

/// <summary>
/// Implementasi nyata ITataRekeningInvoicePermissionPort yang memeriksa status mutabilitas
/// tagihan pada ta_trs_billing (fs_kd_rekap_cetak) sesuai aturan ADR-APT-003.
/// </summary>
public class TataRekeningInvoicePermissionAdapter : ITataRekeningInvoicePermissionPort
{
    private readonly ITrsBillingDal _trsBillingDal;

    public TataRekeningInvoicePermissionAdapter(ITrsBillingDal trsBillingDal)
    {
        _trsBillingDal = trsBillingDal;
    }

    public bool AllowsModification(string tataRekeningChargeId)
    {
        if (string.IsNullOrWhiteSpace(tataRekeningChargeId))
            return true;

        var dto = _trsBillingDal.GetData(TrsBillType.Key(tataRekeningChargeId));
        if (dto is null)
            return false;

        return string.IsNullOrWhiteSpace(dto.fs_kd_rekap_cetak);
    }

    public bool AllowsVoid(PenjualanModel model)
    {
        if (model is null)
            return false;

        if (model.IsVoid || model.Status == PenjualanStatusEnum.Cancelled)
            return false;

        if (!string.IsNullOrWhiteSpace(model.TrsKwitansiId) || model.Status == PenjualanStatusEnum.FinanciallyCleared)
            return false;

        return AllowsModification(model.TrsChargeId);
    }
}
