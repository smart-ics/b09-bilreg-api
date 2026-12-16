using Ardalis.GuardClauses;
using Bilreg.Domain.PaymentContext.KasirFeature;
using MediatR;

namespace Bilreg.Application.PaymentContext.KasirFeature;

public record GetTransaksiKasirDetailQuery(string TrsKasirId) : IRequest<TransaksiKasirDetailResponse?>, ITrsKasirKey;

public record TransaksiKasirDetailResponse(
    string TrsKasirId,
    string TglTrs,
    string JamTrs,
    string TglJamTrs,
    string JenisTrs,
    string ShiftId,
    string KasirId,
    string RegId,
    string PasienId,
    string PasienName,
    string OrderRef,
    string Keterangan,
    decimal TotalNilai,
    string StatusTrs,
    bool IsVoid,
    string TglVoid,
    string JamVoid,
    string PetugasVoid,
    string AlasanVoid,
    IEnumerable<PaymentItemResponse> Payments,
    IEnumerable<TrsKasirItemDto> Items,
    string KodeShift = "",
    string NamaShift = "",
    string Loket = "",
    string NamaLoket = "",
    string NamaKasir = "",
    string PenjaminName = "");

public class GetTransaksiKasirDetailHandler : IRequestHandler<GetTransaksiKasirDetailQuery, TransaksiKasirDetailResponse?>
{
    private readonly ITrsKasirRepo _trsKasirRepo;
    private readonly ITrsKasirItemDal _trsKasirItemDal;
    private readonly IKasirShiftRepo _kasirShiftRepo;
    private readonly IKasirReceiptContextDal _receiptContextDal;

    public GetTransaksiKasirDetailHandler(
        ITrsKasirRepo trsKasirRepo,
        ITrsKasirItemDal trsKasirItemDal,
        IKasirShiftRepo kasirShiftRepo,
        IKasirReceiptContextDal receiptContextDal)
    {
        _trsKasirRepo = trsKasirRepo;
        _trsKasirItemDal = trsKasirItemDal;
        _kasirShiftRepo = kasirShiftRepo;
        _receiptContextDal = receiptContextDal;
    }

    public Task<TransaksiKasirDetailResponse?> Handle(GetTransaksiKasirDetailQuery request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.TrsKasirId, nameof(request.TrsKasirId));

        var model = _trsKasirRepo.GetKey(request.TrsKasirId);
        if (model is null)
            return Task.FromResult<TransaksiKasirDetailResponse?>(null);

        var paymentResponses = model.Payments.Select(p => new PaymentItemResponse(
            PaymentRowId: p.PaymentRowId,
            NoUrut: p.NoUrut,
            MetodeBayar: p.MetodeBayar,
            NilaiBayar: p.NilaiBayar,
            NilaiKembalian: p.NilaiKembalian,
            NilaiNetto: p.NilaiNetto,
            NomorKartu: p.NomorKartu,
            NomorReferensi: p.NomorReferensi,
            NamaBank: p.NamaBank));

        var items = _trsKasirItemDal.ListDataByTrsKasir(request.TrsKasirId) ?? Enumerable.Empty<TrsKasirItemDto>();

        var shift = !string.IsNullOrWhiteSpace(model.ShiftId) ? _kasirShiftRepo.GetKey(model.ShiftId) : null;
        var kodeShift = shift?.KodeShift ?? string.Empty;
        var loket = shift?.Loket ?? string.Empty;
        var namaShift = !string.IsNullOrWhiteSpace(kodeShift) ? _receiptContextDal.GetNamaShift(kodeShift) : string.Empty;
        var namaLoket = !string.IsNullOrWhiteSpace(loket) ? _receiptContextDal.GetNamaLoket(loket) : string.Empty;
        var namaKasir = !string.IsNullOrWhiteSpace(model.KasirName)
            ? model.KasirName
            : (!string.IsNullOrWhiteSpace(shift?.KasirName) ? shift.KasirName : model.KasirId);
        var penjaminName = _receiptContextDal.GetPenjaminName(model.RegId);

        var response = new TransaksiKasirDetailResponse(
            TrsKasirId: model.TrsKasirId,
            TglTrs: model.TglTrs,
            JamTrs: model.JamTrs,
            TglJamTrs: model.TglJamTrsStr,
            JenisTrs: model.JenisTrs,
            ShiftId: model.ShiftId,
            KasirId: model.KasirId,
            RegId: model.RegId,
            PasienId: model.PasienId,
            PasienName: model.PasienName,
            OrderRef: model.OrderRef,
            Keterangan: model.Keterangan,
            TotalNilai: model.TotalNilai,
            StatusTrs: model.StatusTrs,
            IsVoid: model.IsVoid,
            TglVoid: model.TglVoid,
            JamVoid: model.JamVoid,
            PetugasVoid: model.PetugasVoid,
            AlasanVoid: model.AlasanVoid,
            Payments: paymentResponses,
            Items: items,
            KodeShift: kodeShift,
            NamaShift: namaShift,
            Loket: loket,
            NamaLoket: namaLoket,
            NamaKasir: namaKasir,
            PenjaminName: penjaminName);

        return Task.FromResult<TransaksiKasirDetailResponse?>(response);
    }
}
