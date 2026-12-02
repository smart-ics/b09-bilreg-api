namespace Bilreg.Application.PaymentContext.KasirFeature;

public interface IKasirReceiptContextDal
{
    string GetNamaLoket(string loketId);
    string GetNamaShift(string kodeShift);
    string GetPenjaminName(string regId);
}
