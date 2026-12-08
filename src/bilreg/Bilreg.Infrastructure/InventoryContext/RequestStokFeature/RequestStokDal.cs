using System.Data;
using System.Data.SqlClient;
using Bilreg.Domain.InventoryContext.RequestStokFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.InventoryContext.RequestStokFeature;

public interface IRequestStokDal :
    IInsert<RequestStokDto>,
    IUpdate<RequestStokDto>,
    IDelete<IRequestStokKey>,
    IGetData<RequestStokDto, IRequestStokKey>
{
    void Insert(RequestStokDto dto, IDbConnection conn, IDbTransaction? trans = null);
    void Update(RequestStokDto dto, IDbConnection conn, IDbTransaction? trans = null);
    void Delete(IRequestStokKey key, IDbConnection conn, IDbTransaction? trans = null);
    RequestStokDto? GetData(IRequestStokKey key, IDbConnection conn, IDbTransaction? trans = null);
    RequestStokDto? GetDataForUpdate(IRequestStokKey key, IDbConnection conn, IDbTransaction trans);
    RequestStokDto? GetByLayananBrg(string layananId, string brgId);
    RequestStokDto? GetByLayananBrgForUpdate(string layananId, string brgId, IDbConnection conn, IDbTransaction trans);
    IEnumerable<RequestStokDto> ListByLayanan(string layananId, bool openOnly = true);
    IEnumerable<RequestStokDto> ListOpen();
    IEnumerable<RequestStokInFlightQtyDto> ListInTransitQty(IReadOnlyCollection<string> layananIds, IReadOnlyCollection<string> brgIds);
    IEnumerable<RequestStokInFlightQtyDto> ListActiveOrderQty(IReadOnlyCollection<string> layananIds, IReadOnlyCollection<string> brgIds);
    IEnumerable<string> ListInTransitMutasiBrgIds(string layananId, string brgId, IDbConnection conn, IDbTransaction trans);
    IEnumerable<string> ListActiveOrderMutasiIds(string layananId, string brgId, IDbConnection conn, IDbTransaction trans);
}

public record RequestStokInFlightQtyDto(string LayananId, string BrgId, decimal Qty);

public class RequestStokDal : IRequestStokDal
{
    private readonly DatabaseOptions _opt;

    private const string SelectColumns = """
        RequestStokId, BrgId, BrgName, LayananId, LayananName,
        RequestQty, ReceivedQty, IsClosed,
        SatuanId, SatuanName, GroupRekDkId, GroupRekDkName,
        LastRequestDate, CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate,
        Priority
        """;

    public RequestStokDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void Insert(RequestStokDto dto)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        Insert(dto, conn, null);
    }

    public void Insert(RequestStokDto dto, IDbConnection conn, IDbTransaction? trans = null)
    {
        const string sql = """
            INSERT INTO BILRG_RequestStok (
                RequestStokId, BrgId, BrgName, LayananId, LayananName,
                RequestQty, ReceivedQty, IsClosed,
                SatuanId, SatuanName, GroupRekDkId, GroupRekDkName,
                LastRequestDate, CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate,
                Priority)
            VALUES (
                @RequestStokId, @BrgId, @BrgName, @LayananId, @LayananName,
                @RequestQty, @ReceivedQty, @IsClosed,
                @SatuanId, @SatuanName, @GroupRekDkId, @GroupRekDkName,
                @LastRequestDate, @CrtUser, @CrtDate, @UpdUser, @UpdDate, @VodUser, @VodDate,
                @Priority)
            """;
        var dp = CreateParameters(dto);
        conn.Execute(sql, dp, trans);
    }

    public void Update(RequestStokDto dto)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        Update(dto, conn, null);
    }

    public void Update(RequestStokDto dto, IDbConnection conn, IDbTransaction? trans = null)
    {
        const string sql = """
            UPDATE BILRG_RequestStok SET
                BrgId = @BrgId,
                BrgName = @BrgName,
                LayananId = @LayananId,
                LayananName = @LayananName,
                RequestQty = @RequestQty,
                ReceivedQty = @ReceivedQty,
                IsClosed = @IsClosed,
                SatuanId = @SatuanId,
                SatuanName = @SatuanName,
                GroupRekDkId = @GroupRekDkId,
                GroupRekDkName = @GroupRekDkName,
                LastRequestDate = @LastRequestDate,
                CrtUser = @CrtUser,
                CrtDate = @CrtDate,
                UpdUser = @UpdUser,
                UpdDate = @UpdDate,
                VodUser = @VodUser,
                VodDate = @VodDate,
                Priority = @Priority
            WHERE
                RequestStokId = @RequestStokId
            """;
        var dp = CreateParameters(dto);
        conn.Execute(sql, dp, trans);
    }

    public void Delete(IRequestStokKey key)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        Delete(key, conn, null);
    }

    public void Delete(IRequestStokKey key, IDbConnection conn, IDbTransaction? trans = null)
    {
        const string sql = "DELETE FROM BILRG_RequestStok WHERE RequestStokId = @RequestStokId;";
        var dp = new DynamicParameters();
        dp.AddParam("@RequestStokId", key.RequestStokId, SqlDbType.VarChar);
        conn.Execute(sql, dp, trans);
    }

    public RequestStokDto GetData(IRequestStokKey key)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return GetData(key, conn, null)!;
    }

    public RequestStokDto? GetData(IRequestStokKey key, IDbConnection conn, IDbTransaction? trans = null)
    {
        const string sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_RequestStok
            WHERE RequestStokId = @RequestStokId
            """;
        var dp = new DynamicParameters();
        dp.AddParam("@RequestStokId", key.RequestStokId, SqlDbType.VarChar);
        return conn.QueryFirstOrDefault<RequestStokDto>(sql, dp, trans);
    }

    public RequestStokDto? GetDataForUpdate(IRequestStokKey key, IDbConnection conn, IDbTransaction trans)
    {
        const string sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_RequestStok WITH (UPDLOCK, ROWLOCK)
            WHERE RequestStokId = @RequestStokId
            """;
        var dp = new DynamicParameters();
        dp.AddParam("@RequestStokId", key.RequestStokId, SqlDbType.VarChar);
        return conn.QueryFirstOrDefault<RequestStokDto>(sql, dp, trans);
    }

    public RequestStokDto? GetByLayananBrg(string layananId, string brgId)
    {
        const string sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_RequestStok
            WHERE LayananId = @LayananId AND BrgId = @BrgId
            """;
        var dp = new DynamicParameters();
        dp.AddParam("@LayananId", layananId, SqlDbType.VarChar);
        dp.AddParam("@BrgId", brgId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<RequestStokDto>(sql, dp);
    }

    public RequestStokDto? GetByLayananBrgForUpdate(
        string layananId, string brgId, IDbConnection conn, IDbTransaction trans)
    {
        const string sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_RequestStok WITH (UPDLOCK, ROWLOCK)
            WHERE LayananId = @LayananId AND BrgId = @BrgId
            """;
        var dp = new DynamicParameters();
        dp.AddParam("@LayananId", layananId, SqlDbType.VarChar);
        dp.AddParam("@BrgId", brgId, SqlDbType.VarChar);
        return conn.QueryFirstOrDefault<RequestStokDto>(sql, dp, trans);
    }

    public IEnumerable<RequestStokDto> ListByLayanan(string layananId, bool openOnly = true)
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_RequestStok
            WHERE LayananId = @LayananId
            """;
        if (openOnly)
            sql += " AND IsClosed = 0";
        sql += " ORDER BY Priority DESC, LastRequestDate DESC, BrgName";

        var dp = new DynamicParameters();
        dp.AddParam("@LayananId", layananId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<RequestStokDto>(sql, dp) ?? [];
    }

    public IEnumerable<RequestStokDto> ListOpen()
    {
        const string sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_RequestStok
            WHERE IsClosed = 0
            ORDER BY Priority DESC, LastRequestDate DESC, LayananName, BrgName
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<RequestStokDto>(sql) ?? [];
    }

    public IEnumerable<RequestStokInFlightQtyDto> ListInTransitQty(
        IReadOnlyCollection<string> layananIds,
        IReadOnlyCollection<string> brgIds)
    {
        if (layananIds.Count == 0 || brgIds.Count == 0)
            return [];

        const string sql = """
            SELECT
                m.LayananTujuanId AS LayananId,
                i.BrgId,
                SUM(i.QtyKirim) AS Qty
            FROM BILRG_MutasiBrg m
            INNER JOIN BILRG_MutasiBrgItem i ON m.MutasiBrgId = i.MutasiBrgId
            WHERE m.State = 1
              AND m.LayananTujuanId IN @LayananIds
              AND i.BrgId IN @BrgIds
            GROUP BY m.LayananTujuanId, i.BrgId
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<RequestStokInFlightQtyDto>(sql, new { LayananIds = layananIds, BrgIds = brgIds }) ?? [];
    }

    public IEnumerable<RequestStokInFlightQtyDto> ListActiveOrderQty(
        IReadOnlyCollection<string> layananIds,
        IReadOnlyCollection<string> brgIds)
    {
        if (layananIds.Count == 0 || brgIds.Count == 0)
            return [];

        const string sql = """
            SELECT
                o.LayananOrderId AS LayananId,
                i.BrgId,
                SUM(CASE WHEN i.Qty > i.QtyTerpenuhi THEN i.Qty - i.QtyTerpenuhi ELSE 0 END) AS Qty
            FROM FARIN_OrderMutasi o
            INNER JOIN FARIN_OrderMutasiItem i ON o.OrderMutasiId = i.OrderMutasiId
            WHERE o.State IN (2, 5)
              AND o.LayananOrderId IN @LayananIds
              AND i.BrgId IN @BrgIds
              AND i.Qty > i.QtyTerpenuhi
            GROUP BY o.LayananOrderId, i.BrgId
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<RequestStokInFlightQtyDto>(sql, new { LayananIds = layananIds, BrgIds = brgIds }) ?? [];
    }

    public IEnumerable<string> ListInTransitMutasiBrgIds(
        string layananId,
        string brgId,
        IDbConnection conn,
        IDbTransaction trans)
    {
        const string sql = """
            SELECT DISTINCT m.MutasiBrgId
            FROM BILRG_MutasiBrg m WITH (HOLDLOCK)
            INNER JOIN BILRG_MutasiBrgItem i WITH (HOLDLOCK) ON m.MutasiBrgId = i.MutasiBrgId
            WHERE m.State = 1
              AND m.LayananTujuanId = @LayananId
              AND i.BrgId = @BrgId
            ORDER BY m.MutasiBrgId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@LayananId", layananId, SqlDbType.VarChar);
        dp.AddParam("@BrgId", brgId, SqlDbType.VarChar);
        return conn.Query<string>(sql, dp, trans) ?? [];
    }

    public IEnumerable<string> ListActiveOrderMutasiIds(
        string layananId,
        string brgId,
        IDbConnection conn,
        IDbTransaction trans)
    {
        const string sql = """
            SELECT DISTINCT o.OrderMutasiId
            FROM FARIN_OrderMutasi o WITH (HOLDLOCK)
            INNER JOIN FARIN_OrderMutasiItem i WITH (HOLDLOCK) ON o.OrderMutasiId = i.OrderMutasiId
            WHERE o.State IN (2, 5)
              AND o.LayananOrderId = @LayananId
              AND i.BrgId = @BrgId
              AND i.Qty > i.QtyTerpenuhi
            ORDER BY o.OrderMutasiId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@LayananId", layananId, SqlDbType.VarChar);
        dp.AddParam("@BrgId", brgId, SqlDbType.VarChar);
        return conn.Query<string>(sql, dp, trans) ?? [];
    }

    private static DynamicParameters CreateParameters(RequestStokDto dto)
    {
        var dp = new DynamicParameters();
        dp.AddParam("@RequestStokId", dto.RequestStokId, SqlDbType.VarChar);
        dp.AddParam("@BrgId", dto.BrgId, SqlDbType.VarChar);
        dp.AddParam("@BrgName", dto.BrgName, SqlDbType.VarChar);
        dp.AddParam("@LayananId", dto.LayananId, SqlDbType.VarChar);
        dp.AddParam("@LayananName", dto.LayananName, SqlDbType.VarChar);
        dp.AddParam("@RequestQty", dto.RequestQty, SqlDbType.Decimal);
        dp.AddParam("@ReceivedQty", dto.ReceivedQty, SqlDbType.Decimal);
        dp.AddParam("@IsClosed", dto.IsClosed, SqlDbType.Bit);
        dp.AddParam("@SatuanId", dto.SatuanId, SqlDbType.VarChar);
        dp.AddParam("@SatuanName", dto.SatuanName, SqlDbType.VarChar);
        dp.AddParam("@GroupRekDkId", dto.GroupRekDkId, SqlDbType.VarChar);
        dp.AddParam("@GroupRekDkName", dto.GroupRekDkName, SqlDbType.VarChar);
        dp.AddParam("@LastRequestDate", dto.LastRequestDate, SqlDbType.DateTime);
        dp.AddParam("@CrtUser", dto.CrtUser, SqlDbType.VarChar);
        dp.AddParam("@CrtDate", dto.CrtDate, SqlDbType.DateTime);
        dp.AddParam("@UpdUser", dto.UpdUser, SqlDbType.VarChar);
        dp.AddParam("@UpdDate", dto.UpdDate, SqlDbType.DateTime);
        dp.AddParam("@VodUser", dto.VodUser, SqlDbType.VarChar);
        dp.AddParam("@VodDate", dto.VodDate, SqlDbType.DateTime);
        dp.AddParam("@Priority", dto.Priority, SqlDbType.Int);
        return dp;
    }
}
