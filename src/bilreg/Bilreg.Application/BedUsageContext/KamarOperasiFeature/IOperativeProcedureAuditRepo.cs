namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature;

public sealed record OperativeProcedureAuditEntry(
    string AuditId,
    string OrderOpId,
    string MaterialId,
    string Action,
    string ActorId,
    DateTime OccurredAt,
    string Reason,
    string IdempotencyKey,
    long AggregateVersion,
    string PostingReference,
    string Payload);

public interface IOperativeProcedureAuditRepo
{
    OperativeProcedureAuditEntry? FindByIdempotencyKey(string idempotencyKey);
    long GetLatestVersion(string orderOpId);
    void Append(OperativeProcedureAuditEntry entry);
}
