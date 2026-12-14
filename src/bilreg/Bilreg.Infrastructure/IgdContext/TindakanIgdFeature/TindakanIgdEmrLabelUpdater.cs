using System.Data;
using System.Data.SqlClient;
using Ardalis.GuardClauses;
using Bilreg.Application.IgdContext.TindakanIgdFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.IgdContext.TindakanIgdFeature;

public class TindakanIgdEmrLabelUpdater : ITindakanIgdEmrLabelUpdater
{
    private readonly DatabaseOptions _opt;

    public TindakanIgdEmrLabelUpdater(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    private static string SafeTruncate(string? val, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(val)) return string.Empty;
        return val.Length > maxLen ? val[..maxLen] : val;
    }

    public string? GetEmrLabelId(string tindakanIgdId)
    {
        Guard.Against.NullOrWhiteSpace(tindakanIgdId, nameof(tindakanIgdId));

        const string sql = """
            SELECT EmrLabelId
            FROM BILRG_TindakanIgd
            WHERE TindakanIgdId = @TindakanIgdId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@TindakanIgdId", SafeTruncate(tindakanIgdId, 12), SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        var result = conn.QueryFirstOrDefault<string?>(sql, dp);
        return string.IsNullOrWhiteSpace(result) ? null : result.Trim();
    }

    public bool TryUpdateEmrLabelIdIfExists(string tindakanIgdId, string emrLabelId)
    {
        Guard.Against.NullOrWhiteSpace(tindakanIgdId, nameof(tindakanIgdId));
        Guard.Against.NullOrWhiteSpace(emrLabelId, nameof(emrLabelId));

        const string sql = """
            UPDATE BILRG_TindakanIgd
            SET EmrLabelId = @EmrLabelId
            WHERE TindakanIgdId = @TindakanIgdId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@TindakanIgdId", SafeTruncate(tindakanIgdId, 12), SqlDbType.VarChar);
        dp.AddParam("@EmrLabelId", SafeTruncate(emrLabelId, 30), SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        var rowsAffected = conn.Execute(sql, dp);
        return rowsAffected > 0;
    }
}
