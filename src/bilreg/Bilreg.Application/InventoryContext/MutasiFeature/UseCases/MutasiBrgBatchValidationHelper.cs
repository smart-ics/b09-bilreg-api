using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;

namespace Bilreg.Application.InventoryContext.MutasiFeature.UseCases;

/// <summary>
/// Validates pharmacy ExpiredDate rules and requested mutation quantities per (BrgId, BatchNo)
/// and (BrgId, BatchNo, ExpiredDate) against active stock at the source unit.
/// </summary>
internal static class MutasiBrgBatchValidationHelper
{
    private const string NoEdSentinel = "3000-01-01";

    public static string ValidateAndNormalizePharmacyExpiredDate(
        string brgId,
        string groupRekDkId,
        string layananAsalId,
        string batchNo,
        string? expiredDate,
        ILegacyStockReadPort? legacyStockReadPort)
    {
        var trimmedEd = (expiredDate ?? string.Empty).Trim();
        var isPharmacy = string.Equals(groupRekDkId, "OBT", StringComparison.OrdinalIgnoreCase)
                      || string.Equals(groupRekDkId, "BHP", StringComparison.OrdinalIgnoreCase);

        if (!isPharmacy)
        {
            return string.Equals(trimmedEd, NoEdSentinel, StringComparison.Ordinal)
                ? string.Empty
                : (expiredDate ?? string.Empty);
        }

        var isSentinel = string.Equals(trimmedEd, NoEdSentinel, StringComparison.Ordinal);
        var isEmptyOrSentinel = string.IsNullOrWhiteSpace(trimmedEd) || isSentinel;

        if (!isEmptyOrSentinel)
        {
            if (!DateTime.TryParse(trimmedEd, out _))
                throw new ArgumentException(
                    $"ExpiredDate wajib diisi dengan format tanggal yang valid untuk barang farmasi ({groupRekDkId})",
                    nameof(expiredDate));

            return expiredDate ?? string.Empty;
        }

        if (legacyStockReadPort is not null)
        {
            var trimmedBatch = (batchNo ?? string.Empty).Trim();
            var balances = legacyStockReadPort.ListBalancesAtLocation(brgId.Trim(), layananAsalId.Trim()) ?? [];
            var batchBalances = balances
                .Where(b => b.QtySisa > 0m
                         && string.Equals((b.NoBatch ?? string.Empty).Trim(), trimmedBatch, StringComparison.OrdinalIgnoreCase))
                .ToList();

            var noEdQty = batchBalances
                .Where(b => IsNoEdDate(b.TglEd))
                .Sum(b => b.QtySisa);

            if (noEdQty > 0m)
                return string.Empty;

            if (string.IsNullOrWhiteSpace(trimmedEd) || batchBalances.Count > 0)
                throw new ArgumentException(
                    $"ExpiredDate wajib diisi dengan format tanggal yang valid untuk barang farmasi ({groupRekDkId})",
                    nameof(expiredDate));

            return string.Empty;
        }

        if (string.IsNullOrWhiteSpace(trimmedEd))
            throw new ArgumentException(
                $"ExpiredDate wajib diisi dengan format tanggal yang valid untuk barang farmasi ({groupRekDkId})",
                nameof(expiredDate));

        return string.Empty;
    }

    public static void ValidateBatchAvailability(
        ILegacyStockReadPort legacyStockReadPort,
        string layananAsalId,
        IEnumerable<(string BrgId, string BatchNo, decimal QtyKirim)> items)
    {
        ValidateBatchAvailability(
            legacyStockReadPort,
            layananAsalId,
            items.Select(x => (x.BrgId, x.BatchNo, string.Empty, x.QtyKirim)));
    }

    public static void ValidateBatchAvailability(
        ILegacyStockReadPort legacyStockReadPort,
        string layananAsalId,
        IEnumerable<(string BrgId, string BatchNo, string ExpiredDate, decimal QtyKirim)> items)
    {
        var itemList = items.Where(x => x.QtyKirim > 0).ToList();
        if (itemList.Count == 0)
            return;

        var trimmedLayananAsalId = layananAsalId.Trim();
        var balanceCache = new Dictionary<string, IReadOnlyList<LegacyStockBalanceReadModel>>(StringComparer.OrdinalIgnoreCase);

        IReadOnlyList<LegacyStockBalanceReadModel> GetBalances(string brgId)
        {
            if (!balanceCache.TryGetValue(brgId, out var balances))
            {
                balances = legacyStockReadPort.ListBalancesAtLocation(brgId, trimmedLayananAsalId) ?? [];
                balanceCache[brgId] = balances;
            }
            return balances;
        }

        var grouped = itemList
            .GroupBy(
                x => (
                    BrgId: x.BrgId.Trim(),
                    BatchNo: (x.BatchNo ?? string.Empty).Trim()
                ),
                (key, group) => (
                    key.BrgId,
                    key.BatchNo,
                    TotalQty: group.Sum(x => x.QtyKirim)
                ),
                TupleKeyComparer.Instance);

        foreach (var (brgId, batchNo, totalQty) in grouped)
        {
            var availableQty = GetBalances(brgId)
                .Where(b => b.QtySisa > 0m
                         && string.Equals((b.NoBatch ?? string.Empty).Trim(), batchNo, StringComparison.OrdinalIgnoreCase))
                .Sum(b => b.QtySisa);
            var batchContext = string.IsNullOrEmpty(batchNo)
                ? "Non-Batch"
                : $"Batch: '{batchNo}'";

            if (availableQty <= 0)
            {
                throw new InvalidOperationException(
                    $"Stok {batchContext} untuk barang '{brgId}' tidak ditemukan atau kosong di unit asal '{layananAsalId}'.");
            }

            if (totalQty > availableQty)
            {
                throw new InvalidOperationException(
                    $"Stok tidak mencukupi untuk barang '{brgId}' ({batchContext}) di unit asal '{layananAsalId}'. Tersedia: {availableQty}, Dibutuhkan: {totalQty}.");
            }
        }

        var lotGrouped = itemList
            .GroupBy(
                x => (
                    BrgId: x.BrgId.Trim(),
                    BatchNo: (x.BatchNo ?? string.Empty).Trim(),
                    ExpiredDate: NormalizeExpiredDate(x.ExpiredDate)
                ),
                (key, group) => (
                    key.BrgId,
                    key.BatchNo,
                    key.ExpiredDate,
                    TotalQty: group.Sum(x => x.QtyKirim)
                ),
                LotTupleKeyComparer.Instance);

        foreach (var (brgId, batchNo, normalizedEd, totalLotQty) in lotGrouped)
        {
            var lotAvailableQty = GetBalances(brgId)
                .Where(b => b.QtySisa > 0m
                         && string.Equals((b.NoBatch ?? string.Empty).Trim(), batchNo, StringComparison.OrdinalIgnoreCase)
                         && string.Equals(NormalizeBalanceExpiredDate(b.TglEd), normalizedEd, StringComparison.OrdinalIgnoreCase))
                .Sum(b => b.QtySisa);

            var batchContext = string.IsNullOrEmpty(batchNo)
                ? "Non-Batch"
                : $"Batch: '{batchNo}'";
            var edLabel = string.IsNullOrEmpty(normalizedEd)
                ? "tanpa ED"
                : $"ED '{normalizedEd}'";

            if (lotAvailableQty <= 0m)
            {
                throw new InvalidOperationException(
                    $"Stok {batchContext} {edLabel} untuk barang '{brgId}' tidak ditemukan atau kosong di unit asal '{layananAsalId}'.");
            }

            if (totalLotQty > lotAvailableQty)
            {
                throw new InvalidOperationException(
                    $"Stok tidak mencukupi untuk barang '{brgId}' ({batchContext}, {edLabel}) di unit asal '{layananAsalId}'. Tersedia: {lotAvailableQty}, Dibutuhkan: {totalLotQty}.");
            }
        }
    }

    private static bool IsNoEdDate(DateTime tglEd) =>
        tglEd == default || tglEd.Year >= 3000;

    private static string NormalizeBalanceExpiredDate(DateTime tglEd) =>
        IsNoEdDate(tglEd)
            ? string.Empty
            : tglEd.ToString("yyyy-MM-dd");

    private static string NormalizeExpiredDate(string? expiredDate)
    {
        var trimmed = (expiredDate ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed) || string.Equals(trimmed, NoEdSentinel, StringComparison.Ordinal))
            return string.Empty;

        return DateTime.TryParse(trimmed, out var dt)
            ? dt.ToString("yyyy-MM-dd")
            : trimmed;
    }

    private sealed class TupleKeyComparer : IEqualityComparer<(string BrgId, string BatchNo)>
    {
        public static readonly TupleKeyComparer Instance = new();

        public bool Equals((string BrgId, string BatchNo) x, (string BrgId, string BatchNo) y) =>
            string.Equals(x.BrgId, y.BrgId, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.BatchNo, y.BatchNo, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string BrgId, string BatchNo) obj) =>
            HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.BrgId),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.BatchNo));
    }

    private sealed class LotTupleKeyComparer : IEqualityComparer<(string BrgId, string BatchNo, string ExpiredDate)>
    {
        public static readonly LotTupleKeyComparer Instance = new();

        public bool Equals((string BrgId, string BatchNo, string ExpiredDate) x, (string BrgId, string BatchNo, string ExpiredDate) y) =>
            string.Equals(x.BrgId, y.BrgId, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.BatchNo, y.BatchNo, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.ExpiredDate, y.ExpiredDate, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string BrgId, string BatchNo, string ExpiredDate) obj) =>
            HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.BrgId),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.BatchNo),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.ExpiredDate));
    }
}
