using System.Data;
using System.Data.SqlClient;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.BedUsageContext.KamarOperasiFeature;

public interface IOperationMaterialStagingDal
{
    OperationMaterialStagingDto? GetHeaderByOrderOpId(string orderOpId);
    IReadOnlyList<OperationMaterialLineDto> ListLines(string materialId);
    void Save(OperationMaterialStagingDto header, IReadOnlyList<OperationMaterialLineDto> lines);
    void Save(OperationMaterialStagingDto header, IReadOnlyList<OperationMaterialLineDto> lines, long expectedVersion)
        => Save(header, lines);
}

public sealed class OperationMaterialStagingDal : IOperationMaterialStagingDal
{
    private readonly string _connString;

    public OperationMaterialStagingDal(IOptions<DatabaseOptions> opt)
        : this(ConnStringHelper.Get(opt.Value))
    {
    }

    internal OperationMaterialStagingDal(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("Connection string cannot be empty.", nameof(connectionString));
        _connString = connectionString;
    }

    public OperationMaterialStagingDto? GetHeaderByOrderOpId(string orderOpId)
    {
        const string sql = """
            SELECT TOP 1
                MaterialId, OrderOpId, RegId, ProsedurId,
                MaterialStatus, MaterialVersion, FinalizedAt,
                FinalizedBy, PendingDueAt, OverrideReason
            FROM BILRG_OperativeProcedureMaterial
            WHERE OrderOpId = @OrderOpId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@OrderOpId", orderOpId, SqlDbType.VarChar);

        using var conn = new SqlConnection(_connString);
        return conn.QueryFirstOrDefault<OperationMaterialStagingDto>(sql, dp);
    }

    public IReadOnlyList<OperationMaterialLineDto> ListLines(string materialId)
    {
        const string sql = """
            SELECT
                MaterialLineId, MaterialId, LineType, MaterialType, BrgId, Quantity,
                CostClassification, SourceServiceId, PhysicalNoBatch, PhysicalTglEd,
                StockBatchId, TargetStockLayer, PostingReference, ReversalReference,
                LineVersion, IsPosted
            FROM BILRG_OperativeProcedureMaterialLine
            WHERE MaterialId = @MaterialId
            ORDER BY LineVersion, MaterialLineId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@MaterialId", materialId, SqlDbType.VarChar);

        using var conn = new SqlConnection(_connString);
        return conn.Query<OperationMaterialLineDto>(sql, dp).ToList();
    }

    public void Save(OperationMaterialStagingDto header, IReadOnlyList<OperationMaterialLineDto> lines)
        => Save(header, lines, expectedVersion: -1);

    public void Save(OperationMaterialStagingDto header, IReadOnlyList<OperationMaterialLineDto> lines, long expectedVersion)
    {
        using var conn = new SqlConnection(_connString);
        conn.Open();

        const string upsertHeaderSql = """
            IF EXISTS (SELECT 1 FROM BILRG_OperativeProcedureMaterial WHERE MaterialId = @MaterialId)
            BEGIN
                UPDATE BILRG_OperativeProcedureMaterial
                SET RegId = @RegId,
                    ProsedurId = @ProsedurId,
                    MaterialStatus = @MaterialStatus,
                    MaterialVersion = @MaterialVersion,
                    FinalizedAt = @FinalizedAt,
                    FinalizedBy = @FinalizedBy,
                    PendingDueAt = @PendingDueAt,
                    OverrideReason = @OverrideReason,
                    UpdatedAt = GETDATE()
                WHERE MaterialId = @MaterialId
                  AND (@ExpectedVersion < 0 OR MaterialVersion = @ExpectedVersion)
            END
            ELSE
            BEGIN
                INSERT INTO BILRG_OperativeProcedureMaterial(
                    MaterialId, OrderOpId, RegId, ProsedurId,
                    MaterialStatus, MaterialVersion, FinalizedAt,
                    FinalizedBy, PendingDueAt, OverrideReason)
                VALUES(
                    @MaterialId, @OrderOpId, @RegId, @ProsedurId,
                    @MaterialStatus, @MaterialVersion, @FinalizedAt,
                    @FinalizedBy, @PendingDueAt, @OverrideReason)
            END
            """;

        var hdp = new DynamicParameters();
        hdp.AddParam("@MaterialId", header.MaterialId, SqlDbType.VarChar);
        hdp.AddParam("@OrderOpId", header.OrderOpId, SqlDbType.VarChar);
        hdp.AddParam("@RegId", header.RegId, SqlDbType.VarChar);
        hdp.AddParam("@ProsedurId", header.ProsedurId, SqlDbType.VarChar);
        hdp.AddParam("@MaterialStatus", header.MaterialStatus, SqlDbType.VarChar);
        hdp.AddParam("@MaterialVersion", header.MaterialVersion, SqlDbType.BigInt);
        hdp.AddParam("@ExpectedVersion", expectedVersion, SqlDbType.BigInt);
        hdp.AddParam("@FinalizedAt", header.FinalizedAt == default ? new DateTime(3000, 1, 1) : header.FinalizedAt, SqlDbType.DateTime);
        hdp.AddParam("@FinalizedBy", header.FinalizedBy ?? string.Empty, SqlDbType.VarChar);
        hdp.AddParam("@PendingDueAt", header.PendingDueAt == default ? new DateTime(3000, 1, 1) : header.PendingDueAt, SqlDbType.DateTime);
        hdp.AddParam("@OverrideReason", header.OverrideReason ?? string.Empty, SqlDbType.VarChar);
        var affected = conn.Execute(upsertHeaderSql, hdp);
        if (affected == 0 && expectedVersion >= 0)
        {
            throw new KmoBusinessException(
                "KMO_CONCURRENCY_CONFLICT",
                $"Konflik konkurensi pada material staging '{header.MaterialId}'. Versi yang diharapkan {expectedVersion} sudah berubah.",
                409,
                new { materialId = header.MaterialId, expectedVersion });
        }

        // Remove only mutable unposted, non-reversed draft lines; keep posted/reversed audit lines immutable
        const string deleteDraftLinesSql = """
            DELETE FROM BILRG_OperativeProcedureMaterialLine
            WHERE MaterialId = @MaterialId
              AND IsPosted = 0
              AND PostingReference = ''
              AND ReversalReference = ''
            """;
        var delDp = new DynamicParameters();
        delDp.AddParam("@MaterialId", header.MaterialId, SqlDbType.VarChar);
        conn.Execute(deleteDraftLinesSql, delDp);

        const string upsertLineSql = """
            IF EXISTS (SELECT 1 FROM BILRG_OperativeProcedureMaterialLine WHERE MaterialLineId = @MaterialLineId)
            BEGIN
                UPDATE BILRG_OperativeProcedureMaterialLine
                SET TargetStockLayer = CASE WHEN TargetStockLayer = '' THEN @TargetStockLayer ELSE TargetStockLayer END,
                    PostingReference = CASE WHEN PostingReference = '' THEN @PostingReference ELSE PostingReference END,
                    ReversalReference = CASE WHEN ReversalReference = '' THEN @ReversalReference ELSE ReversalReference END,
                    StockBatchId = CASE WHEN StockBatchId = '' THEN @StockBatchId ELSE StockBatchId END,
                    LineVersion = @LineVersion,
                    IsPosted = @IsPosted
                WHERE MaterialLineId = @MaterialLineId
            END
            ELSE
            BEGIN
                INSERT INTO BILRG_OperativeProcedureMaterialLine(
                    MaterialLineId, MaterialId, LineType, MaterialType, BrgId, Quantity,
                    CostClassification, SourceServiceId, PhysicalNoBatch, PhysicalTglEd,
                    StockBatchId, TargetStockLayer, PostingReference, ReversalReference,
                    LineVersion, IsPosted)
                VALUES(
                    @MaterialLineId, @MaterialId, @LineType, @MaterialType, @BrgId, @Quantity,
                    @CostClassification, @SourceServiceId, @PhysicalNoBatch, @PhysicalTglEd,
                    @StockBatchId, @TargetStockLayer, @PostingReference, @ReversalReference,
                    @LineVersion, @IsPosted)
            END
            """;

        foreach (var line in lines)
        {
            var ldp = new DynamicParameters();
            ldp.AddParam("@MaterialLineId", line.MaterialLineId, SqlDbType.VarChar);
            ldp.AddParam("@MaterialId", line.MaterialId, SqlDbType.VarChar);
            ldp.AddParam("@LineType", line.LineType, SqlDbType.VarChar);
            ldp.AddParam("@MaterialType", string.IsNullOrWhiteSpace(line.MaterialType) ? "BMHP" : line.MaterialType, SqlDbType.VarChar);
            ldp.AddParam("@BrgId", line.BrgId ?? string.Empty, SqlDbType.VarChar);
            ldp.AddParam("@Quantity", line.Quantity, SqlDbType.Decimal);
            ldp.AddParam("@CostClassification", line.CostClassification ?? "BIAYA_RS", SqlDbType.VarChar);
            ldp.AddParam("@SourceServiceId", line.SourceServiceId ?? string.Empty, SqlDbType.VarChar);
            ldp.AddParam("@PhysicalNoBatch", line.PhysicalNoBatch ?? string.Empty, SqlDbType.VarChar);
            ldp.AddParam("@PhysicalTglEd", line.PhysicalTglEd == default ? new DateTime(3000, 1, 1) : line.PhysicalTglEd, SqlDbType.DateTime);
            ldp.AddParam("@StockBatchId", line.StockBatchId ?? string.Empty, SqlDbType.VarChar);
            ldp.AddParam("@TargetStockLayer", line.TargetStockLayer ?? string.Empty, SqlDbType.VarChar);
            ldp.AddParam("@PostingReference", line.PostingReference ?? string.Empty, SqlDbType.VarChar);
            ldp.AddParam("@ReversalReference", line.ReversalReference ?? string.Empty, SqlDbType.VarChar);
            ldp.AddParam("@LineVersion", line.LineVersion, SqlDbType.BigInt);
            ldp.AddParam("@IsPosted", line.IsPosted, SqlDbType.Bit);
            conn.Execute(upsertLineSql, ldp);
        }
    }
}
