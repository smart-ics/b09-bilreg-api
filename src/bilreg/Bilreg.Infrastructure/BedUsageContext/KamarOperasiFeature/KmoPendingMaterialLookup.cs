using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;
using System.Data.SqlClient;

namespace Bilreg.Infrastructure.BedUsageContext.KamarOperasiFeature;

public sealed class KmoPendingMaterialLookup : IKmoPendingMaterialLookup
{
    private readonly DatabaseOptions _opt;

    public KmoPendingMaterialLookup(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public IReadOnlyList<KmoPendingMaterialRef> FindPendingMaterialsByRegIds(IReadOnlyCollection<string> regIds)
    {
        if (regIds is null || regIds.Count == 0)
            return [];

        const string sql = """
            SELECT DISTINCT
                m.OrderOpId,
                m.RegId,
                m.MaterialStatus
            FROM BILRG_OperativeProcedureMaterial m
            LEFT JOIN BILRG_OpCase c ON m.OrderOpId = c.OrderOpId
            WHERE m.RegId IN @RegIds
              AND m.MaterialStatus IN @PendingStatuses
              AND ISNULL(c.OrderOpState, 0) <> @CancelledState
            """;

        var dp = new DynamicParameters();
        dp.Add("@RegIds", regIds.ToArray());
        dp.Add("@PendingStatuses", new[]
        {
            KmoMaterialStatusDb.PendingMaterialFinalization,
            KmoMaterialStatusDb.Staged
        });
        dp.Add("@CancelledState", (int)OpCaseStateEnum.Cancelled);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<KmoPendingMaterialRef>(sql, dp).ToList();
    }
}
