using Bilreg.Application.PaymentContext.TataRekeningFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;

namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature;

public sealed record KmoPendingMaterialRef(
    string OrderOpId,
    string RegId,
    string MaterialStatus);

public interface IKmoPendingMaterialLookup
{
    IReadOnlyList<KmoPendingMaterialRef> FindPendingMaterialsByRegIds(IReadOnlyCollection<string> regIds);
}

public interface IKmoBillingGuardService
{
    void EnsureCanCloseBill(string regId);
}

/// <summary>
/// Blocks CloseBillCommand when the target registration or any transitively merged source registration
/// has pending/unfinalized KMO material. Pending EMR sign-off does not block billing close.
/// </summary>
public sealed class KmoBillingGuardService : IKmoBillingGuardService
{
    private readonly IMergeBillingRepo _mergeBillingRepo;
    private readonly IKmoPendingMaterialLookup _pendingMaterialLookup;

    public KmoBillingGuardService(
        IMergeBillingRepo mergeBillingRepo,
        IKmoPendingMaterialLookup pendingMaterialLookup)
    {
        _mergeBillingRepo = mergeBillingRepo;
        _pendingMaterialLookup = pendingMaterialLookup;
    }

    public void EnsureCanCloseBill(string regId)
    {
        if (string.IsNullOrWhiteSpace(regId))
            return;

        var allRegIds = ResolveTransitiveRegGraph(regId.Trim());
        var pending = _pendingMaterialLookup.FindPendingMaterialsByRegIds(allRegIds);
        if (pending.Count == 0)
            return;

        var pendingRegIds = pending
            .Select(x => x.RegId)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var orderOpIds = pending
            .Select(x => x.OrderOpId)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        throw new KmoBusinessException(
            KmoErrorCodes.MaterialNotFinalized,
            $"Billing registrasi '{regId}' tidak dapat ditutup karena masih terdapat material operasi yang belum difinalisasi ({string.Join(", ", orderOpIds)}).",
            422,
            new
            {
                regId,
                pendingRegIds,
                orderOpIds,
                statuses = pending.Select(x => x.MaterialStatus).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
            });
    }

    private IReadOnlyCollection<string> ResolveTransitiveRegGraph(string rootRegId)
    {
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<string>();
        visited.Add(rootRegId);
        queue.Enqueue(rootRegId);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            var mergedSources = _mergeBillingRepo.GetMergedSourceRegIds(current) ?? [];
            foreach (var source in mergedSources)
            {
                if (string.IsNullOrWhiteSpace(source))
                    continue;
                var normalized = source.Trim();
                if (visited.Add(normalized))
                    queue.Enqueue(normalized);
            }
        }

        return visited;
    }
}
