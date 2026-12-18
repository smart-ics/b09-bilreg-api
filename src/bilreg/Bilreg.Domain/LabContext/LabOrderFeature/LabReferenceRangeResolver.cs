using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabTestDefinitionFeature;

namespace Bilreg.Domain.LabContext.LabOrderFeature;

public record LabResolvedReferenceRange(
    string ReferenceRangeText,
    decimal? RefRangeLow,
    decimal? RefRangeHigh,
    decimal? CritLow,
    decimal? CritHigh)
{
    public static LabResolvedReferenceRange Empty => new(string.Empty, null, null, null, null);
}

/// <summary>
/// Pure domain service that resolves the best matching reference range rule for a patient's demographics.
/// </summary>
public static class LabReferenceRangeResolver
{
    public static LabResolvedReferenceRange Resolve(
        LabComponentMasterModel componentMaster,
        LabTestComponentModel? testComponent,
        string? gender,
        DateTime birthDate,
        DateTime orderTimestamp)
    {
        ArgumentNullException.ThrowIfNull(componentMaster);

        var parsedGender = ParseGender(gender);
        var (hasValidAge, ageInDays, ageInMonths, ageInYears) = CalculateExactAge(birthDate, orderTimestamp);

        if (testComponent is not null && testComponent.ReferenceRangeOverrides.Count > 0)
        {
            var matchedOverride = MatchRule(
                testComponent.ReferenceRangeOverrides,
                parsedGender,
                hasValidAge,
                ageInDays,
                ageInMonths,
                ageInYears);

            if (matchedOverride is not null)
                return FromRule(matchedOverride);
        }

        if (testComponent is not null && !string.IsNullOrWhiteSpace(testComponent.ReferenceRangeOverride))
        {
            return new LabResolvedReferenceRange(
                testComponent.ReferenceRangeOverride.Trim(),
                null,
                null,
                null,
                null);
        }

        if (componentMaster.ReferenceRanges.Count > 0)
        {
            var matchedMaster = MatchRule(
                componentMaster.ReferenceRanges,
                parsedGender,
                hasValidAge,
                ageInDays,
                ageInMonths,
                ageInYears);

            if (matchedMaster is not null)
                return FromRule(matchedMaster);
        }

        return LabResolvedReferenceRange.Empty;
    }

    public static LabReferenceGenderEnum? ParseGender(string? gender)
    {
        if (string.IsNullOrWhiteSpace(gender))
            return null;

        var normalized = gender.Trim().ToUpperInvariant();
        return normalized switch
        {
            "L" or "LAKI-LAKI" or "M" or "MALE" => LabReferenceGenderEnum.Male,
            "P" or "PEREMPUAN" or "F" or "FEMALE" => LabReferenceGenderEnum.Female,
            _ => null
        };
    }

    public static (bool IsValid, decimal Days, int Months, int Years) CalculateExactAge(
        DateTime birthDate,
        DateTime orderTimestamp)
    {
        if (birthDate == default || birthDate.Year == 3000)
            return (false, 0m, 0, 0);

        var birth = birthDate.Date;
        var orderDate = orderTimestamp.Date;
        if (orderDate < birth)
            return (false, 0m, 0, 0);

        var days = (decimal)(orderDate - birth).TotalDays;

        var months = (orderDate.Year - birth.Year) * 12 + (orderDate.Month - birth.Month);
        if (orderDate.Day < birth.Day)
            months--;

        var years = orderDate.Year - birth.Year;
        if (orderDate.Month < birth.Month || (orderDate.Month == birth.Month && orderDate.Day < birth.Day))
            years--;

        return (true, days, Math.Max(0, months), Math.Max(0, years));
    }

    private static LabReferenceRangeRuleModel? MatchRule(
        IReadOnlyList<LabReferenceRangeRuleModel> rules,
        LabReferenceGenderEnum? parsedGender,
        bool hasValidAge,
        decimal ageInDays,
        int ageInMonths,
        int ageInYears)
    {
        // 1. Gender + Age
        if (parsedGender.HasValue && hasValidAge)
        {
            var genderAgeMatch = rules.FirstOrDefault(r =>
                r.Gender == parsedGender.Value
                && MatchesAge(r, ageInDays, ageInMonths, ageInYears));

            if (genderAgeMatch is not null)
                return genderAgeMatch;
        }

        // 2. Any + Age (excluding general Any without age bounds)
        if (hasValidAge)
        {
            var anyAgeMatch = rules.FirstOrDefault(r =>
                r.Gender == LabReferenceGenderEnum.Any
                && !r.IsGeneralAny
                && MatchesAge(r, ageInDays, ageInMonths, ageInYears));

            if (anyAgeMatch is not null)
                return anyAgeMatch;
        }

        // 3. General Any (no age bounds)
        return rules.FirstOrDefault(r => r.IsGeneralAny);
    }

    private static bool MatchesAge(
        LabReferenceRangeRuleModel rule,
        decimal ageInDays,
        int ageInMonths,
        int ageInYears)
    {
        var ageInUnit = rule.AgeUnit switch
        {
            LabAgeUnitEnum.Day => ageInDays,
            LabAgeUnitEnum.Month => ageInMonths,
            LabAgeUnitEnum.Year => ageInYears,
            _ => throw new ArgumentOutOfRangeException(nameof(rule.AgeUnit), rule.AgeUnit, "Unsupported age unit.")
        };

        return ageInUnit >= rule.MinAge && (!rule.MaxAge.HasValue || ageInUnit < rule.MaxAge.Value);
    }

    private static LabResolvedReferenceRange FromRule(LabReferenceRangeRuleModel rule) =>
        new(rule.ReferenceRangeText, rule.NormalLow, rule.NormalHigh, rule.CritLow, rule.CritHigh);
}
