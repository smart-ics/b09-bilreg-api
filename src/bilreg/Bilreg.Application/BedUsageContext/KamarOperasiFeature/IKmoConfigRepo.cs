namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature;

/// <summary>Persisted configuration row in BILRG_KMO_Config.</summary>
public sealed record KmoConfigRecord(
    string ConfigKey,
    string ConfigValue,
    string CrtUser,
    DateTime CrtDate,
    string UpdUser,
    DateTime UpdDate);

/// <summary>Append-only audit entry for KMO configuration changes.</summary>
public sealed record KmoConfigAuditRecord(
    string AuditId,
    string OrderOpId,
    string Action,
    string ActorId,
    DateTime OccurredAt,
    string Reason,
    string IdempotencyKey,
    long AggregateVersion,
    string PostingReference,
    string Payload);

/// <summary>Repository boundary for BILRG_KMO_Config and configuration audit logging.</summary>
public interface IKmoConfigRepo
{
    IReadOnlyList<KmoConfigRecord> ListAll();
    KmoConfigRecord? GetByKey(string configKey);
    void Upsert(string configKey, string configValue, string actorId, DateTime timestamp);
    void SaveAudit(KmoConfigAuditRecord audit);
}
