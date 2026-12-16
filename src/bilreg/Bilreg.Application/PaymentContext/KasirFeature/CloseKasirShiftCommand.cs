using Ardalis.GuardClauses;
using Bilreg.Application.Shared.User;
using Bilreg.Domain.PaymentContext.KasirFeature;
using Bilreg.Domain.Shared;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.PaymentContext.KasirFeature;

public record CloseKasirShiftCommand(
    string ShiftId,
    decimal SaldoAkhirFisik,
    string KasirId,
    string? KeteranganSelisih = null,
    string? SupervisorId = null,
    string? SupervisorPassword = null,
    string KasirName = "") : IRequest<CloseKasirShiftResponse>, IKasirShiftKey;

public record CloseKasirShiftResponse(
    string ShiftId,
    string TglShift,
    string KodeShift,
    string KasirId,
    string Loket,
    string TglJamBuka,
    decimal SaldoAwal,
    string TglJamTutup,
    decimal SaldoAkhirFisik,
    decimal TotalTerimaSistem,
    decimal TotalKeluarSistem,
    decimal SaldoAkhirSistem,
    decimal SelisihKas,
    string StatusShift,
    string NoLapKas = "",
    bool IsLapKasKosong = false,
    string KeteranganSelisih = "",
    string SupervisorId = "",
    IReadOnlyList<KasirPaymentMethodSummaryDto>? RingkasanMetodeBayar = null,
    string NamaKasir = "",
    string NamaLoket = "",
    string NamaShift = "");

public class CloseKasirShiftHandler : IRequestHandler<CloseKasirShiftCommand, CloseKasirShiftResponse>
{
    private readonly IKasirShiftRepo _kasirShiftRepo;
    private readonly ITrsKasirRepo _trsKasirRepo;
    private readonly ITglJamProvider _tglJamProvider;
    private readonly IUsmanGetUserService _usmanGetUserService;
    private readonly IKasirReceiptContextDal? _receiptContextDal;

    public CloseKasirShiftHandler(
        IKasirShiftRepo kasirShiftRepo,
        ITrsKasirRepo trsKasirRepo,
        ITglJamProvider tglJamProvider,
        IUsmanGetUserService usmanGetUserService,
        IKasirReceiptContextDal? receiptContextDal = null)
    {
        _kasirShiftRepo = kasirShiftRepo;
        _trsKasirRepo = trsKasirRepo;
        _tglJamProvider = tglJamProvider;
        _usmanGetUserService = usmanGetUserService;
        _receiptContextDal = receiptContextDal;
    }

    public Task<CloseKasirShiftResponse> Handle(CloseKasirShiftCommand request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.ShiftId, nameof(request.ShiftId));
        Guard.Against.NullOrWhiteSpace(request.KasirId, nameof(request.KasirId));
        Guard.Against.Negative(request.SaldoAkhirFisik, nameof(request.SaldoAkhirFisik));

        var shift = _kasirShiftRepo.GetKey(request.ShiftId)
            ?? throw new KeyNotFoundException($"Shift kasir {request.ShiftId} tidak ditemukan.");

        if (!shift.IsOpen)
        {
            throw new BusinessValidationException($"Shift kasir {request.ShiftId} sudah berstatus TUTUP dan tidak dapat ditutup kembali.");
        }

        var trsList = (_trsKasirRepo.ListByShift(shift.ShiftId) ?? Enumerable.Empty<TrsKasirModel>()).ToList();

        var nonFinalTrsIds = trsList
            .Where(t => t.StatusTrs != KasirConst.StatusTrsBerhasil && t.StatusTrs != KasirConst.StatusTrsVoid)
            .Select(t => t.TrsKasirId)
            .ToList();
        if (nonFinalTrsIds.Count > 0)
        {
            throw new BusinessValidationException(
                $"Shift kasir {request.ShiftId} masih memiliki transaksi berstatus non-final: {string.Join(", ", nonFinalTrsIds)}.");
        }

        var ringkasanMetodeBayar = KasirPaymentMethodSummaryDto.BuildSummaryList(trsList);
        var tunaiSummary = ringkasanMetodeBayar.First(x => x.MetodeBayar == KasirConst.MetodeBayarTunai);
        var totalTerima = tunaiSummary.TotalTerima;
        var totalKeluar = tunaiSummary.TotalKeluar;

        var saldoAkhirSistem = shift.SaldoAwal + totalTerima - totalKeluar;
        var selisihKas = request.SaldoAkhirFisik - saldoAkhirSistem;

        if (selisihKas != 0 && string.IsNullOrWhiteSpace(request.KeteranganSelisih))
        {
            throw new BusinessValidationException("Keterangan selisih wajib diisi apabila terdapat selisih kas.");
        }

        var isOwner = string.Equals(shift.KasirId, request.KasirId, StringComparison.OrdinalIgnoreCase);
        var requiresSupervisor = selisihKas != 0 || !isOwner;
        var hasSupervisorCredentials = !string.IsNullOrWhiteSpace(request.SupervisorId)
            || !string.IsNullOrWhiteSpace(request.SupervisorPassword);
        var shouldValidateSupervisor = requiresSupervisor || hasSupervisorCredentials;
        string? resolvedSupervisorPegId = null;
        if (shouldValidateSupervisor)
        {
            if (string.IsNullOrWhiteSpace(request.SupervisorId) || string.IsNullOrWhiteSpace(request.SupervisorPassword))
            {
                var reason = !isOwner
                    ? $"Shift kasir {request.ShiftId} bukan milik kasir {request.KasirId} dan memerlukan otorisasi supervisor."
                    : (selisihKas != 0
                        ? "Terdapat selisih kas sehingga memerlukan otorisasi supervisor."
                        : "ID dan password supervisor wajib diisi apabila menyertakan otorisasi supervisor.");
                throw new BusinessValidationException(reason);
            }

            var (isValidSupervisor, resolvedPegId) = KasirSupervisorUsmanAuthHelper.ValidateSupervisor(
                _usmanGetUserService,
                request.SupervisorId,
                request.SupervisorPassword);
            if (!isValidSupervisor)
            {
                throw new BusinessValidationException("Kredensial supervisor tidak valid atau user tidak memiliki hak otorisasi.");
            }

            resolvedSupervisorPegId = resolvedPegId;
        }

        var hasBerhasilTrs = trsList.Any(t => t.StatusTrs == KasirConst.StatusTrsBerhasil);
        var isLapKasKosong = !hasBerhasilTrs && shift.SaldoAwal == 0m;
        var keteranganSelisih = request.KeteranganSelisih?.Trim() ?? string.Empty;
        var supervisorId = shouldValidateSupervisor
            ? (!string.IsNullOrWhiteSpace(resolvedSupervisorPegId) ? resolvedSupervisorPegId : request.SupervisorId!.Trim())
            : string.Empty;

        shift.CloseShift(
            saldoAkhirFisik: request.SaldoAkhirFisik,
            totalTerima: totalTerima,
            totalKeluar: totalKeluar,
            closeTime: _tglJamProvider.Now,
            keteranganSelisih: keteranganSelisih,
            supervisorId: supervisorId,
            isLapKasKosong: isLapKasKosong);
        _kasirShiftRepo.Save(shift);

        var namaKasir = !string.IsNullOrWhiteSpace(shift.KasirName)
            ? shift.KasirName
            : (!string.IsNullOrWhiteSpace(request.KasirName) ? request.KasirName.Trim() : shift.KasirId);
        var namaLoket = _receiptContextDal.GetNamaLoket(shift.Loket);
        var namaShift = _receiptContextDal.GetNamaShift(shift.KodeShift);

        var response = new CloseKasirShiftResponse(
            ShiftId: shift.ShiftId,
            TglShift: shift.TglShift,
            KodeShift: shift.KodeShift,
            KasirId: shift.KasirId,
            Loket: shift.Loket,
            TglJamBuka: shift.TglJamBuka,
            SaldoAwal: shift.SaldoAwal,
            TglJamTutup: shift.TglJamTutup,
            SaldoAkhirFisik: shift.SaldoAkhirFisik,
            TotalTerimaSistem: shift.TotalTerimaSistem,
            TotalKeluarSistem: shift.TotalKeluarSistem,
            SaldoAkhirSistem: shift.SaldoAkhirSistem,
            SelisihKas: shift.SelisihKas,
            StatusShift: shift.StatusShift,
            NoLapKas: shift.NoLapKas,
            IsLapKasKosong: shift.IsLapKasKosong,
            KeteranganSelisih: shift.KeteranganSelisih,
            SupervisorId: shift.SupervisorId,
            RingkasanMetodeBayar: ringkasanMetodeBayar,
            NamaKasir: namaKasir,
            NamaLoket: namaLoket,
            NamaShift: namaShift);

        return Task.FromResult(response);
    }
}
