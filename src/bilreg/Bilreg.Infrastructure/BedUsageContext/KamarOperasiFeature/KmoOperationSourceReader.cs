using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.BedUsageContext.KamarOperasiFeature;

public sealed class KmoOperationSourceReader : IKmoOperationSourceReader
{
    private readonly DatabaseOptions _opt;

    public KmoOperationSourceReader(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public IReadOnlyList<KmoCockpitCaseSource> ListCockpitSourceCases(
        DateOnly businessDate,
        bool includeOvernight,
        bool includePendingMaterial)
    {
        const string sql = """
            SELECT
                aa.OrderOpId,
                ISNULL(aa.RegId, '') AS RegId,
                ISNULL(aa.PasienId, '') AS PasienId,
                ISNULL(bb.fs_nm_pasien, '') AS PatientName,
                ISNULL(NULLIF(dd.NamaOperasi, ''), ISNULL(aa.NamaOperasi, '')) AS NamaOperasi,
                ISNULL(dd.DokterPengorderId, '') AS DokterPengorderId,
                ISNULL(ff.fs_nm_peg, '') AS DokterPengorderName,
                ISNULL(dd.DokterOperatorId, '') AS DokterOperatorId,
                ISNULL(hh.fs_nm_peg, '') AS DokterOperatorName,
                ISNULL(aa.ScheduleOpId, '') AS ScheduleOpId,
                aa.OrderDate,
                ISNULL(dd.PreferedDate, aa.OrderDate) AS PreferedDate,
                ISNULL(aa.ScheduledDate, '3000-01-01') AS ScheduledDate,
                ISNULL(aa.StartedDate, '3000-01-01') AS StartedDate,
                ISNULL(aa.FinishedDate, '3000-01-01') AS FinishedDate,
                ISNULL(aa.DischargedDate, '3000-01-01') AS DischargedDate,
                ISNULL(aa.RoomInDate, '3000-01-01') AS RoomInDate,
                ISNULL(aa.RoomOutDate, '3000-01-01') AS RoomOutDate,
                aa.OrderOpState,
                ISNULL(dd.UrgencyLevel, 0) AS UrgencyLevel,
                ISNULL(aa.StatusMaterialUsage, 'NO_MATERIAL') AS StatusMaterialUsage,
                ISNULL(aa.StatusBilling, 'PENDING') AS StatusBilling,
                ISNULL(aa.StatusEmr, 'NOT_STARTED') AS StatusEmr,
                ISNULL(aa.WhoChecklistJson, '') AS WhoChecklistJson,
                ISNULL(aa.EmrReferenceId, '') AS EmrReferenceId,
                ISNULL(mm.MaterialId, '') AS MaterialId,
                ISNULL(mm.MaterialStatus, '') AS MaterialStatus,
                ISNULL(mm.MaterialVersion, 0) AS MaterialVersion,
                ISNULL(mm.PendingDueAt, '3000-01-01') AS PendingDueAt,
                ISNULL(mm.FinalizedAt, '3000-01-01') AS FinalizedAt,
                ISNULL(mm.OverrideReason, '') AS OverrideReason
            FROM BILRG_OpCase aa
            LEFT JOIN tc_mr bb ON aa.PasienId = bb.fs_mr
            LEFT JOIN BILRG_OrderOp dd ON aa.OrderOpId = dd.OrderOpId
            LEFT JOIN td_peg ff ON dd.DokterPengorderId = ff.fs_kd_peg
            LEFT JOIN td_peg hh ON dd.DokterOperatorId = hh.fs_kd_peg
            LEFT JOIN BILRG_OperativeProcedureMaterial mm ON aa.OrderOpId = mm.OrderOpId
            WHERE
                (
                    CAST(ISNULL(NULLIF(aa.ScheduledDate, '3000-01-01'), ISNULL(dd.PreferedDate, aa.OrderDate)) AS DATE) = @BusinessDate
                    OR CAST(aa.OrderDate AS DATE) = @BusinessDate
                    OR (aa.RoomInDate < '3000-01-01' AND CAST(aa.RoomInDate AS DATE) = @BusinessDate)
                )
                OR (
                    @IncludeOvernight = 1
                    AND aa.OrderOpState IN (3, 4)
                    AND CAST(ISNULL(NULLIF(aa.RoomInDate, '3000-01-01'), ISNULL(NULLIF(aa.ScheduledDate, '3000-01-01'), aa.OrderDate)) AS DATE) < @BusinessDate
                )
                OR (
                    @IncludePendingMaterial = 1
                    AND UPPER(ISNULL(NULLIF(mm.MaterialStatus, ''), ISNULL(aa.StatusMaterialUsage, ''))) = 'PENDING_MATERIAL_FINALIZATION'
                )
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@BusinessDate", businessDate.ToDateTime(TimeOnly.MinValue), SqlDbType.DateTime);
        dp.AddParam("@IncludeOvernight", includeOvernight ? 1 : 0, SqlDbType.Int);
        dp.AddParam("@IncludePendingMaterial", includePendingMaterial ? 1 : 0, SqlDbType.Int);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<KmoCockpitCaseSource>(sql, dp)?.ToList() ?? [];
    }

    public KmoMaterialStagingSource? GetMaterialStaging(string orderOpId)
    {
        const string headerSql = """
            SELECT
                MaterialId,
                OrderOpId,
                ISNULL(RegId, '') AS RegId,
                ISNULL(ProsedurId, '') AS ProsedurId,
                ISNULL(MaterialStatus, 'NO_MATERIAL') AS MaterialStatus,
                ISNULL(MaterialVersion, 0) AS MaterialVersion,
                ISNULL(FinalizedAt, '3000-01-01') AS FinalizedAt,
                ISNULL(FinalizedBy, '') AS FinalizedBy,
                ISNULL(PendingDueAt, '3000-01-01') AS PendingDueAt,
                ISNULL(OverrideReason, '') AS OverrideReason
            FROM BILRG_OperativeProcedureMaterial
            WHERE OrderOpId = @OrderOpId
            """;

        const string linesSql = """
            SELECT
                MaterialLineId,
                MaterialId,
                ISNULL(LineType, 'INVENTORY') AS LineType,
                ISNULL(BrgId, '') AS BrgId,
                ISNULL(Quantity, 0) AS Quantity,
                ISNULL(CostClassification, 'BIAYA_RS') AS CostClassification,
                ISNULL(SourceServiceId, '') AS SourceServiceId,
                ISNULL(PhysicalNoBatch, '') AS PhysicalNoBatch,
                ISNULL(PhysicalTglEd, '3000-01-01') AS PhysicalTglEd,
                ISNULL(StockBatchId, '') AS StockBatchId,
                ISNULL(TargetStockLayer, '') AS TargetStockLayer,
                ISNULL(PostingReference, '') AS PostingReference,
                ISNULL(ReversalReference, '') AS ReversalReference,
                ISNULL(LineVersion, 0) AS LineVersion,
                ISNULL(IsPosted, 0) AS IsPosted
            FROM BILRG_OperativeProcedureMaterialLine
            WHERE MaterialId = @MaterialId
            ORDER BY MaterialLineId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@OrderOpId", orderOpId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        var header = conn.ReadSingle<KmoMaterialStagingHeaderSource>(headerSql, dp);
        if (header is null)
            return null;

        var lineParams = new DynamicParameters();
        lineParams.AddParam("@MaterialId", header.MaterialId, SqlDbType.VarChar);
        var lines = conn.Read<KmoMaterialStagingLineSource>(linesSql, lineParams)?.ToList() ?? [];

        return new KmoMaterialStagingSource(header, lines);
    }
}
