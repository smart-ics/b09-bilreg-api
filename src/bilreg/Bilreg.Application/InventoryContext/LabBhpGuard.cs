using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;

namespace Bilreg.Application.InventoryContext;

/// <summary>
/// Enforces that Laboratory units (LayananDkId == "41") only transact with BHP items (GroupRekDkId == "BHP").
/// </summary>
internal static class LabBhpGuard
{
    public const string LabLayananDkId = "41";
    public const string BhpGroupRekDkId = "BHP";

    public static bool IsLabUnit(LayananType? layanan) =>
        string.Equals(layanan?.LayananDk?.LayananDkId?.Trim(), LabLayananDkId, StringComparison.OrdinalIgnoreCase);

    public static bool IsBhpItem(IBrg? brg) =>
        string.Equals(brg?.GroupRekDk?.GroupRekDkId?.Trim(), BhpGroupRekDkId, StringComparison.OrdinalIgnoreCase);

    public static void EnsureBhpOnlyForLab(LayananType layanan, IEnumerable<IBrg> items)
    {
        if (!IsLabUnit(layanan))
            return;

        var nonBhpItems = items
            .Where(brg => brg is not null && !IsBhpItem(brg))
            .GroupBy(brg => brg.BrgId ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();

        if (nonBhpItems.Count == 0)
            return;

        var itemDetails = string.Join(", ", nonBhpItems.Select(brg =>
        {
            var category = string.IsNullOrWhiteSpace(brg.GroupRekDk?.GroupRekDkId)
                ? "-"
                : brg.GroupRekDk.GroupRekDkId.Trim();
            return $"'{brg.BrgName}' ({brg.BrgId}, kategori '{category}')";
        }));

        throw new InvalidOperationException(
            $"Unit Laboratorium '{layanan.LayananName}' ({layanan.LayananId}) hanya diperbolehkan untuk barang kategori BHP. Item non-BHP ditolak: {itemDetails}.");
    }
}
