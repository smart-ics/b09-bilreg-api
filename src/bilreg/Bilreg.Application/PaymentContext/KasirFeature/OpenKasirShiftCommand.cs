using Ardalis.GuardClauses;
using Bilreg.Application.Shared.ShiftFeature;
using Bilreg.Domain.PaymentContext.KasirFeature;
using Bilreg.Domain.Shared;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.PaymentContext.KasirFeature;

public record OpenKasirShiftCommand(
    string KodeShift,
    string KasirId,
    string Loket,
    decimal SaldoAwal,
    string KasirName = "") : IRequest<OpenKasirShiftResponse>;

public record OpenKasirShiftResponse(
    string ShiftId,
    string TglShift,
    string KodeShift,
    string KasirId,
    string Loket,
    string TglJamBuka,
    decimal SaldoAwal,
    string StatusShift,
    string NamaKasir = "",
    string NamaLoket = "",
    string NamaShift = "");

public class OpenKasirShiftHandler : IRequestHandler<OpenKasirShiftCommand, OpenKasirShiftResponse>
{
    private readonly IKasirShiftRepo _kasirShiftRepo;
    private readonly IShiftDal _shiftDal;
    private readonly ITglJamProvider _tglJamProvider;
    private readonly IKasirReceiptContextDal _receiptContextDal;

    public OpenKasirShiftHandler(
        IKasirShiftRepo kasirShiftRepo,
        IShiftDal shiftDal,
        ITglJamProvider tglJamProvider,
        IKasirReceiptContextDal receiptContextDal)
    {
        _kasirShiftRepo = kasirShiftRepo;
        _shiftDal = shiftDal;
        _tglJamProvider = tglJamProvider;
        _receiptContextDal = receiptContextDal;
    }

    public Task<OpenKasirShiftResponse> Handle(OpenKasirShiftCommand request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.KasirId, nameof(request.KasirId));
        Guard.Against.NullOrWhiteSpace(request.KodeShift, nameof(request.KodeShift));
        Guard.Against.Negative(request.SaldoAwal, nameof(request.SaldoAwal));

        var masterShift = _shiftDal.GetData(request.KodeShift);
        if (masterShift is null || !masterShift.IsAktif)
            throw new BusinessValidationException($"Kode shift '{request.KodeShift}' tidak terdaftar atau tidak aktif.");

        var activeShift = _kasirShiftRepo.GetActiveShift(request.KasirId);
        if (activeShift is not null && activeShift.IsOpen)
        {
            throw new BusinessValidationException(
                $"Kasir '{request.KasirId}' masih memiliki sesi shift aktif ({activeShift.ShiftId}) yang belum ditutup.");
        }

        var openTime = _tglJamProvider.Now;
        var shift = KasirShiftModel.OpenShift(
            kodeShift: request.KodeShift,
            kasirId: request.KasirId,
            loket: request.Loket,
            saldoAwal: request.SaldoAwal,
            openTime: openTime,
            kasirName: request.KasirName);

        _kasirShiftRepo.Save(shift);

        var namaKasir = !string.IsNullOrWhiteSpace(shift.KasirName) ? shift.KasirName : shift.KasirId;
        var namaLoket = _receiptContextDal.GetNamaLoket(shift.Loket);
        var namaShift = !string.IsNullOrWhiteSpace(masterShift.NamaShift)
            ? masterShift.NamaShift
            : _receiptContextDal.GetNamaShift(shift.KodeShift);

        var response = new OpenKasirShiftResponse(
            ShiftId: shift.ShiftId,
            TglShift: shift.TglShift,
            KodeShift: shift.KodeShift,
            KasirId: shift.KasirId,
            Loket: shift.Loket,
            TglJamBuka: shift.TglJamBuka,
            SaldoAwal: shift.SaldoAwal,
            StatusShift: shift.StatusShift,
            NamaKasir: namaKasir,
            NamaLoket: namaLoket,
            NamaShift: namaShift);

        return Task.FromResult(response);
    }
}
