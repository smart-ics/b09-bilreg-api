using System.Data;
using System.Data.SqlClient;
using Ardalis.GuardClauses;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.ChargeContext.TindakanFeature;

public class TindakanEmrLabelUpdater : ITindakanEmrLabelUpdater
{
    private readonly DatabaseOptions _opt;

    public TindakanEmrLabelUpdater(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    private static string SafeTruncate(string? val, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(val)) return string.Empty;
        return val.Length > maxLen ? val[..maxLen] : val;
    }

    public void UpdateEmrLabelId(string tindakanId, string emrLabelId)
    {
        Guard.Against.NullOrWhiteSpace(tindakanId, nameof(tindakanId));
        Guard.Against.NullOrWhiteSpace(emrLabelId, nameof(emrLabelId));

        const string sql = """
            UPDATE BILRG_Tindakan
            SET EmrLabelId = @EmrLabelId
            WHERE TindakanId = @TindakanId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@TindakanId", SafeTruncate(tindakanId, 26), SqlDbType.VarChar);
        dp.AddParam("@EmrLabelId", SafeTruncate(emrLabelId, 30), SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }
}
