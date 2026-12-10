using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.RadContext.RadOwareFeature;
using Bilreg.Domain.RadContext.RadOwareFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.RadContext.RadOwareFeature;

public class RadOwareQueueDal : IRadOwareQueueDal
{
    private readonly DatabaseOptions _opt;

    public RadOwareQueueDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void Insert(RadOwareQueueDto dto)
    {
        const string sql = """
            INSERT INTO BILRG_RadOwareOutboundQueue (
                QueueId, OrderId, OrderNo, AccessionNo, PatientName, Modality,
                PayloadJson, QueueStatus, RetryCount, LastRetryDate, ProcessedDate,
                LastError, CrtDate)
            VALUES (
                @QueueId, @OrderId, @OrderNo, @AccessionNo, @PatientName, @Modality,
                @PayloadJson, @QueueStatus, @RetryCount, @LastRetryDate, @ProcessedDate,
                @LastError, @CrtDate)
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, BuildParams(dto));
    }

    public void Update(RadOwareQueueDto dto)
    {
        const string sql = """
            UPDATE BILRG_RadOwareOutboundQueue SET
                OrderId = @OrderId,
                OrderNo = @OrderNo,
                AccessionNo = @AccessionNo,
                PatientName = @PatientName,
                Modality = @Modality,
                PayloadJson = @PayloadJson,
                QueueStatus = @QueueStatus,
                RetryCount = @RetryCount,
                LastRetryDate = @LastRetryDate,
                ProcessedDate = @ProcessedDate,
                LastError = @LastError
            WHERE QueueId = @QueueId
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, BuildParams(dto));
    }

    public RadOwareQueueDto GetData(IRadOwareQueueKey key)
    {
        const string sql = """
            SELECT
                aa.QueueId, aa.OrderId, aa.OrderNo, aa.AccessionNo, aa.PatientName,
                aa.Modality, aa.PayloadJson, aa.QueueStatus, aa.RetryCount,
                aa.LastRetryDate, aa.ProcessedDate, aa.LastError, aa.CrtDate
            FROM BILRG_RadOwareOutboundQueue aa
            WHERE aa.QueueId = @QueueId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@QueueId", key.QueueId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<RadOwareQueueDto>(sql, dp)!;
    }

    public RadOwareQueueDto? GetByOrderId(string orderId)
    {
        const string sql = """
            SELECT TOP 1
                aa.QueueId, aa.OrderId, aa.OrderNo, aa.AccessionNo, aa.PatientName,
                aa.Modality, aa.PayloadJson, aa.QueueStatus, aa.RetryCount,
                aa.LastRetryDate, aa.ProcessedDate, aa.LastError, aa.CrtDate
            FROM BILRG_RadOwareOutboundQueue aa
            WHERE aa.OrderId = @OrderId
            ORDER BY aa.CrtDate DESC
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@OrderId", orderId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<RadOwareQueueDto>(sql, dp);
    }

    public IEnumerable<RadOwareQueueDto> ListProcessable(int batchSize, int maxRetryCount = 3)
    {
        const string sql = """
            SELECT TOP (@BatchSize)
                aa.QueueId, aa.OrderId, aa.OrderNo, aa.AccessionNo, aa.PatientName,
                aa.Modality, aa.PayloadJson, aa.QueueStatus, aa.RetryCount,
                aa.LastRetryDate, aa.ProcessedDate, aa.LastError, aa.CrtDate
            FROM BILRG_RadOwareOutboundQueue aa
            WHERE (aa.QueueStatus = @Pending OR (aa.QueueStatus = @Failed AND aa.RetryCount < @MaxRetryCount))
            ORDER BY aa.CrtDate ASC
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@BatchSize", batchSize, SqlDbType.Int);
        dp.AddParam("@Pending", (int)RadOwareQueueStatusEnum.Pending, SqlDbType.Int);
        dp.AddParam("@Failed", (int)RadOwareQueueStatusEnum.Failed, SqlDbType.Int);
        dp.AddParam("@MaxRetryCount", maxRetryCount > 0 ? maxRetryCount : 3, SqlDbType.Int);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<RadOwareQueueDto>(sql, dp).ToList();
    }

    private static DynamicParameters BuildParams(RadOwareQueueDto dto)
    {
        var dp = new DynamicParameters();
        dp.AddParam("@QueueId", dto.QueueId, SqlDbType.VarChar);
        dp.AddParam("@OrderId", dto.OrderId, SqlDbType.VarChar);
        dp.AddParam("@OrderNo", dto.OrderNo, SqlDbType.VarChar);
        dp.AddParam("@AccessionNo", dto.AccessionNo, SqlDbType.VarChar);
        dp.AddParam("@PatientName", dto.PatientName, SqlDbType.VarChar);
        dp.AddParam("@Modality", dto.Modality, SqlDbType.VarChar);
        dp.AddParam("@PayloadJson", dto.PayloadJson, SqlDbType.NVarChar);
        dp.AddParam("@QueueStatus", dto.QueueStatus, SqlDbType.Int);
        dp.AddParam("@RetryCount", dto.RetryCount, SqlDbType.Int);
        dp.AddParam("@LastRetryDate", dto.LastRetryDate, SqlDbType.DateTime);
        dp.AddParam("@ProcessedDate", dto.ProcessedDate, SqlDbType.DateTime);
        dp.AddParam("@LastError", dto.LastError, SqlDbType.VarChar);
        dp.AddParam("@CrtDate", dto.CrtDate, SqlDbType.DateTime);
        return dp;
    }
}
