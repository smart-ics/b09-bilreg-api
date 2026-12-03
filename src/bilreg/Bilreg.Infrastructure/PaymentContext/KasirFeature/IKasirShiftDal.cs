using Bilreg.Domain.PaymentContext.KasirFeature;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.PaymentContext.KasirFeature;

public interface IKasirShiftDal :
    IInsert<KasirShiftDto>,
    IUpdate<KasirShiftDto>,
    IGetData<KasirShiftDto, IKasirShiftKey>
{
    KasirShiftDto? GetActiveShift(string kasirId);
    IEnumerable<KasirShiftDto> ListByTgl(string tglShift);
    IEnumerable<KasirShiftDto> ListHistory(string? tglDari, string? tglSampai, string? kasirId, string? statusShift);
}
