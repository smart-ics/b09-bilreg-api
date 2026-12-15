using Ardalis.GuardClauses;
using Bilreg.Domain.PaymentContext.KasirFeature;
using MediatR;

namespace Bilreg.Application.PaymentContext.KasirFeature;

public record GetKasirShiftClosingReportQuery(string ShiftId)
    : IRequest<KasirShiftClosingReportResponse>, IKasirShiftKey;

public record KasirShiftClosingReportResponse(
    string ShiftId,
    string TglShift,
    string KodeShift,
    string KasirId,
    string Loket,
    string TglJamBuka,
    string TglJamTutup,
    string StatusShift,
    string NoLapKas,
    bool IsLapKasKosong,
    string KeteranganSelisih,
    string SupervisorId,
    string LastVoidedLapKas,
    string TglVoid,
    string JamVoid,
    string PetugasVoid,
    string AlasanVoid,
    decimal SaldoAwal,
    decimal TotalTerimaSistem,
    decimal TotalKeluarSistem,
    decimal SaldoAkhirSistem,
    decimal SaldoAkhirFisik,
    decimal SelisihKas,
    IReadOnlyList<KasirPaymentMethodSummaryDto> RingkasanMetodeBayar,
    IReadOnlyList<TransaksiKasirSummaryDto> DaftarTransaksi,
    string NamaKasir = "",
    string NamaLoket = "",
    string NamaShift = "");

public class GetKasirShiftClosingReportHandler
    : IRequestHandler<GetKasirShiftClosingReportQuery, KasirShiftClosingReportResponse>
{
    private readonly IKasirShiftRepo _kasirShiftRepo;
    private readonly ITrsKasirRepo _trsKasirRepo;
    private readonly IKasirReceiptContextDal? _receiptContextDal;

    public GetKasirShiftClosingReportHandler(
        IKasirShiftRepo kasirShiftRepo,
        ITrsKasirRepo trsKasirRepo,
        IKasirReceiptContextDal? receiptContextDal = null)
    {
        _kasirShiftRepo = kasirShiftRepo;
        _trsKasirRepo = trsKasirRepo;
        _receiptContextDal = receiptContextDal;
    }

    public Task<KasirShiftClosingReportResponse> Handle(
        GetKasirShiftClosingReportQuery request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.ShiftId, nameof(request.ShiftId));

        var shift = _kasirShiftRepo.GetKey(request.ShiftId.Trim())
            ?? throw new KeyNotFoundException($"Shift kasir {request.ShiftId} tidak ditemukan.");

        var trsList = (_trsKasirRepo.ListByShift(shift.ShiftId) ?? Enumerable.Empty<TrsKasirModel>())
            .ToList();

        var ringkasanMetodeBayar = KasirPaymentMethodSummaryDto.BuildSummaryList(trsList);
        var tunaiSummary = ringkasanMetodeBayar.First(x => x.MetodeBayar == KasirConst.MetodeBayarTunai);

        var totalTerimaSistem = shift.IsClosed ? shift.TotalTerimaSistem : tunaiSummary.TotalTerima;
        var totalKeluarSistem = shift.IsClosed ? shift.TotalKeluarSistem : tunaiSummary.TotalKeluar;
        var saldoAkhirSistem = shift.SaldoAwal + totalTerimaSistem - totalKeluarSistem;
        var selisihKas = shift.SaldoAkhirFisik - saldoAkhirSistem;

        var daftarTransaksi = trsList
            .OrderByDescending(x => x.TglJamTrs)
            .ThenByDescending(x => x.TrsKasirId)
            .Select(TransaksiKasirSummaryDto.FromModel)
            .ToList()
            .AsReadOnly();

        var namaKasir = !string.IsNullOrWhiteSpace(shift.KasirName) ? shift.KasirName : shift.KasirId;
        var namaLoket = _receiptContextDal?.GetNamaLoket(shift.Loket) ?? string.Empty;
        var namaShift = _receiptContextDal?.GetNamaShift(shift.KodeShift) ?? string.Empty;

        var response = new KasirShiftClosingReportResponse(
            ShiftId: shift.ShiftId,
            TglShift: shift.TglShift,
            KodeShift: shift.KodeShift,
            KasirId: shift.KasirId,
            Loket: shift.Loket,
            TglJamBuka: shift.TglJamBuka,
            TglJamTutup: shift.TglJamTutup,
            StatusShift: shift.StatusShift,
            NoLapKas: shift.NoLapKas,
            IsLapKasKosong: shift.IsLapKasKosong,
            KeteranganSelisih: shift.KeteranganSelisih,
            SupervisorId: shift.SupervisorId,
            LastVoidedLapKas: shift.LastVoidedLapKas,
            TglVoid: shift.TglVoid,
            JamVoid: shift.JamVoid,
            PetugasVoid: shift.PetugasVoid,
            AlasanVoid: shift.AlasanVoid,
            SaldoAwal: shift.SaldoAwal,
            TotalTerimaSistem: totalTerimaSistem,
            TotalKeluarSistem: totalKeluarSistem,
            SaldoAkhirSistem: saldoAkhirSistem,
            SaldoAkhirFisik: shift.SaldoAkhirFisik,
            SelisihKas: selisihKas,
            RingkasanMetodeBayar: ringkasanMetodeBayar,
            DaftarTransaksi: daftarTransaksi,
            NamaKasir: namaKasir,
            NamaLoket: namaLoket,
            NamaShift: namaShift);

        return Task.FromResult(response);
    }
}
