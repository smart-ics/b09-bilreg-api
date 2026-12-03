using Bilreg.Domain.PaymentContext.KasirFeature;

namespace Bilreg.Application.PaymentContext.KasirFeature;

public record KasirPaymentMethodSummaryDto(
    string MetodeBayar,
    decimal TotalTerima,
    int JumlahTrsTerima,
    decimal TotalKeluar,
    int JumlahTrsKeluar)
{
    public static IReadOnlyList<KasirPaymentMethodSummaryDto> BuildSummaryList(IEnumerable<TrsKasirModel>? trsList)
    {
        var berhasilList = (trsList ?? Enumerable.Empty<TrsKasirModel>())
            .Where(t => t.StatusTrs == KasirConst.StatusTrsBerhasil)
            .ToList();

        var result = new List<KasirPaymentMethodSummaryDto>(KasirConst.AllowedMetodeBayar.Length);

        foreach (var metode in KasirConst.AllowedMetodeBayar)
        {
            var terimaTrs = berhasilList
                .Where(t => t.JenisTrs == KasirConst.JenisTrsTerima
                    && (t.Payments ?? Enumerable.Empty<TrsKasirPaymentType>())
                        .Any(p => p.MetodeBayar.Equals(metode, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            var keluarTrs = berhasilList
                .Where(t => t.JenisTrs == KasirConst.JenisTrsKeluar
                    && (t.Payments ?? Enumerable.Empty<TrsKasirPaymentType>())
                        .Any(p => p.MetodeBayar.Equals(metode, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            var totalTerima = terimaTrs.Sum(t => (t.Payments ?? Enumerable.Empty<TrsKasirPaymentType>())
                .Where(p => p.MetodeBayar.Equals(metode, StringComparison.OrdinalIgnoreCase))
                .Sum(p => p.NilaiNetto));

            var totalKeluar = keluarTrs.Sum(t => (t.Payments ?? Enumerable.Empty<TrsKasirPaymentType>())
                .Where(p => p.MetodeBayar.Equals(metode, StringComparison.OrdinalIgnoreCase))
                .Sum(p => p.NilaiNetto));

            result.Add(new KasirPaymentMethodSummaryDto(
                MetodeBayar: metode,
                TotalTerima: totalTerima,
                JumlahTrsTerima: terimaTrs.Count,
                TotalKeluar: totalKeluar,
                JumlahTrsKeluar: keluarTrs.Count));
        }

        return result.AsReadOnly();
    }
}
