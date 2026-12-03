using System.Data;
using System.Data.SqlClient;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.LabContext.LabResultFeature;

public interface ILabEmrLabelOutboundQueueDal :
    IInsert<LabEmrLabelOutboundQueueDto>,
    IUpdate<LabEmrLabelOutboundQueueDto>,
    IGetData<LabEmrLabelOutboundQueueDto, ILabEmrLabelOutboundQueueKey>
{
    IEnumerable<LabEmrLabelOutboundQueueDto> ListProcessable(int batchSize, int maxRetryCount = 5);
}

public class LabEmrLabelOutboundQueueDal : ILabEmrLabelOutboundQueueDal
{
    private readonly DatabaseOptions _opt;

    public LabEmrLabelOutboundQueueDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void Insert(LabEmrLabelOutboundQueueDto dto)
    {
        const string sql = """
            INSERT INTO BILRG_LabEmrLabelOutboundQueue (
                QueueId, OrderId, ResultDocumentId, VersionNo, BillingTindakanId,
                Discipline, PayloadJson, Status, RetryCount, LastError,
                CreatedAt, LastRetryAt, ProcessedAt)
            VALUES (
                @QueueId, @OrderId, @ResultDocumentId, @VersionNo, @BillingTindakanId,
                @Discipline, @PayloadJson, @Status, @RetryCount, @LastError,
                @CreatedAt, @LastRetryAt, @ProcessedAt)
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, BuildParams(dto));
    }

    public void Update(LabEmrLabelOutboundQueueDto dto)
    {
        const string sql = """
            UPDATE BILRG_LabEmrLabelOutboundQueue SET
                OrderId = @OrderId,
                ResultDocumentId = @ResultDocumentId,
                VersionNo = @VersionNo,
                BillingTindakanId = @BillingTindakanId,
                Discipline = @Discipline,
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

    public LabEmrLabelOutboundQueueDto GetData(ILabEmrLabelOutboundQueueKey key)
    {
        const string sql = """
            SELECT
                aa.QueueId, aa.OrderId, aa.ResultDocumentId, aa.VersionNo, aa.BillingTindakanId,
                aa.Discipline, aa.PayloadJson, aa.Status, aa.RetryCount, aa.LastError,
                aa.CreatedAt, aa.LastRetryAt, aa.ProcessedAt
            FROM BILRG_LabEmrLabelOutboundQueue aa
            WHERE aa.QueueId = @QueueId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@QueueId", key.QueueId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<LabEmrLabelOutboundQueueDto>(sql, dp)!;
    }

    public IEnumerable<LabEmrLabelOutboundQueueDto> ListProcessable(int batchSize, int maxRetryCount = 5)
    {
        const string sql = """
            SELECT TOP (@BatchSize)
                aa.QueueId, aa.OrderId, aa.ResultDocumentId, aa.VersionNo, aa.BillingTindakanId,
                aa.Discipline, aa.PayloadJson, aa.Status, aa.RetryCount, aa.LastError,
                aa.CreatedAt, aa.LastRetryAt, aa.ProcessedAt
            FROM BILRG_LabEmrLabelOutboundQueue aa
            WHERE (aa.Status = @Pending OR (aa.Status = @Failed AND aa.RetryCount < @MaxRetryCount))
            ORDER BY aa.CreatedAt ASC
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@BatchSize", batchSize, SqlDbType.Int);
        dp.AddParam("@Pending", (int)LabEmrLabelQueueStatusEnum.Pending, SqlDbType.Int);
        dp.AddParam("@Failed", (int)LabEmrLabelQueueStatusEnum.Failed, SqlDbType.Int);
        dp.AddParam("@MaxRetryCount", maxRetryCount > 0 ? maxRetryCount : 5, SqlDbType.Int);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<LabEmrLabelOutboundQueueDto>(sql, dp).ToList();
    }

    private static DynamicParameters BuildParams(LabEmrLabelOutboundQueueDto dto)
    {
        var dp = new DynamicParameters();
        dp.AddParam("@QueueId", dto.QueueId, SqlDbType.VarChar);
        dp.AddParam("@OrderId", dto.OrderId, SqlDbType.VarChar);
        dp.AddParam("@ResultDocumentId", dto.ResultDocumentId, SqlDbType.VarChar);
        dp.AddParam("@VersionNo", dto.VersionNo, SqlDbType.Int);
        dp.AddParam("@BillingTindakanId", dto.BillingTindakanId, SqlDbType.VarChar);
        dp.AddParam("@Discipline", dto.Discipline, SqlDbType.VarChar);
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
