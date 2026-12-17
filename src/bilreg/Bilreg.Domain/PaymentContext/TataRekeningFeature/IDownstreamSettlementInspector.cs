namespace Bilreg.Domain.PaymentContext.TataRekeningFeature;

/// <summary>
/// Port untuk memeriksa transaksi hilir (alokasi pembayaran disetujui, settlement kasir,
/// dan pemrosesan hilir Keuangan pada Buku Pembantu Piutang) pada satu registrasi
/// sebelum pembatalan finalisasi diizinkan.
/// </summary>
public interface IDownstreamSettlementInspector
{
    /// <summary>
    /// True bila alokasi pembayaran hilir telah disetujui, misal alokasi ke penjamin.
    /// </summary>
    bool HasApprovedAllocation(string regId);

    /// <summary>
    /// True bila transaksi kasir telah diproses untuk registrasi tersebut.
    /// </summary>
    bool HasCashierSettlement(string regId);

    /// <summary>
    /// True bila Buku Pembantu Piutang hasil Jurnal Registrasi Keluar (RO)
    /// telah diproses lebih lanjut oleh bagian Keuangan/Penagihan.
    /// </summary>
    bool HasFinanceDownstreamProcessing(string regId) => false;
}
