using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.PaymentContext.TrsBillFeature;

namespace Bilreg.Domain.PaymentContext.TataRekeningFeature;

/// <summary>
/// Tata Rekening aggregate — patient financial authority for one registration.
/// </summary>
public record TataRekeningModel : IRegKey
{
    private readonly List<TataRekeningPaymentType> _listTataRekeningPayment = [];
    private readonly List<TrsBillType> _listTrsBill = [];

    public TataRekeningModel(
        string regId,
        TataRekeningStatusEnum status,
        TataRekeningFinalizationType finalizationInfo,
        IEnumerable<TataRekeningPaymentType> listTataRekeningPayment,
        IEnumerable<TrsBillType> listTrsBill,
        FinancialVerificationStatusEnum financialVerificationStatus = FinancialVerificationStatusEnum.NotVerified,
        FinancialVerificationInfo? financialVerificationInfo = null,
        bool isFinancialResponsibilityAllocated = false,
        bool settlementInitiated = false,
        int version = 1)
    {
        RegId = regId;
        Status = status;
        FinalizationInfo = finalizationInfo;
        Version = version;

        _listTataRekeningPayment = listTataRekeningPayment.ToList();
        _listTrsBill = listTrsBill.ToList();

        FinancialVerificationStatus = financialVerificationStatus;
        FinancialVerificationInfo = financialVerificationInfo;
        IsFinancialResponsibilityAllocated = isFinancialResponsibilityAllocated;
        SettlementInitiated = settlementInitiated;

        ApplyRehydrationInference();
    }

    public static TataRekeningModel Create(string regId) =>
        new(regId, TataRekeningStatusEnum.Opened, TataRekeningFinalizationType.Default, [], [], version: 1);

    public string RegId { get; init; }
    public TataRekeningFinalizationType FinalizationInfo { get; private set; }
    public TataRekeningStatusEnum Status { get; private set; }
    public FinancialVerificationStatusEnum FinancialVerificationStatus { get; private set; }
    public FinancialVerificationInfo? FinancialVerificationInfo { get; private set; }
    public bool IsFinancialResponsibilityAllocated { get; private set; }
    public bool SettlementInitiated { get; private set; }
    public int Version { get; private set; }
    public IEnumerable<TataRekeningPaymentType> ListPayment => _listTataRekeningPayment;
    public IEnumerable<TrsBillType> ListTrsBill => _listTrsBill;
    
    public IEnumerable<TrsBillSummaryType> ListSummaryBill
    {
        get
        {
            var sumPerModul = _listTrsBill
                .GroupBy(x => x.ModulGroup)
                .ToDictionary(
                    g => g.Key,
                    g => new
                    {
                        SubTotal = g.Sum(x => x.Nilai.SubTotal),
                        Diskon = g.Sum(x => x.Nilai.Diskon),
                        Tax = g.Sum(x => x.Nilai.Tax),
                        Biaya = g.Sum(x => x.Nilai.Biaya)
                    });

            var jasa = sumPerModul.GetValueOrDefault(BillModulGroup.Jasa);
            var obat = sumPerModul.GetValueOrDefault(BillModulGroup.Obat);

            return
            [
                new(1, BillSumType.ToBill, jasa?.SubTotal ?? 0, obat?.SubTotal ?? 0),
                new(2, BillSumType.ToDisk, jasa?.Diskon ?? 0, obat?.Diskon ?? 0),
                new(3, BillSumType.ToTax,  jasa?.Tax ?? 0, obat?.Tax ?? 0),
                new(4, BillSumType.ToBia,  jasa?.Biaya ?? 0, obat?.Biaya ?? 0),
            ];
        }
    }


    public void DeleteBill(string trsBillingId)
    {
        EnsureNotLunas();
        EnsureOpenForBillMutation();

        var index = _listTrsBill.FindIndex(x =>
            string.Equals(x.TrsBillingId, trsBillingId, StringComparison.OrdinalIgnoreCase)
            || x.TrsBillingId.StartsWith(trsBillingId, StringComparison.OrdinalIgnoreCase)
            || trsBillingId.StartsWith(x.TrsBillingId, StringComparison.OrdinalIgnoreCase));

        if (index < 0)
            throw new InvalidOperationException(
                $"TrsBill '{trsBillingId}' tidak ditemukan pada list TrsBill.");

        _listTrsBill.RemoveAt(index);
    }

    public void Close()
    {
        EnsureNotLunas();

        if (Status != TataRekeningStatusEnum.Opened)
            throw new InvalidOperationException(
                "TataRekening can not be closed since current status is not OPENED.");

        Status = TataRekeningStatusEnum.Closed;
        ResetFinancialVerification();
    }

    public void ReOpen()
    {
        EnsureNotLunas();

        if (Status != TataRekeningStatusEnum.Closed)
            throw new InvalidOperationException(
                "TataRekening can not be re-opened since current status is not CLOSED.");

        ClearFinancialResponsibilityAllocation();
        ResetFinancialVerification();
        SettlementInitiated = false;
        FinalizationInfo = TataRekeningFinalizationType.Default;
        Status = TataRekeningStatusEnum.Opened;
    }

    public void CompleteFinancialVerification(string petugasVerif, DateTime verifiedAt = default)
    {
        EnsureNotLunas();
        EnsureStatusClosed();

        if (FinancialVerificationStatus != FinancialVerificationStatusEnum.NotVerified)
            throw new InvalidOperationException(
                "Financial Verification hanya dapat diselesaikan saat belum diverifikasi.");

        if (string.IsNullOrWhiteSpace(petugasVerif))
            throw new ArgumentException("Petugas verifikator tidak boleh kosong.", nameof(petugasVerif));

        FinancialVerificationStatus = FinancialVerificationStatusEnum.Valid;
        FinancialVerificationInfo = new FinancialVerificationInfo(petugasVerif, verifiedAt);
    }

    public void RequireFinancialAdjustment()
    {
        EnsureNotLunas();
        EnsureStatusClosed();

        FinancialVerificationStatus = FinancialVerificationStatusEnum.RequiresAdjustment;
        FinancialVerificationInfo = null;
    }

    public void ResetFinancialVerification()
    {
        FinancialVerificationStatus = FinancialVerificationStatusEnum.NotVerified;
        FinancialVerificationInfo = null;
    }

    public void AllocateFinancialResponsibility(IEnumerable<TataRekeningPaymentType> listPayment)
    {
        EnsureNotLunas();
        EnsureCanAllocate();
        EnsureListTrsBillNotEmpty();

        RegenerateFinancialProjection(listPayment);
    }

    /// <summary>
    /// Locks pre-validated Financial Responsibility Allocation and transitions to FINALIZED.
    /// </summary>
    public void FinalizeFinancialResponsibility(string petugasVerif, DateTime finalizationDate, IEnumerable<string>? adminBillIds = null)
    {
        EnsureNotLunas();
        EnsureCanFinalize();
        EnsureListTrsBillNotEmpty();

        if (string.IsNullOrWhiteSpace(petugasVerif))
            throw new ArgumentException("Petugas verifikator tidak boleh kosong.", nameof(petugasVerif));

        FinalizationInfo = new TataRekeningFinalizationType(petugasVerif, finalizationDate);
        AssertFinalizationComplete();

        foreach (var bill in _listTrsBill)
        {
            bill.UpdateFinalizationTimestamp(finalizationDate, petugasVerif);
        }

        var adminIdSet = adminBillIds?.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var bill in _listTrsBill)
        {
            var isTargetedAdmin = adminIdSet is not null && adminIdSet.Contains(bill.TrsBillingId);
            var isSentinelDate = bill.TglTrs.Year >= 2999;
            if (isTargetedAdmin || isSentinelDate)
            {
                bill.UpdateAdministrativeDate(finalizationDate);
            }
        }

        Status = TataRekeningStatusEnum.Finalized;
    }

    public void InitiateSettlement(string petugasVerif, DateTime initiatedAt)
    {
        EnsureNotLunas();

        if (Status != TataRekeningStatusEnum.Finalized)
            throw new InvalidOperationException(
                "Settlement Initiation hanya dapat dilakukan saat TataRekening berstatus FINALIZED.");

        if (!IsFinancialResponsibilityAllocated)
            throw new InvalidOperationException(
                "Settlement Initiation memerlukan Financial Responsibility Allocation yang lengkap.");

        if (SettlementInitiated)
            throw new InvalidOperationException(
                "Settlement Initiation sudah dilakukan sebelumnya.");

        EnsureListTrsBillNotEmpty();

        if (_listTrsBill.Any(bill => bill.ListPayment.Any()))
            throw new InvalidOperationException(
                "Settlement Initiation tidak dapat dilakukan karena Payment Settlement sudah dimulai.");

        if (string.IsNullOrWhiteSpace(petugasVerif))
            throw new ArgumentException("Petugas verifikator tidak boleh kosong.", nameof(petugasVerif));

        SettlementInitiated = true;
    }

    public void CancelFinalization(IDownstreamSettlementInspector? settlementInspector = null, IEnumerable<string>? adminBillIds = null)
    {
        EnsureNotLunas();

        if (Status != TataRekeningStatusEnum.Finalized)
            throw new InvalidOperationException("Tata Rekening tidak dapat cancel finalization kecuali berstatus FINALIZED.");

        EnsureListTrsBillNotEmpty();

        if (_listTrsBill.Any(bill => bill.ListPayment.Any()))
            throw new InvalidOperationException("Tidak dapat cancel finalization karena sudah ada pembayaran pada list TrsBill.");

        if (settlementInspector != null)
            EnsureNoDownstreamSettlement(settlementInspector);

        if (adminBillIds is not null)
        {
            RevertAdministrativeBillsDate(adminBillIds);
        }

        ClearFinancialResponsibilityAllocation();
        FinalizationInfo = TataRekeningFinalizationType.Default;
        SettlementInitiated = false;
        Status = TataRekeningStatusEnum.Closed;
    }

    public void CancelFinalization(IEnumerable<string>? adminBillIds)
    {
        CancelFinalization(null, adminBillIds);
    }

    public void CancelFinalization(IDownstreamSettlementInspector settlementInspector)
    {
        CancelFinalization(settlementInspector, null);
    }

    public void RevertAdministrativeBillsDate(IEnumerable<string> adminBillIds)
    {
        ArgumentNullException.ThrowIfNull(adminBillIds);
        var adminIdSet = adminBillIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var bill in _listTrsBill.Where(b => adminIdSet.Contains(b.TrsBillingId)))
        {
            bill.RevertAdministrativeDate();
        }
    }

    /// <summary>
    /// True bila alokasi pembayaran hilir telah disetujui untuk registrasi ini.
    /// </summary>
    public bool HasApprovedAllocation(IDownstreamSettlementInspector settlementInspector) =>
        settlementInspector.HasApprovedAllocation(RegId);

    /// <summary>
    /// True bila transaksi kasir telah diproses untuk registrasi ini.
    /// </summary>
    public bool HasCashierSettlement(IDownstreamSettlementInspector settlementInspector) =>
        settlementInspector.HasCashierSettlement(RegId);

    /// <summary>
    /// True bila Buku Pembantu Piutang hasil RO telah diproses hilir oleh Keuangan untuk registrasi ini.
    /// </summary>
    public bool HasFinanceDownstreamProcessing(IDownstreamSettlementInspector settlementInspector) =>
        settlementInspector.HasFinanceDownstreamProcessing(RegId);

    public void EnsureCanCreateTrsBill() => EnsureOpenForBillMutation();

    public void EnsureCanDeleteBill() => EnsureOpenForBillMutation();

    public void EnsureCanModifyBill()
    {
        if (Status is TataRekeningStatusEnum.Closed or TataRekeningStatusEnum.Finalized or TataRekeningStatusEnum.Lunas)
        {
            throw new BillingLockViolationException(RegId, Status);
        }
    }

    internal void ClearFinancialProjection() => ClearFinancialResponsibilityAllocation();

    internal void RegenerateFinancialProjection(IEnumerable<TataRekeningPaymentType> listPayment)
    {
        var payments = listPayment.ToList();
        ValidateFinalizationTotals(payments);

        ClearFinancialResponsibilityAllocation();
        _listTataRekeningPayment.AddRange(payments);
        FinalizationAllocation();
        AssertFinalizationComplete();
        IsFinancialResponsibilityAllocated = true;
    }

    internal IReadOnlyList<TrsBillType> ReleaseBillingSetForMerge()
    {
        EnsureNotLunas();

        if (Status is TataRekeningStatusEnum.Finalized or TataRekeningStatusEnum.Lunas)
            throw new InvalidOperationException(
                "Registrasi sumber tidak dapat di-merge karena sudah FINALIZED atau LUNAS.");

        if (_listTrsBill.Count == 0)
            throw new InvalidOperationException(
                "Registrasi sumber tidak memiliki Billing yang dapat dipindahkan.");

        foreach (var bill in _listTrsBill)
            bill.EnsureMergeable();

        ClearFinancialResponsibilityAllocation();
        ResetFinancialVerification();

        var released = _listTrsBill.ToList();
        _listTrsBill.Clear();
        return released;
    }

    internal void AcceptMergedBillingSet(IEnumerable<TrsBillType> bills, RegReff targetReg)
    {
        EnsureNotLunas();

        if (Status != TataRekeningStatusEnum.Closed)
            throw new InvalidOperationException(
                "Merge Billing hanya dapat dilakukan apabila Billing Registrasi tujuan berstatus CLOSED.");

        if (Status is TataRekeningStatusEnum.Finalized or TataRekeningStatusEnum.Lunas)
            throw new InvalidOperationException(
                "Registrasi tujuan tidak dapat menerima merge karena sudah FINALIZED atau LUNAS.");

        var billList = bills.ToList();
        if (billList.Count == 0)
            throw new InvalidOperationException(
                "Tidak ada Billing untuk diterima pada Registrasi tujuan.");

        ClearFinancialResponsibilityAllocation();
        ResetFinancialVerification();

        foreach (var bill in billList)
        {
            var transferred = bill.TransferToRegistration(targetReg);
            _listTrsBill.Add(transferred);
        }
    }

    internal void AcceptManualChargeBill(TrsBillType bill)
    {
        EnsureNotLunas();
        EnsureStatusClosed();

        if (Status is TataRekeningStatusEnum.Finalized or TataRekeningStatusEnum.Lunas)
            throw new InvalidOperationException(
                "Manual Charge tidak dapat ditambahkan setelah FINALIZED atau LUNAS.");

        if (FinancialVerificationStatus != FinancialVerificationStatusEnum.RequiresAdjustment)
            throw new InvalidOperationException(
                "Manual Charge hanya dapat ditambahkan saat memerlukan Financial Adjustment.");

        if (!string.Equals(bill.Reg.RegId, RegId, StringComparison.Ordinal))
            throw new InvalidOperationException(
                "Manual Charge bill harus dimiliki oleh Registrasi Tata Rekening yang sama.");

        _listTrsBill.Add(bill);
    }

    internal TrsBillType GetBillById(string trsBillingId)
    {
        var bill = _listTrsBill.FirstOrDefault(x => x.TrsBillingId == trsBillingId);
        if (bill is null)
            throw new InvalidOperationException(
                $"TrsBill '{trsBillingId}' tidak ditemukan pada list TrsBill.");

        return bill;
    }

    #region LegacyCashierBridge

    /// <summary>
    /// LEGACY: Payment Settlement belongs to Cashier (SOP Kasir).
    /// Retained for backward compatibility only — new workflow uses InitiateSettlement + Cashier.
    /// </summary>
    public void Pay(IEnumerable<TataRekeningPaymentType> listPayment, string trsBayarId, DateTime tglBayar)
    {
        EnsureNotLunas();

        if (Status != TataRekeningStatusEnum.Finalized)
            throw new InvalidOperationException(
                "TataRekening tidak dapat menerima pembayaran kecuali berstatus FINALIZED.");

        EnsureListTrsBillNotEmpty();

        if (string.IsNullOrWhiteSpace(trsBayarId))
            throw new ArgumentException("Trs bayar id should not be empty", nameof(trsBayarId));

        var payments = listPayment.ToList();
        ValidatePaymentTotals(payments);
        PaymentAllocation(payments, trsBayarId, tglBayar);
        TryTransitionToLunas();
    }

    #endregion

    private void ApplyRehydrationInference()
    {
        var hasActiveFinalization = Status is TataRekeningStatusEnum.Finalized or TataRekeningStatusEnum.Lunas;

        if (hasActiveFinalization)
        {
            IsFinancialResponsibilityAllocated = true;
            if (FinancialVerificationStatus == FinancialVerificationStatusEnum.NotVerified)
            {
                FinancialVerificationStatus = FinancialVerificationStatusEnum.Valid;
            }
        }
        else
        {
            if (Status == TataRekeningStatusEnum.Opened)
            {
                IsFinancialResponsibilityAllocated = false;
                FinancialVerificationStatus = FinancialVerificationStatusEnum.NotVerified;
            }
            else if (Status == TataRekeningStatusEnum.Closed)
            {
                if (_listTataRekeningPayment.Count == 0)
                {
                    IsFinancialResponsibilityAllocated = false;
                }
            }
        }
    }

    private void ClearFinancialResponsibilityAllocation()
    {
        foreach (var bill in _listTrsBill)
            bill.CancelFinalization();

        _listTataRekeningPayment.Clear();
        IsFinancialResponsibilityAllocated = false;
    }

    private void EnsureOpenForBillMutation()
    {
        if (Status != TataRekeningStatusEnum.Opened)
            throw new InvalidOperationException(
                $"Operasi bill hanya diizinkan saat TataRekening untuk registrasi '{RegId}' berstatus OPEN.");
    }

    private void EnsureNotLunas()
    {
        if (Status == TataRekeningStatusEnum.Lunas)
            throw new InvalidOperationException(
                "TataRekening sudah LUNAS dan tidak dapat dimodifikasi.");
    }

    private void EnsureStatusClosed()
    {
        if (Status != TataRekeningStatusEnum.Closed)
            throw new InvalidOperationException(
                "Operasi ini hanya diizinkan saat TataRekening berstatus CLOSED.");
    }

    private void EnsureListTrsBillNotEmpty()
    {
        if (_listTrsBill.Count == 0)
            throw new InvalidOperationException(
                "Operasi lifecycle memerlukan list TrsBill yang tidak kosong.");
    }

    private void EnsureNoDownstreamSettlement(IDownstreamSettlementInspector settlementInspector)
    {
        if (HasCashierSettlement(settlementInspector))
            throw new InvalidOperationException(
                "Pembatalan status Final ditolak: Alokasi Pembayaran atau Transaksi Kasir telah diproses. " +
                "Batalkan transaksi kasir/alokasi pembayaran terlebih dahulu sebelum membuka kunci tagihan.");

        if (HasFinanceDownstreamProcessing(settlementInspector))
            throw new InvalidOperationException(
                "Pembatalan status Final ditolak: Buku Pembantu Piutang hasil Jurnal Registrasi Keluar (RO) telah diproses oleh bagian Keuangan/Penagihan. " +
                "Batalkan proses hilir piutang di Keuangan terlebih dahulu sebelum membuka kunci tagihan.");
    }

    private void EnsureCanAllocate()
    {
        EnsureStatusClosed();

        if (FinancialVerificationStatus == FinancialVerificationStatusEnum.RequiresAdjustment)
            throw new InvalidOperationException(
                "Financial Responsibility Allocation tidak dapat dilakukan karena memerlukan Financial Adjustment.");
    }

    private void EnsureCanFinalize()
    {
        if (Status == TataRekeningStatusEnum.Opened)
            throw new InvalidOperationException(
                "Tanggungan keuangan tidak dapat difinalisasi karena TataRekening masih OPEN.");

        if (Status == TataRekeningStatusEnum.Finalized)
            throw new InvalidOperationException(
                "Tanggungan keuangan sudah difinalisasi.");

        if (Status == TataRekeningStatusEnum.Lunas)
            throw new InvalidOperationException(
                "Tanggungan keuangan tidak dapat difinalisasi karena TataRekening sudah LUNAS.");

        if (Status != TataRekeningStatusEnum.Closed)
            throw new InvalidOperationException(
                "Tanggungan keuangan hanya dapat difinalisasi saat TataRekening berstatus CLOSED.");

        if (FinancialVerificationStatus != FinancialVerificationStatusEnum.Valid)
            throw new InvalidOperationException(
                "Finalization memerlukan Financial Verification yang valid.");

        if (!IsFinancialResponsibilityAllocated)
            throw new InvalidOperationException(
                "Finalization memerlukan Financial Responsibility Allocation yang lengkap.");
    }

    private decimal TotalBillByModul(BillModulGroup modulGroup) =>
        _listTrsBill.Where(x => x.ModulGroup == modulGroup).Sum(x => x.FinancialTotal);

    private void ValidateFinalizationTotals(IReadOnlyList<TataRekeningPaymentType> listPayment)
    {
        foreach (var payment in listPayment)
        {
            var isByKas = string.Equals(payment.Payment.PaymentId, PaymentType.ByKas.PaymentId, StringComparison.OrdinalIgnoreCase);
            if (!isByKas && (payment.NilaiJasa < 0 || payment.NilaiObat < 0))
                throw new ArgumentOutOfRangeException(
                    nameof(listPayment),
                    $"Nilai alokasi negatif hanya diizinkan untuk tipe pembayaran Kasir (BYKAS), ditemukan pada '{payment.Payment.PaymentName}' ({payment.Payment.PaymentId}).");
        }

        var totalTagihan = _listTrsBill.Sum(x => x.FinancialTotal);
        var totalDpu = listPayment
            .Where(x => string.Equals(x.Payment.PaymentId, PaymentType.ByDpu.PaymentId, StringComparison.OrdinalIgnoreCase))
            .Sum(x => x.NilaiJasa + x.NilaiObat);
        var totalDpk = listPayment
            .Where(x => string.Equals(x.Payment.PaymentId, PaymentType.ByDpk.PaymentId, StringComparison.OrdinalIgnoreCase))
            .Sum(x => x.NilaiJasa + x.NilaiObat);
        var totalHutangDanJaminan = listPayment
            .Where(x => string.Equals(x.Payment.PaymentId, PaymentType.ByPri.PaymentId, StringComparison.OrdinalIgnoreCase) || x.Payment.IsTipeJaminan)
            .Sum(x => x.NilaiJasa + x.NilaiObat);
        var byKasTotal = listPayment
            .Where(x => string.Equals(x.Payment.PaymentId, PaymentType.ByKas.PaymentId, StringComparison.OrdinalIgnoreCase))
            .Sum(x => x.NilaiJasa + x.NilaiObat);

        if (totalDpk > totalTagihan)
            throw new ArgumentException(
                $"Total alokasi Deposit Khusus ({totalDpk}) tidak boleh melebihi total tagihan ({totalTagihan}).",
                nameof(listPayment));

        var hasNegativeByKas = listPayment.Any(x =>
            string.Equals(x.Payment.PaymentId, PaymentType.ByKas.PaymentId, StringComparison.OrdinalIgnoreCase) &&
            (x.NilaiJasa < 0 || x.NilaiObat < 0)) || byKasTotal < 0;

        if (hasNegativeByKas)
        {
            if (totalDpu <= 0)
                throw new ArgumentException(
                    "Alokasi negatif pada Kasir (BYKAS) hanya diizinkan jika terdapat Deposit Umum (BYDPU > 0).",
                    nameof(listPayment));

            if (byKasTotal < 0 && Math.Abs(byKasTotal) > totalDpu)
                throw new ArgumentException(
                    $"Nilai alokasi negatif Kasir ({-byKasTotal}) tidak boleh melebihi total Deposit Umum ({totalDpu}).",
                    nameof(listPayment));
        }

        var netDpuApplied = hasNegativeByKas && byKasTotal < 0
            ? Math.Max(0m, totalDpu - Math.Abs(byKasTotal))
            : totalDpu;
        var maxHutangDanJaminan = Math.Max(0m, totalTagihan - (netDpuApplied + totalDpk));
        if (totalHutangDanJaminan > maxHutangDanJaminan)
            throw new ArgumentException(
                $"Total alokasi Hutang dan Jaminan ({totalHutangDanJaminan}) tidak boleh melebihi sisa Kurang Bayar ({maxHutangDanJaminan}).",
                nameof(listPayment));

        var totalJasaPayment = listPayment.Sum(x => x.NilaiJasa);
        var totalObatPayment = listPayment.Sum(x => x.NilaiObat);
        var totalJasaTrans = TotalBillByModul(BillModulGroup.Jasa);
        var totalObatTrans = TotalBillByModul(BillModulGroup.Obat);

        if (totalJasaPayment != totalJasaTrans)
            throw new InvalidOperationException(
                $"Total Jasa pada payment ({totalJasaPayment}) tidak sama dengan total Jasa pada transaksi ({totalJasaTrans}).");

        if (totalObatPayment != totalObatTrans)
            throw new InvalidOperationException(
                $"Total Obat pada payment ({totalObatPayment}) tidak sama dengan total Obat pada transaksi ({totalObatTrans}).");
    }

    private void ValidatePaymentTotals(IReadOnlyList<TataRekeningPaymentType> listPayment)
    {
        foreach (var modulGroup in new[] { BillModulGroup.Jasa, BillModulGroup.Obat })
        {
            var paymentTotal = listPayment.Sum(x =>
                modulGroup == BillModulGroup.Jasa ? x.NilaiJasa : x.NilaiObat);

            var outstanding = _listTrsBill
                .Where(x => x.ModulGroup == modulGroup)
                .Sum(bill =>
                {
                    var finalized = bill.ListFinalization.Sum(d => d.Nilai);
                    var paid = bill.ListPayment.Sum(p => p.Nilai);
                    return finalized - paid;
                });

            if (paymentTotal > outstanding)
                throw new InvalidOperationException(
                    $"Total pembayaran {modulGroup} ({paymentTotal}) melebihi sisa tanggungan ({outstanding}).");
        }
    }

    private void FinalizationAllocation()
    {
        var trsBayarId = $"RO{(RegId.Length >= 8 ? RegId[^8..] : RegId)}";
        var totalJasaTrans = TotalBillByModul(BillModulGroup.Jasa);
        var totalObatTrans = TotalBillByModul(BillModulGroup.Obat);
        var petugasVerif = FinalizationInfo.PetugasVerif;
        var allocationDate = FinalizationInfo.FinalizationDate;

        AllocateFinalizationToModuleGroup(
            BillModulGroup.Jasa, totalJasaTrans, trsBayarId, petugasVerif, allocationDate);

        AllocateFinalizationToModuleGroup(
            BillModulGroup.Obat, totalObatTrans, trsBayarId, petugasVerif, allocationDate);
    }

    private void AllocateFinalizationToModuleGroup(
        BillModulGroup modulGroup,
        decimal modulTotal,
        string trsBayarId,
        string petugasVerif,
        DateTime allocationDate)
    {
        var isJasa = modulGroup == BillModulGroup.Jasa;
        var activeItems = _listTataRekeningPayment
            .Where(x => (isJasa ? x.NilaiJasa : x.NilaiObat) != 0)
            .ToList();

        if (activeItems.Count == 0)
            return;

        if (modulTotal == 0)
            throw new InvalidOperationException(
                $"Alokasi {modulGroup} tidak dapat didistribusikan karena tidak ada bill {modulGroup}.");

        var bills = _listTrsBill.Where(x => x.ModulGroup == modulGroup && x.FinancialTotal != 0).ToList();
        if (bills.Count == 0)
            throw new InvalidOperationException(
                $"Alokasi {modulGroup} tidak dapat didistribusikan karena tidak ada bill {modulGroup}.");

        for (var i = 0; i < activeItems.Count; i++)
        {
            var item = activeItems[i];
            var modulAllocation = isJasa ? item.NilaiJasa : item.NilaiObat;

            if (i < activeItems.Count - 1)
            {
                var allocated = 0m;
                for (var j = 0; j < bills.Count; j++)
                {
                    var bill = bills[j];
                    var share = j == bills.Count - 1
                        ? modulAllocation - allocated
                        : Math.Round(modulAllocation * bill.FinancialTotal / modulTotal, 2, MidpointRounding.AwayFromZero);

                    bill.FinalizeAllocation(item.Payment, share, petugasVerif, trsBayarId, allocationDate);
                    allocated += share;
                }
            }
            else
            {
                for (var j = 0; j < bills.Count; j++)
                {
                    var bill = bills[j];
                    var share = bill.FinancialTotal - bill.ListFinalization.Sum(x => x.Nilai);
                    bill.FinalizeAllocation(item.Payment, share, petugasVerif, trsBayarId, allocationDate);
                }
            }
        }
    }

    private void PaymentAllocation(
        IReadOnlyList<TataRekeningPaymentType> listPayment,
        string trsBayarId,
        DateTime tglBayar)
    {
        var totalJasaOutstanding = OutstandingByModul(BillModulGroup.Jasa);
        var totalObatOutstanding = OutstandingByModul(BillModulGroup.Obat);

        foreach (var item in listPayment)
        {
            AllocatePaymentToModulGroup(
                item, item.NilaiJasa, BillModulGroup.Jasa, totalJasaOutstanding, trsBayarId, tglBayar);

            AllocatePaymentToModulGroup(
                item, item.NilaiObat, BillModulGroup.Obat, totalObatOutstanding, trsBayarId, tglBayar);
        }
    }

    private decimal OutstandingByModul(BillModulGroup modulGroup) =>
        _listTrsBill
            .Where(x => x.ModulGroup == modulGroup)
            .Sum(bill => bill.ListFinalization.Sum(d => d.Nilai) - bill.ListPayment.Sum(p => p.Nilai));

    private void AllocatePaymentToModulGroup(
        TataRekeningPaymentType item,
        decimal modulAllocation,
        BillModulGroup modulGroup,
        decimal modulOutstanding,
        string trsBayarId,
        DateTime tglBayar)
    {
        if (modulAllocation == 0)
            return;

        if (modulOutstanding == 0)
            throw new InvalidOperationException(
                $"Pembayaran {modulGroup} ({modulAllocation}) tidak dapat didistribusikan karena tidak ada tanggungan {modulGroup}.");

        var bills = _listTrsBill
            .Where(x => x.ModulGroup == modulGroup)
            .Select(bill => new
            {
                Bill = bill,
                Outstanding = bill.ListFinalization.Sum(d => d.Nilai) - bill.ListPayment.Sum(p => p.Nilai)
            })
            .Where(x => x.Outstanding > 0)
            .ToList();

        var allocated = 0m;

        for (var i = 0; i < bills.Count; i++)
        {
            var bill = bills[i].Bill;
            var billOutstanding = bills[i].Outstanding;

            var share = i == bills.Count - 1
                ? modulAllocation - allocated
                : modulAllocation * billOutstanding / modulOutstanding;

            bill.Pay(item.Payment, share, trsBayarId, tglBayar);
            allocated += share;
        }
    }

    private void AssertFinalizationComplete()
    {
        foreach (var bill in _listTrsBill)
        {
            var finalized = bill.ListFinalization.Sum(x => x.Nilai);
            if (finalized != bill.FinancialTotal)
                throw new InvalidOperationException(
                    $"Finalisasi pada bill '{bill.TrsBillingId}' tidak lengkap: {finalized} dari {bill.FinancialTotal}.");
        }
    }

    private void TryTransitionToLunas()
    {
        if (Status != TataRekeningStatusEnum.Finalized)
            return;

        foreach (var bill in _listTrsBill)
        {
            var totalFinalized = bill.ListFinalization.Sum(x => x.Nilai);
            var totalPaid = bill.ListPayment.Sum(x => x.Nilai);
            if (totalPaid < totalFinalized)
                return;
        }

        Status = TataRekeningStatusEnum.Lunas;
    }

    public void CommitVersionIncrement() => Version++;


}

/// <summary>
/// Finalization metadata recorded when financial responsibility is finalized.
/// </summary>
public record TataRekeningFinalizationType(string PetugasVerif, DateTime FinalizationDate)
{
    public static TataRekeningFinalizationType Default => new("-", new DateTime(3000, 1, 1));
}
