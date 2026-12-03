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
        IStokLokasiDal? stokLokasiDal)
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

        if (stokLokasiDal is not null)
        {
            var noEdQty = stokLokasiDal.GetBatchLotAvailableQty(
                brgId.Trim(),
                layananAsalId.Trim(),
                (batchNo ?? string.Empty).Trim(),
                NoEdSentinel);

            if (noEdQty.HasValue)
            {
                if (noEdQty.Value <= 0m)
                    throw new ArgumentException(
                        $"ExpiredDate wajib diisi dengan format tanggal yang valid untuk barang farmasi ({groupRekDkId})",
                        nameof(expiredDate));

                return string.Empty;
            }
        }

        if (string.IsNullOrWhiteSpace(trimmedEd))
            throw new ArgumentException(
                $"ExpiredDate wajib diisi dengan format tanggal yang valid untuk barang farmasi ({groupRekDkId})",
                nameof(expiredDate));

        return string.Empty;
    }

    public static void ValidateBatchAvailability(
        IStokLokasiDal stokLokasiDal,
        string layananAsalId,
        IEnumerable<(string BrgId, string BatchNo, decimal QtyKirim)> items)
    {
        ValidateBatchAvailability(
            stokLokasiDal,
            layananAsalId,
            items.Select(x => (x.BrgId, x.BatchNo, string.Empty, x.QtyKirim)));
    }

    public static void ValidateBatchAvailability(
        IStokLokasiDal stokLokasiDal,
        string layananAsalId,
        IEnumerable<(string BrgId, string BatchNo, string ExpiredDate, decimal QtyKirim)> items)
    {
        var itemList = items.Where(x => x.QtyKirim > 0).ToList();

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
            var availableQty = stokLokasiDal.GetBatchAvailableQty(brgId, layananAsalId, batchNo);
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
            var lotAvailableQty = stokLokasiDal.GetBatchLotAvailableQty(brgId, layananAsalId, batchNo, normalizedEd);
            if (!lotAvailableQty.HasValue)
                continue;

            var batchContext = string.IsNullOrEmpty(batchNo)
                ? "Non-Batch"
                : $"Batch: '{batchNo}'";
            var edLabel = string.IsNullOrEmpty(normalizedEd)
                ? "tanpa ED"
                : $"ED '{normalizedEd}'";

            if (lotAvailableQty.Value <= 0m)
            {
                throw new InvalidOperationException(
                    $"Stok {batchContext} {edLabel} untuk barang '{brgId}' tidak ditemukan atau kosong di unit asal '{layananAsalId}'.");
            }

            if (totalLotQty > lotAvailableQty.Value)
            {
                throw new InvalidOperationException(
                    $"Stok tidak mencukupi untuk barang '{brgId}' ({batchContext}, {edLabel}) di unit asal '{layananAsalId}'. Tersedia: {lotAvailableQty.Value}, Dibutuhkan: {totalLotQty}.");
            }
        }
    }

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
