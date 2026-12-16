using System.Data;
using System.Data.SqlClient;
using Bilreg.Domain.Shared.EmrOrderImpleFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.Shared.EmrOrderImpleFeature;

public interface IEmrOrderImpleOutboundQueueDal :
    IInsert<EmrOrderImpleOutboundQueueDto>,
    IUpdate<EmrOrderImpleOutboundQueueDto>,
    IDelete<IEmrOrderImpleOutboundQueueKey>,
    IGetData<EmrOrderImpleOutboundQueueDto, IEmrOrderImpleOutboundQueueKey>
{
    IEnumerable<EmrOrderImpleOutboundQueueDto> ListProcessable(int batchSize, int maxRetryCount = EmrOrderImpleOutboundQueueModel.DefaultMaxRetryCount);

    EmrOrderImpleOutboundQueueDto? FindPendingOrFailedByImple(string impleId, string chartOrderItemId);
}

public class EmrOrderImpleOutboundQueueDal : IEmrOrderImpleOutboundQueueDal
{
    private readonly DatabaseOptions _opt;

    public EmrOrderImpleOutboundQueueDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void Insert(EmrOrderImpleOutboundQueueDto dto)
    {
        const string sql = """
            INSERT INTO BILRG_EmrOrderImpleOutboundQueue (
                QueueId, RegId, ChartOrderItemId, ImpleId,
                Status, RetryCount, MaxRetryCount, LastError,
                CreatedAt, ProcessedAt)
            VALUES (
                @QueueId, @RegId, @ChartOrderItemId, @ImpleId,
                @Status, @RetryCount, @MaxRetryCount, @LastError,
                @CreatedAt, @ProcessedAt)
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, BuildParams(dto));
    }

    public void Update(EmrOrderImpleOutboundQueueDto dto)
    {
        const string sql = """
            UPDATE BILRG_EmrOrderImpleOutboundQueue SET
                RegId = @RegId,
                ChartOrderItemId = @ChartOrderItemId,
                ImpleId = @ImpleId,
                Status = @Status,
                RetryCount = @RetryCount,
                MaxRetryCount = @MaxRetryCount,
                LastError = @LastError,
                ProcessedAt = @ProcessedAt
            WHERE QueueId = @QueueId
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, BuildParams(dto));
    }

    public void Delete(IEmrOrderImpleOutboundQueueKey key)
    {
        const string sql = """
            DELETE FROM BILRG_EmrOrderImpleOutboundQueue
            WHERE QueueId = @QueueId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@QueueId", key.QueueId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    public EmrOrderImpleOutboundQueueDto GetData(IEmrOrderImpleOutboundQueueKey key)
    {
        const string sql = """
            SELECT
                aa.QueueId, aa.RegId, aa.ChartOrderItemId, aa.ImpleId,
                aa.Status, aa.RetryCount, aa.MaxRetryCount, aa.LastError,
                aa.CreatedAt, aa.ProcessedAt
            FROM BILRG_EmrOrderImpleOutboundQueue aa
            WHERE aa.QueueId = @QueueId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@QueueId", key.QueueId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<EmrOrderImpleOutboundQueueDto>(sql, dp)!;
    }

    public IEnumerable<EmrOrderImpleOutboundQueueDto> ListProcessable(
        int batchSize,
        int maxRetryCount = EmrOrderImpleOutboundQueueModel.DefaultMaxRetryCount)
    {
        const string sql = """
            SELECT TOP (@BatchSize)
                aa.QueueId, aa.RegId, aa.ChartOrderItemId, aa.ImpleId,
                aa.Status, aa.RetryCount, aa.MaxRetryCount, aa.LastError,
                aa.CreatedAt, aa.ProcessedAt
            FROM BILRG_EmrOrderImpleOutboundQueue aa
            WHERE (aa.Status = @Pending OR (aa.Status = @Failed AND aa.RetryCount < @MaxRetryCount))
            ORDER BY aa.CreatedAt ASC, aa.QueueId ASC
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@BatchSize", batchSize > 0 ? batchSize : 20, SqlDbType.Int);
        dp.AddParam("@Pending", (int)EmrOrderImpleQueueStatusEnum.Pending, SqlDbType.Int);
        dp.AddParam("@Failed", (int)EmrOrderImpleQueueStatusEnum.Failed, SqlDbType.Int);
        dp.AddParam("@MaxRetryCount", maxRetryCount > 0 ? maxRetryCount : EmrOrderImpleOutboundQueueModel.DefaultMaxRetryCount, SqlDbType.Int);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<EmrOrderImpleOutboundQueueDto>(sql, dp).ToList();
    }

    public EmrOrderImpleOutboundQueueDto? FindPendingOrFailedByImple(string impleId, string chartOrderItemId)
    {
        const string sql = """
            SELECT TOP (1)
                aa.QueueId, aa.RegId, aa.ChartOrderItemId, aa.ImpleId,
                aa.Status, aa.RetryCount, aa.MaxRetryCount, aa.LastError,
                aa.CreatedAt, aa.ProcessedAt
            FROM BILRG_EmrOrderImpleOutboundQueue aa
            WHERE aa.ImpleId = @ImpleId
              AND aa.ChartOrderItemId = @ChartOrderItemId
              AND aa.Status IN (@Pending, @Failed)
            ORDER BY aa.CreatedAt DESC, aa.QueueId DESC
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ImpleId", impleId, SqlDbType.VarChar);
        dp.AddParam("@ChartOrderItemId", chartOrderItemId, SqlDbType.VarChar);
        dp.AddParam("@Pending", (int)EmrOrderImpleQueueStatusEnum.Pending, SqlDbType.Int);
        dp.AddParam("@Failed", (int)EmrOrderImpleQueueStatusEnum.Failed, SqlDbType.Int);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<EmrOrderImpleOutboundQueueDto>(sql, dp);
    }

    private static DynamicParameters BuildParams(EmrOrderImpleOutboundQueueDto dto)
    {
        var dp = new DynamicParameters();
        dp.AddParam("@QueueId", dto.QueueId, SqlDbType.VarChar);
        dp.AddParam("@RegId", dto.RegId, SqlDbType.VarChar);
        dp.AddParam("@ChartOrderItemId", dto.ChartOrderItemId, SqlDbType.VarChar);
        dp.AddParam("@ImpleId", dto.ImpleId, SqlDbType.VarChar);
        dp.AddParam("@Status", dto.Status, SqlDbType.Int);
        dp.AddParam("@RetryCount", dto.RetryCount, SqlDbType.Int);
        dp.AddParam("@MaxRetryCount", dto.MaxRetryCount, SqlDbType.Int);
        dp.AddParam("@LastError", dto.LastError, SqlDbType.VarChar);
        dp.AddParam("@CreatedAt", dto.CreatedAt, SqlDbType.DateTime);
        dp.AddParam("@ProcessedAt", dto.ProcessedAt, SqlDbType.DateTime);
        return dp;
    }
}
