using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.PaymentContext.KasirFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;

namespace Bilreg.Infrastructure.PaymentContext.KasirFeature;

public class KasirReceiptContextDal : IKasirReceiptContextDal
{
    private readonly DatabaseOptions _opt;

    public KasirReceiptContextDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public string GetNamaLoket(string loketId)
    {
        if (string.IsNullOrWhiteSpace(loketId))
            return string.Empty;

        const string sql = """
            SELECT TOP 1 RTRIM(NamaLoket)
            FROM BILRG_LoketKasir WITH (NOLOCK)
            WHERE LoketId = @LoketId
            """;

        var dp = new DynamicParameters();
        dp.Add("@LoketId", loketId.Trim(), DbType.String);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        var result = conn.ExecuteScalar<string?>(sql, dp);
        return string.IsNullOrWhiteSpace(result) ? string.Empty : result.Trim();
    }

    public string GetNamaShift(string kodeShift)
    {
        if (string.IsNullOrWhiteSpace(kodeShift))
            return string.Empty;

        const string sql = """
            SELECT TOP 1 RTRIM(NamaShift)
            FROM BILRG_Shift WITH (NOLOCK)
            WHERE KodeShift = @KodeShift
            """;

        var dp = new DynamicParameters();
        dp.Add("@KodeShift", kodeShift.Trim(), DbType.String);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        var result = conn.ExecuteScalar<string?>(sql, dp);
        return string.IsNullOrWhiteSpace(result) ? string.Empty : result.Trim();
    }

    public string GetPenjaminName(string regId)
    {
        if (string.IsNullOrWhiteSpace(regId))
            return string.Empty;

        const string sql = """
            SELECT TOP 1 ISNULL(NULLIF(RTRIM(tj.fs_nm_tipe_jaminan), ''), 'UMUM/MANDIRI')
            FROM ta_registrasi reg WITH (NOLOCK)
            LEFT JOIN ta_tipe_jaminan tj WITH (NOLOCK) ON reg.fs_kd_tipe_jaminan = tj.fs_kd_tipe_jaminan
            WHERE reg.fs_kd_reg = @RegId
            """;

        var dp = new DynamicParameters();
        dp.Add("@RegId", regId.Trim(), DbType.String);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        var result = conn.ExecuteScalar<string?>(sql, dp);
        return string.IsNullOrWhiteSpace(result) ? "UMUM/MANDIRI" : result.Trim();
    }
}
