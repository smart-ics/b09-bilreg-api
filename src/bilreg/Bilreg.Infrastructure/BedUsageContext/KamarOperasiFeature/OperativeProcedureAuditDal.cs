using System.Data;
using System.Data.SqlClient;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.BedUsageContext.KamarOperasiFeature;

public interface IOperativeProcedureAuditDal
{
    OperationProcedureAuditDto? GetByIdempotencyKey(string idempotencyKey);
    long GetLatestVersion(string orderOpId);
    void Insert(OperationProcedureAuditDto dto);
}

public class OperativeProcedureAuditDal : IOperativeProcedureAuditDal
{
    private readonly DatabaseOptions _opt;

    public OperativeProcedureAuditDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public OperationProcedureAuditDto? GetByIdempotencyKey(string idempotencyKey)
    {
        const string sql = """
            SELECT TOP 1
                AuditId, OrderOpId, MaterialId, Action, ActorId,
                OccurredAt, Reason, IdempotencyKey, AggregateVersion,
                PostingReference, Payload
            FROM BILRG_OperativeProcedureAudit
            WHERE IdempotencyKey = @IdempotencyKey
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@IdempotencyKey", idempotencyKey, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<OperationProcedureAuditDto>(sql, dp);
    }

    public long GetLatestVersion(string orderOpId)
    {
        const string sql = """
            SELECT ISNULL(MAX(AggregateVersion), 0)
            FROM BILRG_OperativeProcedureAudit
            WHERE OrderOpId = @OrderOpId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@OrderOpId", orderOpId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.ExecuteScalar<long>(sql, dp);
    }

    public void Insert(OperationProcedureAuditDto dto)
    {
        const string sql = """
            INSERT INTO BILRG_OperativeProcedureAudit(
                AuditId, OrderOpId, MaterialId, Action, ActorId,
                OccurredAt, Reason, IdempotencyKey, AggregateVersion,
                PostingReference, Payload)
            VALUES(
                @AuditId, @OrderOpId, @MaterialId, @Action, @ActorId,
                @OccurredAt, @Reason, @IdempotencyKey, @AggregateVersion,
                @PostingReference, @Payload)
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@AuditId", dto.AuditId, SqlDbType.VarChar);
        dp.AddParam("@OrderOpId", dto.OrderOpId, SqlDbType.VarChar);
        dp.AddParam("@MaterialId", dto.MaterialId, SqlDbType.VarChar);
        dp.AddParam("@Action", dto.Action, SqlDbType.VarChar);
        dp.AddParam("@ActorId", dto.ActorId, SqlDbType.VarChar);
        dp.AddParam("@OccurredAt", dto.OccurredAt, SqlDbType.DateTime);
        dp.AddParam("@Reason", dto.Reason, SqlDbType.VarChar);
        dp.AddParam("@IdempotencyKey", dto.IdempotencyKey, SqlDbType.VarChar);
        dp.AddParam("@AggregateVersion", dto.AggregateVersion, SqlDbType.BigInt);
        dp.AddParam("@PostingReference", dto.PostingReference, SqlDbType.VarChar);
        dp.AddParam("@Payload", dto.Payload, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }
}
