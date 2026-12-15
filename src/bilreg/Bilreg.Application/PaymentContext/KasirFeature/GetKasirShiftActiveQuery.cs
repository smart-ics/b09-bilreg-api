using Ardalis.GuardClauses;
using Bilreg.Domain.PaymentContext.KasirFeature;
using MediatR;

namespace Bilreg.Application.PaymentContext.KasirFeature;

public record GetKasirShiftActiveQuery(string KasirId) : IRequest<KasirShiftActiveResponse?>;

public record KasirShiftActiveResponse(
    string ShiftId,
    string TglShift,
    string KodeShift,
    string KasirId,
    string Loket,
    string TglJamBuka,
    decimal SaldoAwal,
    decimal TotalTerimaBerjalan,
    decimal TotalKeluarBerjalan,
    decimal SaldoKasBerjalan,
    string StatusShift,
    string NamaKasir = "",
    string NamaLoket = "",
    string NamaShift = "",
    decimal TotalNonTunai = 0m,
    decimal TotalDebit = 0m,
    decimal TotalKredit = 0m,
    decimal TotalQris = 0m,
    decimal TotalTransfer = 0m);

public class GetKasirShiftActiveHandler : IRequestHandler<GetKasirShiftActiveQuery, KasirShiftActiveResponse?>
{
    private readonly IKasirShiftRepo _kasirShiftRepo;
    private readonly IKasirShiftTotalsDal _trsKasirDal;
    private readonly IKasirReceiptContextDal _receiptContextDal;

    public GetKasirShiftActiveHandler(
        IKasirShiftRepo kasirShiftRepo,
        IKasirShiftTotalsDal trsKasirDal,
        IKasirReceiptContextDal receiptContextDal)
    {
        _kasirShiftRepo = kasirShiftRepo;
        _trsKasirDal = trsKasirDal;
        _receiptContextDal = receiptContextDal;
    }

    public async Task<KasirShiftActiveResponse?> Handle(GetKasirShiftActiveQuery request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.KasirId, nameof(request.KasirId));

        var shift = _kasirShiftRepo.GetActiveShift(request.KasirId);
        if (shift is null)
            return null;

        var totals = await _trsKasirDal.GetShiftTotalsAsync(shift.ShiftId, cancellationToken);
        var saldoKasBerjalan = shift.SaldoAwal + totals.TotalTerima - totals.TotalKeluar;
        var totalNonTunai = totals.TotalNonTunai > 0m
            ? totals.TotalNonTunai
            : totals.TotalDebit + totals.TotalKredit + totals.TotalQris + totals.TotalTransfer;

        var namaKasir = !string.IsNullOrWhiteSpace(shift.KasirName) ? shift.KasirName : shift.KasirId;
        var namaLoket = _receiptContextDal.GetNamaLoket(shift.Loket);
        var namaShift = _receiptContextDal.GetNamaShift(shift.KodeShift);

        var response = new KasirShiftActiveResponse(
            ShiftId: shift.ShiftId,
            TglShift: shift.TglShift,
            KodeShift: shift.KodeShift,
            KasirId: shift.KasirId,
            Loket: shift.Loket,
            TglJamBuka: shift.TglJamBuka,
            SaldoAwal: shift.SaldoAwal,
            TotalTerimaBerjalan: totals.TotalTerima,
            TotalKeluarBerjalan: totals.TotalKeluar,
            SaldoKasBerjalan: saldoKasBerjalan,
            StatusShift: shift.StatusShift,
            NamaKasir: namaKasir,
            NamaLoket: namaLoket,
            NamaShift: namaShift,
            TotalNonTunai: totalNonTunai,
            TotalDebit: totals.TotalDebit,
            TotalKredit: totals.TotalKredit,
            TotalQris: totals.TotalQris,
            TotalTransfer: totals.TotalTransfer);

        return response;
    }
}
