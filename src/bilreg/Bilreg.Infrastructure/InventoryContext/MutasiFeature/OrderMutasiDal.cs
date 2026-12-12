using Dapper;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;
using Nuna.Lib.ValidationHelper;
using System.Data;
using System.Data.SqlClient;

namespace Bilreg.Infrastructure.InventoryContext.MutasiFeature;

public interface IOrderMutasiDal :
    IInsert<OrderMutasiDto>,
    IUpdate<OrderMutasiDto>,
    IDelete<IOrderMutasiKey>,
    IGetData<OrderMutasiDto, IOrderMutasiKey>,
    IListData<OrderMutasiDto, Periode>,
    IListData<OrderMutasiDto, ILayananKey, Periode>
{
    void Insert(OrderMutasiDto dto, IDbConnection conn, IDbTransaction? trans = null);
    void Update(OrderMutasiDto dto, IDbConnection conn, IDbTransaction? trans = null);
    void Delete(IOrderMutasiKey key, IDbConnection conn, IDbTransaction? trans = null);
    OrderMutasiDto GetData(IOrderMutasiKey key, IDbConnection conn, IDbTransaction? trans = null);
    OrderMutasiDto GetDataForUpdate(IOrderMutasiKey key, IDbConnection conn, IDbTransaction trans);

    IEnumerable<OrderMutasiDto> ListDraftState();
    IEnumerable<OrderMutasiDto> ListApprovedState(Periode filter);
    IEnumerable<OrderMutasiDto> ListApprovedState(Periode filter, string? layananTujuanId);
    IEnumerable<OrderMutasiDto> ListByLayananOrder(ILayananKey layananOrder, Periode filter) => ListData(layananOrder, filter);
}

public class OrderMutasiDal : IOrderMutasiDal
{
    private readonly DatabaseOptions _opt;

    public OrderMutasiDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void Insert(OrderMutasiDto dto)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        Insert(dto, conn, null);
    }

    public void Insert(OrderMutasiDto dto, IDbConnection conn, IDbTransaction? trans = null)
    {
        const string sql = """
            INSERT INTO FARIN_OrderMutasi (
                OrderMutasiId, OrderMutasiDate, State, Priority,
                LayananOrderId, LayananOrderName, 
                LayananTujuanId, LayananTujuanName, 
                ApprovalUserId, ApprovalDate, 
                RejectionUserId, RejectionDate, OrderNote,
                CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate, DecisionReason)
            VALUES (
                @OrderMutasiId, @OrderMutasiDate, @State, @Priority,
                @LayananOrderId, @LayananOrderName, 
                @LayananTujuanId, @LayananTujuanName, 
                @ApprovalUserId, @ApprovalDate, 
                @RejectionUserId, @RejectionDate, @OrderNote,
                @CrtUser, @CrtDate, @UpdUser, @UpdDate, @VodUser, @VodDate, @DecisionReason
            )
            """;
        var dp = BuildParams(dto);
        conn.Execute(sql, dp, trans);
    }

    public void Update(OrderMutasiDto dto)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        Update(dto, conn, null);
    }

    public void Update(OrderMutasiDto dto, IDbConnection conn, IDbTransaction? trans = null)
    {
        const string sql = """
            UPDATE FARIN_OrderMutasi SET
                OrderMutasiDate = @OrderMutasiDate,
                State = @State,
                Priority = @Priority,
                LayananOrderId = @LayananOrderId,
                LayananOrderName = @LayananOrderName,
                LayananTujuanId = @LayananTujuanId,
                LayananTujuanName = @LayananTujuanName,
                ApprovalUserId = @ApprovalUserId,
                ApprovalDate = @ApprovalDate,
                RejectionUserId = @RejectionUserId,
                RejectionDate = @RejectionDate,
                OrderNote = @OrderNote,
                DecisionReason = @DecisionReason,
                CrtUser = @CrtUser,
                CrtDate = @CrtDate,
                UpdUser = @UpdUser,
                UpdDate = @UpdDate,
                VodUser = @VodUser,
                VodDate = @VodDate
            WHERE 
                OrderMutasiId = @OrderMutasiId
            """;
        var dp = BuildParams(dto);
        conn.Execute(sql, dp, trans);
    }

    public void Delete(IOrderMutasiKey key)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        Delete(key, conn, null);
    }

    public void Delete(IOrderMutasiKey key, IDbConnection conn, IDbTransaction? trans = null)
    {
        const string sql = """
            DELETE FROM FARIN_OrderMutasi WHERE OrderMutasiId = @OrderMutasiId;
            """;
        var dp = new DynamicParameters();
        dp.AddParam("@OrderMutasiId", key.OrderMutasiId, SqlDbType.VarChar);

        conn.Execute(sql, dp, trans);
    }

    public OrderMutasiDto GetData(IOrderMutasiKey key)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return GetData(key, conn, null);
    }

    public OrderMutasiDto GetData(IOrderMutasiKey key, IDbConnection conn, IDbTransaction? trans = null)
    {
        const string sql = """
            SELECT 
                OrderMutasiId, OrderMutasiDate, State, Priority,
                LayananOrderId, LayananOrderName, 
                LayananTujuanId, LayananTujuanName, 
                ApprovalUserId, ApprovalDate, 
                RejectionUserId, RejectionDate, OrderNote,
                CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate, DecisionReason
            FROM 
                FARIN_OrderMutasi
            WHERE 
                OrderMutasiId = @OrderMutasiId
            """;
        var dp = new DynamicParameters();
        dp.AddParam("@OrderMutasiId", key.OrderMutasiId, SqlDbType.VarChar);

        return conn.QuerySingleOrDefault<OrderMutasiDto>(sql, dp, trans)!;
    }

    public OrderMutasiDto GetDataForUpdate(IOrderMutasiKey key, IDbConnection conn, IDbTransaction trans)
    {
        const string sql = """
            SELECT 
                OrderMutasiId, OrderMutasiDate, State, Priority,
                LayananOrderId, LayananOrderName, 
                LayananTujuanId, LayananTujuanName, 
                ApprovalUserId, ApprovalDate, 
                RejectionUserId, RejectionDate, OrderNote,
                CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate, DecisionReason
            FROM 
                FARIN_OrderMutasi WITH (UPDLOCK, HOLDLOCK)
            WHERE 
                OrderMutasiId = @OrderMutasiId
            """;
        var dp = new DynamicParameters();
        dp.AddParam("@OrderMutasiId", key.OrderMutasiId, SqlDbType.VarChar);

        return conn.QuerySingleOrDefault<OrderMutasiDto>(sql, dp, trans)!;
    }

    public IEnumerable<OrderMutasiDto> ListData(Periode filter)
    {
        const string sql = """
            SELECT 
                OrderMutasiId, OrderMutasiDate, State, Priority,
                LayananOrderId, LayananOrderName, 
                LayananTujuanId, LayananTujuanName, 
                ApprovalUserId, ApprovalDate, 
                RejectionUserId, RejectionDate, OrderNote,
                CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate, DecisionReason
            FROM 
                FARIN_OrderMutasi
            WHERE 
                OrderMutasiDate BETWEEN @Tgl1 AND @Tgl2
            """;
        var dp = new DynamicParameters();
        dp.AddParam("@Tgl1", filter.Tgl1, SqlDbType.DateTime);
        dp.AddParam("@Tgl2", filter.Tgl2, SqlDbType.DateTime);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<OrderMutasiDto>(sql, dp) ?? [];
    }

    public IEnumerable<OrderMutasiDto> ListDraftState()
    {
        const string sql = """
            SELECT 
                OrderMutasiId, OrderMutasiDate, State, Priority,
                LayananOrderId, LayananOrderName, 
                LayananTujuanId, LayananTujuanName, 
                ApprovalUserId, ApprovalDate, 
                RejectionUserId, RejectionDate, OrderNote,
                CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate, DecisionReason
            FROM 
                FARIN_OrderMutasi
            WHERE 
                State = 0
            """;
        var dp = new DynamicParameters();
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<OrderMutasiDto>(sql, dp) ?? [];
    }

    public IEnumerable<OrderMutasiDto> ListApprovedState(Periode filter)
        => ListApprovedState(filter, null);

    public IEnumerable<OrderMutasiDto> ListApprovedState(Periode filter, string? layananTujuanId)
    {
        const string sql = """
            SELECT 
                OrderMutasiId, OrderMutasiDate, State, Priority,
                LayananOrderId, LayananOrderName, 
                LayananTujuanId, LayananTujuanName, 
                ApprovalUserId, ApprovalDate, 
                RejectionUserId, RejectionDate, OrderNote,
                CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate, DecisionReason
            FROM 
                FARIN_OrderMutasi
            WHERE 
                State IN (2, 5)
                AND (
                    ApprovalDate BETWEEN @Tgl1 AND @Tgl2
                    OR EXISTS (
                        SELECT 1
                        FROM FARIN_OrderMutasiItem i
                        WHERE i.OrderMutasiId = FARIN_OrderMutasi.OrderMutasiId
                          AND i.Qty > i.QtyTerpenuhi
                    )
                )
                AND (@LayananTujuanId IS NULL OR LayananTujuanId = @LayananTujuanId)
            """;
        var normalizedTujuan = string.IsNullOrWhiteSpace(layananTujuanId) ? null : layananTujuanId.Trim();
        var dp = new DynamicParameters();
        dp.AddParam("@Tgl1", filter.Tgl1, SqlDbType.DateTime);
        dp.AddParam("@Tgl2", filter.Tgl2, SqlDbType.DateTime);
        dp.Add("@LayananTujuanId", normalizedTujuan, DbType.String);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<OrderMutasiDto>(sql, dp) ?? [];
    }

    public IEnumerable<OrderMutasiDto> ListData(ILayananKey layananOrder, Periode filter)
    {
        const string sql = """
            SELECT 
                OrderMutasiId, OrderMutasiDate, State, Priority,
                LayananOrderId, LayananOrderName, 
                LayananTujuanId, LayananTujuanName, 
                ApprovalUserId, ApprovalDate, 
                RejectionUserId, RejectionDate, OrderNote,
                CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate, DecisionReason
            FROM 
                FARIN_OrderMutasi
            WHERE 
                LayananOrderId = @LayananOrderId
                AND OrderMutasiDate BETWEEN @Tgl1 AND @Tgl2
            """;
        var dp = new DynamicParameters();
        dp.AddParam("@LayananOrderId", layananOrder.LayananId, SqlDbType.VarChar);
        dp.AddParam("@Tgl1", filter.Tgl1, SqlDbType.DateTime);
        dp.AddParam("@Tgl2", filter.Tgl2, SqlDbType.DateTime);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<OrderMutasiDto>(sql, dp) ?? [];
    }

    public IEnumerable<OrderMutasiDto> ListByLayananOrder(ILayananKey layananOrder, Periode filter)
        => ListData(layananOrder, filter);

    private static DynamicParameters BuildParams(OrderMutasiDto dto)
    {
        var dp = new DynamicParameters();
        dp.AddParam("@OrderMutasiId", dto.OrderMutasiId, SqlDbType.VarChar);
        dp.AddParam("@OrderMutasiDate", dto.OrderMutasiDate, SqlDbType.DateTime);
        dp.AddParam("@State", (int)dto.State, SqlDbType.Int);
        dp.AddParam("@Priority", (int)dto.Priority, SqlDbType.Int);
        dp.AddParam("@LayananOrderId", dto.LayananOrderId, SqlDbType.VarChar);
        dp.AddParam("@LayananOrderName", dto.LayananOrderName, SqlDbType.VarChar);
        dp.AddParam("@LayananTujuanId", dto.LayananTujuanId, SqlDbType.VarChar);
        dp.AddParam("@LayananTujuanName", dto.LayananTujuanName, SqlDbType.VarChar);
        dp.AddParam("@ApprovalUserId", dto.ApprovalUserId, SqlDbType.VarChar);
        dp.AddParam("@ApprovalDate", dto.ApprovalDate, SqlDbType.DateTime);
        dp.AddParam("@RejectionUserId", dto.RejectionUserId, SqlDbType.VarChar);
        dp.AddParam("@RejectionDate", dto.RejectionDate, SqlDbType.DateTime);
        dp.AddParam("@OrderNote", dto.OrderNote, SqlDbType.VarChar);
        dp.AddParam("@DecisionReason", dto.DecisionReason ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@CrtUser", dto.CrtUser, SqlDbType.VarChar);
        dp.AddParam("@CrtDate", dto.CrtDate, SqlDbType.DateTime);
        dp.AddParam("@UpdUser", dto.UpdUser, SqlDbType.VarChar);
        dp.AddParam("@UpdDate", dto.UpdDate, SqlDbType.DateTime);
        dp.AddParam("@VodUser", dto.VodUser, SqlDbType.VarChar);
        dp.AddParam("@VodDate", dto.VodDate, SqlDbType.DateTime);
        return dp;
    }
}
