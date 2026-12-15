using System.Data;
using System.Data.SqlClient;
using Bilreg.Domain.PurchaseContext.ReturBeliFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.PurchaseContext.ReturBeliFeature;

public interface IReturBeliItemDal :
    IInsert<ReturBeliItemDto>,
    IInsertBulk<ReturBeliItemDto>,
    IDelete<IReturBeliKey>,
    IListData<ReturBeliItemDto, IReturBeliKey>
{
}

public class ReturBeliItemDal : IReturBeliItemDal
{
    private static readonly DateTime SentinelDate = new(3000, 1, 1);
    private readonly DatabaseOptions _opt;

    public ReturBeliItemDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void Insert(ReturBeliItemDto dto)
    {
        const string sql = """
            INSERT INTO BILRG_ReturBeliItem (
                ReturBeliId, NoUrut, BrgId, SatuanId, Konversi,
                Qty, QtyDasar, NoBatch, TglEd,
                HargaRetur, SubTotal, TaxPercentage, Tax, Total
            ) VALUES (
                @ReturBeliId, @NoUrut, @BrgId, @SatuanId, @Konversi,
                @Qty, @QtyDasar, @NoBatch, @TglEd,
                @HargaRetur, @SubTotal, @TaxPercentage, @Tax, @Total
            )
            """;

        var dp = BuildWriteParams(dto);
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    public void Insert(IEnumerable<ReturBeliItemDto> listModel)
    {
        var items = listModel?.ToList() ?? [];
        if (items.Count == 0) return;

        const string sql = """
            INSERT INTO BILRG_ReturBeliItem (
                ReturBeliId, NoUrut, BrgId, SatuanId, Konversi,
                Qty, QtyDasar, NoBatch, TglEd,
                HargaRetur, SubTotal, TaxPercentage, Tax, Total
            ) VALUES (
                @ReturBeliId, @NoUrut, @BrgId, @SatuanId, @Konversi,
                @Qty, @QtyDasar, @NoBatch, @TglEd,
                @HargaRetur, @SubTotal, @TaxPercentage, @Tax, @Total
            )
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Open();
        foreach (var item in items)
        {
            var dp = BuildWriteParams(item);
            conn.Execute(sql, dp);
        }
    }

    public void Delete(IReturBeliKey key)
    {
        const string sql = """
            DELETE FROM BILRG_ReturBeliItem
            WHERE ReturBeliId = @ReturBeliId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ReturBeliId", key.ReturBeliId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    public IEnumerable<ReturBeliItemDto> ListData(IReturBeliKey filter)
    {
        const string sql = """
            SELECT
                aa.ReturBeliId,
                aa.NoUrut,
                aa.BrgId,
                ISNULL(bb.fs_nm_barang, '') AS BrgName,
                aa.SatuanId,
                ISNULL(cc.fs_nm_satuan, '') AS SatuanName,
                aa.Konversi,
                aa.Qty,
                aa.QtyDasar,
                aa.NoBatch,
                aa.TglEd,
                aa.HargaRetur,
                aa.SubTotal,
                aa.TaxPercentage,
                aa.Tax,
                aa.Total
            FROM BILRG_ReturBeliItem aa
            LEFT JOIN tb_barang bb ON aa.BrgId = bb.fs_kd_barang
            LEFT JOIN tb_satuan cc ON aa.SatuanId = cc.fs_kd_satuan
            WHERE aa.ReturBeliId = @ReturBeliId
            ORDER BY aa.NoUrut
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ReturBeliId", filter.ReturBeliId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<ReturBeliItemDto>(sql, dp) ?? Enumerable.Empty<ReturBeliItemDto>();
    }

    private static DynamicParameters BuildWriteParams(ReturBeliItemDto dto)
    {
        var dp = new DynamicParameters();
        dp.AddParam("@ReturBeliId", dto.ReturBeliId ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@NoUrut", dto.NoUrut, SqlDbType.Int);
        dp.AddParam("@BrgId", dto.BrgId ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@SatuanId", dto.SatuanId ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@Konversi", dto.Konversi > 0 ? dto.Konversi : 1, SqlDbType.Int);
        dp.AddParam("@Qty", dto.Qty, SqlDbType.Decimal);
        dp.AddParam("@QtyDasar", dto.QtyDasar, SqlDbType.Decimal);
        dp.AddParam("@NoBatch", dto.NoBatch ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@TglEd", dto.TglEd != default ? dto.TglEd : SentinelDate, SqlDbType.DateTime);
        dp.AddParam("@HargaRetur", dto.HargaRetur, SqlDbType.Decimal);
        dp.AddParam("@SubTotal", dto.SubTotal, SqlDbType.Decimal);
        dp.AddParam("@TaxPercentage", dto.TaxPercentage, SqlDbType.Decimal);
        dp.AddParam("@Tax", dto.Tax, SqlDbType.Decimal);
        dp.AddParam("@Total", dto.Total, SqlDbType.Decimal);
        return dp;
    }
}
