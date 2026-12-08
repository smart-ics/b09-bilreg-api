using Dapper;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;
using System.Data;
using System.Data.SqlClient;

namespace Bilreg.Infrastructure.InventoryContext.MutasiFeature;

public interface IOrderMutasiItemDal :
    IInsertBulk<OrderMutasiItemDto>,
    IDelete<IOrderMutasiKey>,
    IListData<OrderMutasiItemDto, IOrderMutasiKey>
{
    void Insert(IEnumerable<OrderMutasiItemDto> listModel, IDbConnection conn, IDbTransaction? trans = null);
    void Delete(IOrderMutasiKey key, IDbConnection conn, IDbTransaction? trans = null);
    IEnumerable<OrderMutasiItemDto> ListData(IOrderMutasiKey filter, IDbConnection conn, IDbTransaction? trans = null);
}

public class OrderMutasiItemDal : IOrderMutasiItemDal
{
    private readonly DatabaseOptions _opt;

    public OrderMutasiItemDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void Insert(IEnumerable<OrderMutasiItemDto> listModel)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Open();
        Insert(listModel, conn, null);
    }

    public void Insert(IEnumerable<OrderMutasiItemDto> listModel, IDbConnection conn, IDbTransaction? trans = null)
    {
        if (conn is SqlConnection sqlConn)
        {
            Insert(listModel, sqlConn, trans as SqlTransaction);
            return;
        }

        var list = listModel.ToList();
        if (list.Count == 0)
            return;

        const string sql = """
            INSERT INTO FARIN_OrderMutasiItem (
                OrderMutasiId, NoUrut, BrgId, BrgName,
                StokCurrent, Qty, QtyTerpenuhi, SatuanId, SatuanName)
            VALUES (
                @OrderMutasiId, @NoUrut, @BrgId, @BrgName,
                @StokCurrent, @Qty, @QtyTerpenuhi, @SatuanId, @SatuanName)
            """;
        conn.Execute(sql, list, trans);
    }

    private static void Insert(IEnumerable<OrderMutasiItemDto> listModel, SqlConnection conn, SqlTransaction? trans)
    {
        var list = listModel.ToList();
        if (list.Count == 0)
            return;

        if (conn.State != ConnectionState.Open)
            conn.Open();

        using var bcp = new SqlBulkCopy(conn, SqlBulkCopyOptions.Default, trans);

        bcp.AddMap("OrderMutasiId", "OrderMutasiId");
        bcp.AddMap("NoUrut", "NoUrut");
        bcp.AddMap("BrgId", "BrgId");
        bcp.AddMap("BrgName", "BrgName");
        bcp.AddMap("StokCurrent", "StokCurrent");
        bcp.AddMap("Qty", "Qty");
        bcp.AddMap("QtyTerpenuhi", "QtyTerpenuhi");
        bcp.AddMap("SatuanId", "SatuanId");
        bcp.AddMap("SatuanName", "SatuanName");

        bcp.BatchSize = list.Count;
        bcp.DestinationTableName = "FARIN_OrderMutasiItem";
        bcp.WriteToServer(list.AsDataTable());
    }

    public void Delete(IOrderMutasiKey key)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        Delete(key, conn, null);
    }

    public void Delete(IOrderMutasiKey key, IDbConnection conn, IDbTransaction? trans = null)
    {
        const string sql = """
            DELETE FROM FARIN_OrderMutasiItem
            WHERE OrderMutasiId = @OrderMutasiId;
            """;
        var dp = new DynamicParameters();
        dp.AddParam("@OrderMutasiId", key.OrderMutasiId, SqlDbType.VarChar);

        conn.Execute(sql, dp, trans);
    }

    public IEnumerable<OrderMutasiItemDto> ListData(IOrderMutasiKey filter)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return ListData(filter, conn, null);
    }

    public IEnumerable<OrderMutasiItemDto> ListData(IOrderMutasiKey filter, IDbConnection conn, IDbTransaction? trans = null)
    {
        const string sql = """
            SELECT
                OrderMutasiId, NoUrut,
                BrgId, BrgName,
                StokCurrent, Qty, QtyTerpenuhi,
                SatuanId, SatuanName
            FROM
                FARIN_OrderMutasiItem
            WHERE
               OrderMutasiId = @OrderMutasiId 
            ORDER BY
                NoUrut
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@OrderMutasiId", filter.OrderMutasiId, SqlDbType.VarChar);

        return conn.Query<OrderMutasiItemDto>(sql, dp, trans) ?? [];
    }
}
