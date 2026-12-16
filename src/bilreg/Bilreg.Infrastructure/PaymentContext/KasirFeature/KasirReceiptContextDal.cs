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

    public IReadOnlyDictionary<string, KasirRegContextDto> GetRegContexts(IEnumerable<string> regIds)
    {
        const int batchSize = 500;

        var distinctRegIds = (regIds ?? Enumerable.Empty<string>())
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var result = new Dictionary<string, KasirRegContextDto>(StringComparer.OrdinalIgnoreCase);
        if (distinctRegIds.Count == 0)
            return result;

        const string sql = """
            SELECT
                RTRIM(reg.fs_kd_reg) AS RegId,
                ISNULL(RTRIM(lay.fs_nm_layanan), '') AS LayananName,
                ISNULL(NULLIF(RTRIM(tj.fs_nm_tipe_jaminan), ''), 'UMUM/MANDIRI') AS TipeJaminanName
            FROM ta_registrasi reg WITH (NOLOCK)
            LEFT JOIN ta_layanan lay WITH (NOLOCK) ON reg.fs_kd_layanan = lay.fs_kd_layanan
            LEFT JOIN ta_tipe_jaminan tj WITH (NOLOCK) ON reg.fs_kd_tipe_jaminan = tj.fs_kd_tipe_jaminan
            WHERE reg.fs_kd_reg IN @RegIds
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        foreach (var chunk in distinctRegIds.Chunk(batchSize))
        {
            var rows = conn.Query<KasirRegContextDto>(sql, new { RegIds = chunk });
            foreach (var row in rows)
            {
                if (string.IsNullOrWhiteSpace(row.RegId))
                    continue;

                var regId = row.RegId.Trim();
                result[regId] = new KasirRegContextDto(
                    RegId: regId,
                    LayananName: row.LayananName?.Trim() ?? string.Empty,
                    TipeJaminanName: string.IsNullOrWhiteSpace(row.TipeJaminanName)
                        ? "UMUM/MANDIRI"
                        : row.TipeJaminanName.Trim());
            }
        }

        return result;
    }
}
