using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.BedUsageContext.KamarOperasiFeature;

public interface IKmoConfigDal
{
    IEnumerable<KmoConfigRecord> ListAll();
    KmoConfigRecord? GetByKey(string configKey);
    void Upsert(string configKey, string configValue, string actorId, DateTime timestamp);
    void InsertAudit(KmoConfigAuditRecord audit);
}

public sealed class KmoConfigDal : IKmoConfigDal
{
    private readonly DatabaseOptions _opt;

    public KmoConfigDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public IEnumerable<KmoConfigRecord> ListAll()
    {
        const string sql = """
            SELECT ConfigKey, ConfigValue, CrtUser, CrtDate, UpdUser, UpdDate
            FROM BILRG_KMO_Config
            ORDER BY ConfigKey
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<KmoConfigRecord>(sql);
    }

    public KmoConfigRecord? GetByKey(string configKey)
    {
        const string sql = """
            SELECT ConfigKey, ConfigValue, CrtUser, CrtDate, UpdUser, UpdDate
            FROM BILRG_KMO_Config
            WHERE ConfigKey = @configKey
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<KmoConfigRecord>(sql, new { configKey });
    }

    public void Upsert(string configKey, string configValue, string actorId, DateTime timestamp)
    {
        const string sql = """
            IF EXISTS (SELECT 1 FROM BILRG_KMO_Config WHERE ConfigKey = @ConfigKey)
            BEGIN
                UPDATE BILRG_KMO_Config
                SET ConfigValue = @ConfigValue,
                    UpdUser = @ActorId,
                    UpdDate = @Timestamp
                WHERE ConfigKey = @ConfigKey;
            END
            ELSE
            BEGIN
                INSERT INTO BILRG_KMO_Config (
                    ConfigKey, ConfigValue, CrtUser, CrtDate, UpdUser, UpdDate)
                VALUES (
                    @ConfigKey, @ConfigValue, @ActorId, @Timestamp, @ActorId, @Timestamp);
            END
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ConfigKey", configKey, SqlDbType.VarChar);
        dp.AddParam("@ConfigValue", configValue, SqlDbType.VarChar);
        dp.AddParam("@ActorId", actorId, SqlDbType.VarChar);
        dp.AddParam("@Timestamp", timestamp, SqlDbType.DateTime);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    public void InsertAudit(KmoConfigAuditRecord audit)
    {
        const string sql = """
            INSERT INTO BILRG_OperativeProcedureAudit (
                AuditId, OrderOpId, MaterialId, Action, ActorId, OccurredAt,
                Reason, IdempotencyKey, AggregateVersion, PostingReference, Payload)
            VALUES (
                @AuditId, @OrderOpId, '', @Action, @ActorId, @OccurredAt,
                @Reason, @IdempotencyKey, @AggregateVersion, @PostingReference, @Payload)
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@AuditId", audit.AuditId, SqlDbType.VarChar);
        dp.AddParam("@OrderOpId", audit.OrderOpId, SqlDbType.VarChar);
        dp.AddParam("@Action", audit.Action, SqlDbType.VarChar);
        dp.AddParam("@ActorId", audit.ActorId, SqlDbType.VarChar);
        dp.AddParam("@OccurredAt", audit.OccurredAt, SqlDbType.DateTime);
        dp.AddParam("@Reason", audit.Reason, SqlDbType.VarChar);
        dp.AddParam("@IdempotencyKey", audit.IdempotencyKey, SqlDbType.VarChar);
        dp.AddParam("@AggregateVersion", audit.AggregateVersion, SqlDbType.BigInt);
        dp.AddParam("@PostingReference", audit.PostingReference, SqlDbType.VarChar);
        dp.AddParam("@Payload", audit.Payload, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }
}

public sealed class KmoConfigRepo : IKmoConfigRepo
{
    private readonly IKmoConfigDal _dal;

    public KmoConfigRepo(IKmoConfigDal dal)
    {
        _dal = dal;
    }

    public IReadOnlyList<KmoConfigRecord> ListAll()
        => _dal.ListAll().ToList();

    public KmoConfigRecord? GetByKey(string configKey)
        => _dal.GetByKey(configKey);

    public void Upsert(string configKey, string configValue, string actorId, DateTime timestamp)
        => _dal.Upsert(configKey, configValue, actorId, timestamp);

    public void SaveAudit(KmoConfigAuditRecord audit)
        => _dal.InsertAudit(audit);
}
