using System.Data;
using System.Data.SqlClient;
using Ardalis.GuardClauses;
using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.LabContext.LabResultFeature;

public class LabResultEmrLabelUpdater : ILabResultEmrLabelUpdater
{
    private readonly DatabaseOptions _opt;

    public LabResultEmrLabelUpdater(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    private static string SafeTruncate(string? val, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(val)) return string.Empty;
        return val.Length > maxLen ? val[..maxLen] : val;
    }

    public void UpdateEmrLabelIdByBillingTindakanId(string billingTindakanId, string emrLabelId)
    {
        Guard.Against.NullOrWhiteSpace(billingTindakanId, nameof(billingTindakanId));
        Guard.Against.NullOrWhiteSpace(emrLabelId, nameof(emrLabelId));

        const string sql = """
            UPDATE doc
            SET doc.EmrLabelId = @EmrLabelId
            FROM BILRG_LabResultDocument doc
            INNER JOIN BILRG_LabOrder ord ON ord.OrderId = doc.OrderId
            WHERE ord.BillingTindakanId = @BillingTindakanId
              AND doc.IsCurrentVersion = 1
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@BillingTindakanId", SafeTruncate(billingTindakanId, 12), SqlDbType.VarChar);
        dp.AddParam("@EmrLabelId", SafeTruncate(emrLabelId, 30), SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }
}
