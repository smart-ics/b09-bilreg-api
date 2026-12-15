using Ardalis.GuardClauses;
using Bilreg.Domain.PaymentContext.KasirFeature;
using MediatR;

namespace Bilreg.Application.PaymentContext.KasirFeature;

public record ListKasirShiftHistoryQuery(
    string? TglDari = null,
    string? TglSampai = null,
    string? KasirId = null,
    string? StatusShift = null) : IRequest<IReadOnlyList<KasirShiftHistoryItemDto>>;

public record KasirShiftHistoryItemDto(
    string ShiftId,
    string TglShift,
    string KodeShift,
    string KasirId,
    string Loket,
    string TglJamBuka,
    string TglJamTutup,
    decimal SaldoAwal,
    decimal TotalTerimaSistem,
    decimal TotalKeluarSistem,
    decimal SaldoAkhirSistem,
    decimal SaldoAkhirFisik,
    decimal SelisihKas,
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
    string NamaKasir = "",
    string NamaLoket = "",
    string NamaShift = "")
{
    public static KasirShiftHistoryItemDto FromModel(
        KasirShiftModel shift,
        string namaLoket = "",
        string namaShift = "") => new(
        ShiftId: shift.ShiftId,
        TglShift: shift.TglShift,
        KodeShift: shift.KodeShift,
        KasirId: shift.KasirId,
        Loket: shift.Loket,
        TglJamBuka: shift.TglJamBuka,
        TglJamTutup: shift.TglJamTutup,
        SaldoAwal: shift.SaldoAwal,
        TotalTerimaSistem: shift.TotalTerimaSistem,
        TotalKeluarSistem: shift.TotalKeluarSistem,
        SaldoAkhirSistem: shift.SaldoAkhirSistem,
        SaldoAkhirFisik: shift.SaldoAkhirFisik,
        SelisihKas: shift.SelisihKas,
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
        NamaKasir: !string.IsNullOrWhiteSpace(shift.KasirName) ? shift.KasirName : shift.KasirId,
        NamaLoket: namaLoket,
        NamaShift: namaShift);
}

public class ListKasirShiftHistoryHandler
    : IRequestHandler<ListKasirShiftHistoryQuery, IReadOnlyList<KasirShiftHistoryItemDto>>
{
    private readonly IKasirShiftRepo _kasirShiftRepo;
    private readonly IKasirReceiptContextDal? _receiptContextDal;

    public ListKasirShiftHistoryHandler(
        IKasirShiftRepo kasirShiftRepo,
        IKasirReceiptContextDal? receiptContextDal = null)
    {
        _kasirShiftRepo = kasirShiftRepo;
        _receiptContextDal = receiptContextDal;
    }

    public Task<IReadOnlyList<KasirShiftHistoryItemDto>> Handle(
        ListKasirShiftHistoryQuery request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));

        var loketNameCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var shiftNameCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        string ResolveNamaLoket(string loket)
        {
            if (string.IsNullOrWhiteSpace(loket) || _receiptContextDal is null)
                return string.Empty;

            var key = loket.Trim();
            if (!loketNameCache.TryGetValue(key, out var nama))
            {
                nama = _receiptContextDal.GetNamaLoket(key) ?? string.Empty;
                loketNameCache[key] = nama;
            }

            return nama;
        }

        string ResolveNamaShift(string kodeShift)
        {
            if (string.IsNullOrWhiteSpace(kodeShift) || _receiptContextDal is null)
                return string.Empty;

            var key = kodeShift.Trim();
            if (!shiftNameCache.TryGetValue(key, out var nama))
            {
                nama = _receiptContextDal.GetNamaShift(key) ?? string.Empty;
                shiftNameCache[key] = nama;
            }

            return nama;
        }

        var list = (_kasirShiftRepo.ListHistory(
                request.TglDari?.Trim(),
                request.TglSampai?.Trim(),
                request.KasirId?.Trim(),
                request.StatusShift?.Trim().ToUpperInvariant()) ?? Enumerable.Empty<KasirShiftModel>())
            .OrderByDescending(x => x.TglJamBuka)
            .ThenByDescending(x => x.ShiftId)
            .Select(shift => KasirShiftHistoryItemDto.FromModel(
                shift,
                ResolveNamaLoket(shift.Loket),
                ResolveNamaShift(shift.KodeShift)))
            .ToList()
            .AsReadOnly();

        return Task.FromResult<IReadOnlyList<KasirShiftHistoryItemDto>>(list);
    }
}
