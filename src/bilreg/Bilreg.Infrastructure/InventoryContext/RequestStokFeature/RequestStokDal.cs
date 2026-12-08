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
}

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
