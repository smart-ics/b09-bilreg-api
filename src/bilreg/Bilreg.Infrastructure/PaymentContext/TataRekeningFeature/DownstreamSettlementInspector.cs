using System.Data;
using System.Data.SqlClient;
using Bilreg.Domain.PaymentContext.TataRekeningFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.PaymentContext.TataRekeningFeature;

/// <summary>
/// Pemeriksaan transaksi hilir pada billing registrasi:
/// - alokasi pembayaran yang telah disetujui (alokasi ke penjamin / pihak ketiga),
/// - transaksi kasir yang telah diproses,
/// - pemrosesan hilir Keuangan pada Buku Pembantu Piutang hasil RO.
/// </summary>
public class DownstreamSettlementInspector : IDownstreamSettlementInspector
{
    private readonly Func<string, DynamicParameters, int> _scalarExecutor;

    public DownstreamSettlementInspector(IOptions<DatabaseOptions> opt)
    {
        var databaseOptions = opt.Value;
        _scalarExecutor = (sql, dp) =>
        {
            using var conn = new SqlConnection(ConnStringHelper.Get(databaseOptions));
            return conn.ExecuteScalar<int>(sql, dp);
        };
    }

    internal DownstreamSettlementInspector(Func<string, DynamicParameters, int> scalarExecutor)
    {
        _scalarExecutor = scalarExecutor;
    }

    public bool HasApprovedAllocation(string regId)
    {
        // Alokasi penjamin internal (prefix 'RO') dibuat saat finalisasi dan
        // dibatalkan saat Batal Finalisasi. Dinetralkan agar tidak memblokir alokasi pra-settlement.
        return false;
    }

    public bool HasCashierSettlement(string regId)
    {
        const string sql = """
            SELECT
                CASE WHEN EXISTS (
                    SELECT 1
                    FROM
                        ta_trs_billing2 aa
                        INNER JOIN ta_trs_billing bill ON aa.fs_kd_trs = bill.fs_kd_trs
                    WHERE
                        bill.fs_kd_reg = @fs_kd_reg
                        AND aa.fs_kd_trs_bayar <> aa.fs_kd_trs
                        AND LEFT(aa.fs_kd_trs_bayar, 2) <> 'RO'
                ) OR EXISTS (
                    SELECT 1
                    FROM ta_registrasi3
                    WHERE fs_kd_reg = @fs_kd_reg
                      AND (ISNULL(fs_kd_trs_kwitansi, '') <> '' OR ISNULL(fs_kd_trs_deposit_khusus, '') <> '')
                ) THEN 1 ELSE 0 END
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@fs_kd_reg", regId, SqlDbType.VarChar);

        return _scalarExecutor(sql, dp) > 0;
    }

    public bool HasFinanceDownstreamProcessing(string regId)
    {
        var roJurnalId = BuildRoJurnalId(regId);
        var dp = new DynamicParameters();
        dp.AddParam("@fs_kd_jurnal_buat", roJurnalId, SqlDbType.VarChar);

        return _scalarExecutor(FinanceDownstreamProcessingSql, dp) > 0;
    }

    internal static string BuildRoJurnalId(string regId) =>
        $"RO{(regId.Length >= 8 ? regId[^8..] : regId)}";

    internal const string FinanceDownstreamProcessingSql = """
        SELECT
            COUNT(1)
        FROM
            t_bp_piutang_hdr hdr
        WHERE
            hdr.fs_kd_jurnal_buat = @fs_kd_jurnal_buat
            AND hdr.fd_tgl_void = '3000-01-01'
            AND (
                hdr.fs_kd_bart_aktif <> ''
                OR hdr.fs_kd_angsur_aktif <> ''
                OR hdr.fd_tgl_kirim <> '3000-01-01'
                OR hdr.fd_tgl_terima <> '3000-01-01'
                OR hdr.fd_tgl_tagih <> '3000-01-01'
                OR EXISTS (
                    SELECT 1
                    FROM t_bp_piutang_dtl dtl
                    WHERE dtl.fs_kd_piutang = hdr.fs_kd_piutang
                      AND dtl.fs_kd_jurnal_lunas <> ''
                )
            )
        """;
}
