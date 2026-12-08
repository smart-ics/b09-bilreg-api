using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.Shared;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.Shared.AuditLogFeature;

public interface IAuditLogDal : IInsert<AuditLogDto>
{
}

public class AuditLogDal : IAuditLogDal
{
    private readonly DatabaseOptions _opt;
    private readonly ISqlConnectionScope _connectionScope;

    public AuditLogDal(IOptions<DatabaseOptions> opt, ISqlConnectionScope? connectionScope = null)
    {
        _opt = opt.Value;
        _connectionScope = connectionScope ?? new SqlConnectionScope(opt);
    }

    private SqlConnection GetConnection() => _connectionScope.GetConnection();

    public void Insert(AuditLogDto dto)
    {
        const string sql = """
            INSERT INTO BILRG_AuditLog (
                AuditId, EventTime, UserId, ActionType, EntityName, EntityId,
                Reason, OriginalDataJson, CorrelationId, ClientIpAddress, UserAgent)
            VALUES (
                @AuditId, @EventTime, @UserId, @ActionType, @EntityName, @EntityId,
                @Reason, @OriginalDataJson, @CorrelationId, @ClientIpAddress, @UserAgent)
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@AuditId", dto.AuditId, SqlDbType.VarChar);
        dp.AddParam("@EventTime", dto.EventTime, SqlDbType.DateTime);
        dp.AddParam("@UserId", dto.UserId, SqlDbType.VarChar);
        dp.AddParam("@ActionType", dto.ActionType, SqlDbType.VarChar);
        dp.AddParam("@EntityName", dto.EntityName, SqlDbType.VarChar);
        dp.AddParam("@EntityId", dto.EntityId, SqlDbType.VarChar);
        dp.AddParam("@Reason", dto.Reason, SqlDbType.NVarChar);
        dp.AddParam("@OriginalDataJson", dto.OriginalDataJson, SqlDbType.NVarChar);
        dp.AddParam("@CorrelationId", dto.CorrelationId, SqlDbType.VarChar);
        dp.AddParam("@ClientIpAddress", dto.ClientIpAddress, SqlDbType.VarChar);
        dp.AddParam("@UserAgent", dto.UserAgent, SqlDbType.NVarChar);

        var conn = GetConnection();
        conn.Execute(sql, dp);
    }
}
