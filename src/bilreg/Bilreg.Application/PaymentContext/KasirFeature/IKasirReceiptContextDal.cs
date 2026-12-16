namespace Bilreg.Application.PaymentContext.KasirFeature;

public record KasirRegContextDto(
    string RegId,
    string LayananName,
    string TipeJaminanName);

public interface IKasirReceiptContextDal
{
    string GetNamaLoket(string loketId);
    string GetNamaShift(string kodeShift);
    string GetPenjaminName(string regId);
    IReadOnlyDictionary<string, KasirRegContextDto> GetRegContexts(IEnumerable<string> regIds);
}
