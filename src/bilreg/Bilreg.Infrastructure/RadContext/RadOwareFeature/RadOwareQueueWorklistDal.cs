using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.RadContext.RadOwareFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.RadContext.RadOwareFeature;

public class RadOwareQueueWorklistDal : IRadOwareQueueWorklistDal
{
    private readonly DatabaseOptions _opt;

    public RadOwareQueueWorklistDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public IEnumerable<RadOwareQueueWorklistView> List(RadOwareQueueWorklistFilter filter)
    {
        var sql = """
            SELECT
                aa.QueueId,
                aa.OrderId,
                aa.OrderNo,
                aa.AccessionNo,
                aa.PatientName,
                aa.Modality,
                aa.QueueStatus,
                aa.RetryCount,
                aa.LastError,
                aa.CrtDate,
                aa.ProcessedDate
            FROM BILRG_RadOwareOutboundQueue aa
            WHERE 1 = 1
            """;

        if (filter.QueueStatus.HasValue)
            sql += " AND aa.QueueStatus = @QueueStatus";

        if (filter.Date1.HasValue && filter.Date2.HasValue)
            sql += " AND aa.CrtDate >= @Date1 AND aa.CrtDate < @Date2End";

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
            sql += " AND (aa.OrderNo LIKE @SearchTerm OR aa.PatientName LIKE @SearchTerm OR aa.AccessionNo LIKE @SearchTerm)";

        sql += " ORDER BY aa.CrtDate DESC";

        var dp = new DynamicParameters();

        if (filter.QueueStatus.HasValue)
            dp.AddParam("@QueueStatus", filter.QueueStatus.Value, SqlDbType.Int);

        if (filter.Date1.HasValue && filter.Date2.HasValue)
        {
            dp.AddParam("@Date1", filter.Date1.Value, SqlDbType.DateTime);
            dp.AddParam("@Date2End", filter.Date2.Value.Date.AddDays(1), SqlDbType.DateTime);
        }

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
            dp.AddParam("@SearchTerm", $"%{filter.SearchTerm.Trim()}%", SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<RadOwareQueueWorklistView>(sql, dp).ToList();
    }
}
