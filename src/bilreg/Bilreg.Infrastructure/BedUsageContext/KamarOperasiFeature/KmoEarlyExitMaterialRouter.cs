using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.BedUsageContext.KamarOperasiFeature;

public sealed class KmoEarlyExitMaterialRouter : IKmoEarlyExitMaterialRouter
{
    private readonly DatabaseOptions _opt;

    public KmoEarlyExitMaterialRouter(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void RouteOpenedSterileMaterialToRsCost(
        OpCaseModel opCase,
        IReadOnlyList<KmoMaterialLine> openedSterileMaterials,
        string actorId)
    {
        if (openedSterileMaterials.Count == 0)
            return;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Open();

        const string findHeaderSql = """
            SELECT TOP 1 MaterialId
            FROM BILRG_OperativeProcedureMaterial
            WHERE OrderOpId = @OrderOpId
            """;
        var headerDp = new DynamicParameters();
        headerDp.AddParam("@OrderOpId", opCase.OrderOpId, SqlDbType.VarChar);
        var materialId = conn.QueryFirstOrDefault<string>(findHeaderSql, headerDp);

        if (string.IsNullOrWhiteSpace(materialId))
        {
            materialId = Ulid.NewUlid().ToString();
            const string insertHeaderSql = """
                INSERT INTO BILRG_OperativeProcedureMaterial(
                    MaterialId, OrderOpId, RegId, ProsedurId, MaterialStatus, MaterialVersion)
                VALUES(
                    @MaterialId, @OrderOpId, @RegId, @ProsedurId, 'STAGED', 1)
                """;
            var insDp = new DynamicParameters();
            insDp.AddParam("@MaterialId", materialId, SqlDbType.VarChar);
            insDp.AddParam("@OrderOpId", opCase.OrderOpId, SqlDbType.VarChar);
            insDp.AddParam("@RegId", opCase.Reg.RegId, SqlDbType.VarChar);
            insDp.AddParam("@ProsedurId", opCase.OrderOpId, SqlDbType.VarChar);
            conn.Execute(insertHeaderSql, insDp);
        }

        foreach (var line in openedSterileMaterials)
        {
            var lineId = string.IsNullOrWhiteSpace(line.LineId) ? Ulid.NewUlid().ToString() : line.LineId;
            const string upsertLineSql = """
                IF EXISTS (SELECT 1 FROM BILRG_OperativeProcedureMaterialLine WHERE MaterialLineId = @MaterialLineId)
                BEGIN
                    UPDATE BILRG_OperativeProcedureMaterialLine
                    SET CostClassification = 'BIAYA_RS',
                        LineVersion = LineVersion + 1
                    WHERE MaterialLineId = @MaterialLineId AND IsPosted = 0
                END
                ELSE
                BEGIN
                    INSERT INTO BILRG_OperativeProcedureMaterialLine(
                        MaterialLineId, MaterialId, LineType, BrgId, Quantity,
                        CostClassification, SourceServiceId, PhysicalNoBatch, PhysicalTglEd,
                        LineVersion, IsPosted)
                    VALUES(
                        @MaterialLineId, @MaterialId, @LineType, @BrgId, @Quantity,
                        'BIAYA_RS', @SourceServiceId, @PhysicalNoBatch, @PhysicalTglEd,
                        1, 0)
                END
                """;
            var lineDp = new DynamicParameters();
            lineDp.AddParam("@MaterialLineId", lineId, SqlDbType.VarChar);
            lineDp.AddParam("@MaterialId", materialId, SqlDbType.VarChar);
            lineDp.AddParam("@LineType", line.IsBlood ? "BLOOD" : "INVENTORY", SqlDbType.VarChar);
            lineDp.AddParam("@BrgId", line.BrgId ?? string.Empty, SqlDbType.VarChar);
            lineDp.AddParam("@Quantity", line.PhysicalPackageQuantity, SqlDbType.Decimal);
            lineDp.AddParam("@SourceServiceId", line.SourceServiceId ?? string.Empty, SqlDbType.VarChar);
            lineDp.AddParam("@PhysicalNoBatch", line.PhysicalNoBatch ?? string.Empty, SqlDbType.VarChar);
            lineDp.AddParam("@PhysicalTglEd", line.PhysicalTglEd.HasValue
                ? line.PhysicalTglEd.Value.ToDateTime(TimeOnly.MinValue)
                : new DateTime(3000, 1, 1), SqlDbType.DateTime);
            conn.Execute(upsertLineSql, lineDp);
        }
    }
}
