using Bilreg.Application.BedUsageContext.KamarOperasiFeature;

namespace Bilreg.Infrastructure.BedUsageContext.KamarOperasiFeature;

public sealed class OperativeProcedureAuditRepo : IOperativeProcedureAuditRepo
{
    private readonly IOperativeProcedureAuditDal _dal;

    public OperativeProcedureAuditRepo(IOperativeProcedureAuditDal dal)
    {
        _dal = dal;
    }

    public OperativeProcedureAuditEntry? FindByIdempotencyKey(string idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return null;

        var dto = _dal.GetByIdempotencyKey(idempotencyKey);
        return dto is null
            ? null
            : new OperativeProcedureAuditEntry(
                dto.AuditId,
                dto.OrderOpId,
                dto.MaterialId,
                dto.Action,
                dto.ActorId,
                dto.OccurredAt,
                dto.Reason,
                dto.IdempotencyKey,
                dto.AggregateVersion,
                dto.PostingReference,
                dto.Payload);
    }

    public long GetLatestVersion(string orderOpId)
    {
        return string.IsNullOrWhiteSpace(orderOpId) ? 0 : _dal.GetLatestVersion(orderOpId);
    }

    public void Append(OperativeProcedureAuditEntry entry)
    {
        var dto = new OperationProcedureAuditDto(
            entry.AuditId,
            entry.OrderOpId,
            entry.MaterialId,
            entry.Action,
            entry.ActorId,
            entry.OccurredAt,
            entry.Reason,
            entry.IdempotencyKey,
            entry.AggregateVersion,
            entry.PostingReference,
            entry.Payload);
        _dal.Insert(dto);
    }
}
