using System.Globalization;
using Bilreg.Domain.PaymentContext.KasirFeature;
using FluentValidation;

namespace Bilreg.Application.PaymentContext.KasirFeature;

public class ListKasirShiftHistoryValidator : AbstractValidator<ListKasirShiftHistoryQuery>
{
    public ListKasirShiftHistoryValidator()
    {
        RuleFor(x => x.TglDari)
            .Must(BeValidDate)
            .When(x => !string.IsNullOrWhiteSpace(x.TglDari))
            .WithMessage("TglDari harus berformat yyyy-MM-dd.");

        RuleFor(x => x.TglSampai)
            .Must(BeValidDate)
            .When(x => !string.IsNullOrWhiteSpace(x.TglSampai))
            .WithMessage("TglSampai harus berformat yyyy-MM-dd.");

        RuleFor(x => x)
            .Must(x => string.CompareOrdinal(x.TglDari!.Trim(), x.TglSampai!.Trim()) <= 0)
            .When(x => !string.IsNullOrWhiteSpace(x.TglDari) && !string.IsNullOrWhiteSpace(x.TglSampai)
                && BeValidDate(x.TglDari) && BeValidDate(x.TglSampai))
            .WithMessage("TglDari tidak boleh lebih besar dari TglSampai.");

        RuleFor(x => x.StatusShift)
            .Must(BeValidStatusShift)
            .When(x => !string.IsNullOrWhiteSpace(x.StatusShift))
            .WithMessage($"StatusShift harus {KasirConst.StatusShiftBuka} atau {KasirConst.StatusShiftTutup}.");
    }

    private static bool BeValidDate(string? value)
    {
        return DateTime.TryParseExact(
            value?.Trim(),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out _);
    }

    private static bool BeValidStatusShift(string? status)
    {
        var normalized = status?.Trim().ToUpperInvariant();
        return normalized == KasirConst.StatusShiftBuka || normalized == KasirConst.StatusShiftTutup;
    }
}
