using System.Data;
using System.Data.SqlClient;
using Ardalis.GuardClauses;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.LabContext.LabOrderFeature;

public class LabOrderItemEmrLabelUpdater : ILabOrderItemEmrLabelUpdater
{
    private readonly DatabaseOptions _opt;

    public LabOrderItemEmrLabelUpdater(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    private static string SafeTruncate(string? val, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(val)) return string.Empty;
        return val.Length > maxLen ? val[..maxLen] : val;
    }

    public void UpdateEmrLabelId(string orderId, int itemNo, string emrLabelId)
    {
        Guard.Against.NullOrWhiteSpace(orderId, nameof(orderId));
        Guard.Against.NegativeOrZero(itemNo, nameof(itemNo));
        Guard.Against.NullOrWhiteSpace(emrLabelId, nameof(emrLabelId));

        const string sql = """
            UPDATE BILRG_LabOrderItem
            SET EmrLabelId = @EmrLabelId
            WHERE OrderId = @OrderId
              AND ItemNo = @ItemNo
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@OrderId", SafeTruncate(orderId, 12), SqlDbType.VarChar);
        dp.AddParam("@ItemNo", itemNo, SqlDbType.Int);
        dp.AddParam("@EmrLabelId", SafeTruncate(emrLabelId, 30), SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }
}
