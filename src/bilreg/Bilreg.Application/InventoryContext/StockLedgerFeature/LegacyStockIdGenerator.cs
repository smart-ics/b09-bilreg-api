using Nuna.Lib.AutoNumberHelper;

namespace Bilreg.Application.InventoryContext.StockLedgerFeature;

/// <summary>
/// Shared monotonic 10-character legacy ID generator for <c>StockLedgerFeature</c>
/// (<c>tb_stok</c>, <c>tb_buku</c>, and adjustment references) so concurrent or
/// back-to-back calls within the same <see cref="NunaId.NewLegacyCompact"/> time bucket
/// never emit colliding keys.
/// </summary>
public static class LegacyStockIdGenerator
{
    private const string Base36Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private static readonly object LegacyIdLock = new();
    private static readonly Dictionary<string, string> LastLegacyIds = new(StringComparer.Ordinal);

    public static string NextId(string prefix)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prefix);

        lock (LegacyIdLock)
        {
            var candidate = NunaId.NewLegacyCompact(prefix);
            if (candidate.Length > 10)
                candidate = candidate[..10];

            if (LastLegacyIds.TryGetValue(prefix, out var last)
                && string.Compare(candidate, last, StringComparison.Ordinal) <= 0)
            {
                candidate = IncrementBase36Suffix(last, prefix);
            }

            LastLegacyIds[prefix] = candidate;
            return candidate;
        }
    }

    private static string IncrementBase36Suffix(string id, string prefix)
    {
        var chars = id.ToCharArray();
        for (var i = chars.Length - 1; i >= prefix.Length; i--)
        {
            var idx = Base36Alphabet.IndexOf(chars[i]);
            if (idx < 0)
                continue;

            if (idx < Base36Alphabet.Length - 1)
            {
                chars[i] = Base36Alphabet[idx + 1];
                return new string(chars);
            }

            chars[i] = Base36Alphabet[0];
        }

        return new string(chars);
    }
}
