using System.Data;
using System.Data.SqlClient;
using Bilreg.Domain.Shared.EmrLabelFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.Shared.EmrLabelFeature;

public interface IEmrLabelOutboundQueueDal :
    IInsert<EmrLabelOutboundQueueDto>,
    IUpdate<EmrLabelOutboundQueueDto>,
    IDelete<IEmrLabelOutboundQueueKey>,
    IGetData<EmrLabelOutboundQueueDto, IEmrLabelOutboundQueueKey>
{
    IEnumerable<EmrLabelOutboundQueueDto> ListProcessable(int batchSize, int maxRetryCount = 5);

    EmrLabelOutboundQueueDto? FindPendingOrFailedByReff(string reffId, string labelTypeId);
}

public class EmrLabelOutboundQueueDal : IEmrLabelOutboundQueueDal
{
    private readonly DatabaseOptions _opt;

    public EmrLabelOutboundQueueDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void Insert(EmrLabelOutboundQueueDto dto)
    {
        const string sql = """
            INSERT INTO BILRG_EmrLabelOutboundQueue (
                QueueId, RegId, ReffId, LabelTypeId, SourceContext,
                TargetEndpoint, PayloadJson, Status, RetryCount, LastError,
                CreatedAt, LastRetryAt, ProcessedAt)
            VALUES (
                @QueueId, @RegId, @ReffId, @LabelTypeId, @SourceContext,
                @TargetEndpoint, @PayloadJson, @Status, @RetryCount, @LastError,
                @CreatedAt, @LastRetryAt, @ProcessedAt)
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, BuildParams(dto));
    }

    public void Update(EmrLabelOutboundQueueDto dto)
    {
        const string sql = """
            UPDATE BILRG_EmrLabelOutboundQueue SET
                RegId = @RegId,
                ReffId = @ReffId,
                LabelTypeId = @LabelTypeId,
                SourceContext = @SourceContext,
                TargetEndpoint = @TargetEndpoint,
                PayloadJson = @PayloadJson,
                Status = @Status,
                RetryCount = @RetryCount,
                LastError = @LastError,
                LastRetryAt = @LastRetryAt,
                ProcessedAt = @ProcessedAt
            WHERE QueueId = @QueueId
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, BuildParams(dto));
    }

    public void Delete(IEmrLabelOutboundQueueKey key)
    {
        const string sql = """
            DELETE FROM BILRG_EmrLabelOutboundQueue
            WHERE QueueId = @QueueId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@QueueId", key.QueueId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    public EmrLabelOutboundQueueDto GetData(IEmrLabelOutboundQueueKey key)
    {
        const string sql = """
            SELECT
                aa.QueueId, aa.RegId, aa.ReffId, aa.LabelTypeId, aa.SourceContext,
                aa.TargetEndpoint, aa.PayloadJson, aa.Status, aa.RetryCount, aa.LastError,
                aa.CreatedAt, aa.LastRetryAt, aa.ProcessedAt
            FROM BILRG_EmrLabelOutboundQueue aa
            WHERE aa.QueueId = @QueueId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@QueueId", key.QueueId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<EmrLabelOutboundQueueDto>(sql, dp)!;
    }

    public IEnumerable<EmrLabelOutboundQueueDto> ListProcessable(int batchSize, int maxRetryCount = 5)
    {
        const string sql = """
            SELECT TOP (@BatchSize)
                aa.QueueId, aa.RegId, aa.ReffId, aa.LabelTypeId, aa.SourceContext,
                aa.TargetEndpoint, aa.PayloadJson, aa.Status, aa.RetryCount, aa.LastError,
                aa.CreatedAt, aa.LastRetryAt, aa.ProcessedAt
            FROM BILRG_EmrLabelOutboundQueue aa
            WHERE (aa.Status = @Pending OR (aa.Status = @Failed AND aa.RetryCount < @MaxRetryCount))
            ORDER BY aa.CreatedAt ASC, aa.QueueId ASC
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@BatchSize", batchSize, SqlDbType.Int);
        dp.AddParam("@Pending", (int)EmrLabelQueueStatusEnum.Pending, SqlDbType.Int);
        dp.AddParam("@Failed", (int)EmrLabelQueueStatusEnum.Failed, SqlDbType.Int);
        dp.AddParam("@MaxRetryCount", maxRetryCount > 0 ? maxRetryCount : 5, SqlDbType.Int);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<EmrLabelOutboundQueueDto>(sql, dp).ToList();
    }

    public EmrLabelOutboundQueueDto? FindPendingOrFailedByReff(string reffId, string labelTypeId)
    {
        const string sql = """
            SELECT TOP (1)
                aa.QueueId, aa.RegId, aa.ReffId, aa.LabelTypeId, aa.SourceContext,
                aa.TargetEndpoint, aa.PayloadJson, aa.Status, aa.RetryCount, aa.LastError,
                aa.CreatedAt, aa.LastRetryAt, aa.ProcessedAt
            FROM BILRG_EmrLabelOutboundQueue aa
            WHERE aa.ReffId = @ReffId
              AND aa.LabelTypeId = @LabelTypeId
              AND aa.Status IN (@Pending, @Failed)
            ORDER BY aa.CreatedAt DESC, aa.QueueId DESC
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ReffId", reffId, SqlDbType.VarChar);
        dp.AddParam("@LabelTypeId", labelTypeId, SqlDbType.VarChar);
        dp.AddParam("@Pending", (int)EmrLabelQueueStatusEnum.Pending, SqlDbType.Int);
        dp.AddParam("@Failed", (int)EmrLabelQueueStatusEnum.Failed, SqlDbType.Int);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<EmrLabelOutboundQueueDto>(sql, dp);
    }

    private static DynamicParameters BuildParams(EmrLabelOutboundQueueDto dto)
    {
        var dp = new DynamicParameters();
        dp.AddParam("@QueueId", dto.QueueId, SqlDbType.VarChar);
        dp.AddParam("@RegId", dto.RegId, SqlDbType.VarChar);
        dp.AddParam("@ReffId", dto.ReffId, SqlDbType.VarChar);
        dp.AddParam("@LabelTypeId", dto.LabelTypeId, SqlDbType.VarChar);
        dp.AddParam("@SourceContext", dto.SourceContext, SqlDbType.VarChar);
        dp.AddParam("@TargetEndpoint", dto.TargetEndpoint, SqlDbType.VarChar);
        dp.AddParam("@PayloadJson", dto.PayloadJson, SqlDbType.NVarChar);
        dp.AddParam("@Status", dto.Status, SqlDbType.Int);
        dp.AddParam("@RetryCount", dto.RetryCount, SqlDbType.Int);
        dp.AddParam("@LastError", dto.LastError, SqlDbType.VarChar);
        dp.AddParam("@CreatedAt", dto.CreatedAt, SqlDbType.DateTime);
        dp.AddParam("@LastRetryAt", dto.LastRetryAt, SqlDbType.DateTime);
        dp.AddParam("@ProcessedAt", dto.ProcessedAt, SqlDbType.DateTime);
        return dp;
    }
}
