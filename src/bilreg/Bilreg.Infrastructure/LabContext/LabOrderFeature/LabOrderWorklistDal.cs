using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.LabContext.LabOrderFeature;

public class LabOrderWorklistDal : ILabOrderWorklistDal
{
    private static readonly DateTime VoidSentinel = new(3000, 1, 1);

    private readonly DatabaseOptions _opt;

    public LabOrderWorklistDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public IEnumerable<LabOrderWorklistView> List(LabOrderWorklistFilter filter)
    {
        var sql = """
            SELECT
                aa.OrderId, aa.OrderNo, aa.LabOrderStatus, aa.OrderSource,
                aa.PatientId, aa.PatientName, aa.Gender, aa.AgeAtOrder,
                aa.LastBillingReleaseStatus, aa.OwareStatus, aa.CrtDate, aa.BillingTindakanId,
                aa.Urgency, aa.DokterPerujukName,
                COALESCE(NULLIF(LTRIM(RTRIM(aa.LayananPerujukName)), ''), lyn.fs_nm_layanan, '') AS LayananPerujukName,
                aa.DeferredReason,
                (SELECT COUNT(*) FROM BILRG_LabOrderItem bb WHERE bb.OrderId = aa.OrderId) AS ItemCount,
                STUFF((
                    SELECT ', ' + bb.LabTestName
                    FROM BILRG_LabOrderItem bb
                    WHERE bb.OrderId = aa.OrderId
                    ORDER BY bb.ItemNo
                    FOR XML PATH(''), TYPE
                ).value('.', 'NVARCHAR(MAX)'), 1, 2, '') AS TestNamesCsv,
                rc.FilledItemCount,
                rc.TotalItemCount,
                rc.HasPendingMandatory
            FROM BILRG_LabOrder aa
            LEFT JOIN ta_layanan lyn ON aa.LayananPerujukId = lyn.fs_kd_layanan
            OUTER APPLY (
                SELECT
                    ISNULL(SUM(CASE WHEN ri.IsValueFilled = 1 THEN 1 ELSE 0 END), 0) AS FilledItemCount,
                    COUNT(ri.ItemNo) AS TotalItemCount,
                    CAST(ISNULL(MAX(CASE WHEN ri.IsMandatory = 1 AND ri.IsValueFilled = 0 THEN 1 ELSE 0 END), 0) AS BIT) AS HasPendingMandatory
                FROM BILRG_LabResultDocument rd
                INNER JOIN BILRG_LabResultItem ri ON ri.ResultDocumentId = rd.ResultDocumentId
                WHERE rd.OrderId = aa.OrderId
                  AND rd.IsCurrentVersion = 1
                  AND rd.VodDate = @VodDate
            ) rc
            WHERE aa.VodDate = @VodDate
              AND (@OrderSource IS NULL OR aa.OrderSource = @OrderSource)
            """;

        if (filter.LabOrderStatus.HasValue)
            sql += " AND aa.LabOrderStatus = @LabOrderStatus";

        if (filter.IsCitoOnly == true)
            sql += " AND aa.Urgency = 1";

        if (filter.Date1.HasValue && filter.Date2.HasValue)
            sql += " AND aa.CrtDate >= @Date1 AND aa.CrtDate < @Date2End";

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
            sql += """
                 AND (
                     aa.OrderNo LIKE @SearchTerm
                     OR aa.PatientName LIKE @SearchTerm
                     OR aa.PatientId LIKE @SearchTerm
                 )
                """;

        sql += " ORDER BY aa.Urgency DESC, aa.CrtDate DESC";

        var dp = new DynamicParameters();
        dp.AddParam("@VodDate", VoidSentinel, SqlDbType.DateTime);
        dp.AddParam("@OrderSource", filter.OrderSource, SqlDbType.Int);

        if (filter.LabOrderStatus.HasValue)
            dp.AddParam("@LabOrderStatus", filter.LabOrderStatus.Value, SqlDbType.Int);

        if (filter.Date1.HasValue && filter.Date2.HasValue)
        {
            dp.AddParam("@Date1", filter.Date1.Value.Date, SqlDbType.DateTime);
            dp.AddParam("@Date2End", filter.Date2.Value.Date.AddDays(1), SqlDbType.DateTime);
        }

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
            dp.AddParam("@SearchTerm", $"%{filter.SearchTerm.Trim()}%", SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        var rows = conn.Read<LabOrderWorklistRowDto>(sql, dp);
        return rows?.Select(ToView) ?? [];
    }

    private static LabOrderWorklistView ToView(LabOrderWorklistRowDto row)
    {
        IReadOnlyList<string>? testNames = null;
        if (!string.IsNullOrWhiteSpace(row.TestNamesCsv))
            testNames = row.TestNamesCsv.Split(", ", StringSplitOptions.RemoveEmptyEntries);

        return new LabOrderWorklistView(
            row.OrderId,
            row.OrderNo,
            row.LabOrderStatus,
            row.OrderSource,
            row.PatientId,
            row.PatientName,
            row.Gender,
            row.AgeAtOrder,
            row.ItemCount,
            row.LastBillingReleaseStatus,
            row.OwareStatus,
            row.CrtDate,
            row.BillingTindakanId,
            row.Urgency == 1,
            row.DokterPerujukName ?? string.Empty,
            row.LayananPerujukName ?? string.Empty,
            row.DeferredReason ?? string.Empty,
            testNames,
            row.FilledItemCount,
            row.TotalItemCount,
            row.HasPendingMandatory);
    }

    private sealed record LabOrderWorklistRowDto(
        string OrderId,
        string OrderNo,
        int LabOrderStatus,
        int OrderSource,
        string PatientId,
        string PatientName,
        string Gender,
        int AgeAtOrder,
        int LastBillingReleaseStatus,
        int OwareStatus,
        DateTime CrtDate,
        string BillingTindakanId,
        int Urgency,
        string DokterPerujukName,
        string LayananPerujukName,
        string DeferredReason,
        int ItemCount,
        string? TestNamesCsv,
        int FilledItemCount,
        int TotalItemCount,
        bool HasPendingMandatory)
    {
        public static LabOrderWorklistRowDto Default() => new LabOrderWorklistRowDto(
            string.Empty, string.Empty, 0, 0, string.Empty, string.Empty, string.Empty, 
            0, 0, 0, VoidSentinel, string.Empty, 0, string.Empty, string.Empty, string.Empty, 0, string.Empty,
            0, 0, false);
    };
}
