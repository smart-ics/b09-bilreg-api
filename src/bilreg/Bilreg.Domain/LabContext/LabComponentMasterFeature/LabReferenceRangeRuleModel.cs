using System.Globalization;
using Ardalis.GuardClauses;

namespace Bilreg.Domain.LabContext.LabComponentMasterFeature;

/// <summary>
/// Structured reference range rule scoped by gender and half-open age interval [MinAge, MaxAge).
/// </summary>
public record LabReferenceRangeRuleModel
{
    private const decimal DaysPerMonth = 30m;
    private const decimal DaysPerYear = 365m;

    public LabReferenceRangeRuleModel(
        int ruleNo,
        LabReferenceGenderEnum gender,
        LabAgeUnitEnum ageUnit,
        decimal minAge,
        decimal? maxAge,
        decimal? normalLow,
        decimal? normalHigh,
        decimal? critLow = null,
        decimal? critHigh = null,
        string? referenceRangeText = null)
    {
        Guard.Against.OutOfRange(ruleNo, nameof(ruleNo), 1, int.MaxValue);

        if (!Enum.IsDefined(typeof(LabReferenceGenderEnum), gender))
            throw new ArgumentException("Gender is not valid.", nameof(gender));

        if (!Enum.IsDefined(typeof(LabAgeUnitEnum), ageUnit))
            throw new ArgumentException("AgeUnit is not valid.", nameof(ageUnit));

        if (minAge < 0m)
            throw new ArgumentOutOfRangeException(nameof(minAge), "LAB_INVALID_AGE_RANGE: MinAge must be >= 0.");

        if (maxAge.HasValue && minAge >= maxAge.Value)
            throw new ArgumentException("LAB_INVALID_AGE_RANGE: MinAge must be < MaxAge.", nameof(maxAge));

        if (normalLow.HasValue && normalHigh.HasValue && normalLow.Value > normalHigh.Value)
            throw new ArgumentException("LAB_INVALID_NORMAL_RANGE: NormalLow must be <= NormalHigh.", nameof(normalHigh));

        if (critLow.HasValue && normalLow.HasValue && critLow.Value >= normalLow.Value)
            throw new ArgumentException("LAB_INVALID_CRIT_RANGE: CritLow must be < NormalLow.", nameof(critLow));

        if (critHigh.HasValue && normalHigh.HasValue && critHigh.Value <= normalHigh.Value)
            throw new ArgumentException("LAB_INVALID_CRIT_RANGE: CritHigh must be > NormalHigh.", nameof(critHigh));

        if (critLow.HasValue && critHigh.HasValue && critLow.Value >= critHigh.Value)
            throw new ArgumentException("LAB_INVALID_CRIT_RANGE: CritLow must be < CritHigh.", nameof(critHigh));

        RuleNo = ruleNo;
        Gender = gender;
        AgeUnit = ageUnit;
        MinAge = minAge;
        MaxAge = maxAge;
        NormalLow = normalLow;
        NormalHigh = normalHigh;
        CritLow = critLow;
        CritHigh = critHigh;
        ReferenceRangeText = string.IsNullOrWhiteSpace(referenceRangeText)
            ? FormatNumericRangeText(normalLow, normalHigh)
            : referenceRangeText.Trim();
    }

    public int RuleNo { get; init; }
    public LabReferenceGenderEnum Gender { get; init; }
    public LabAgeUnitEnum AgeUnit { get; init; }
    public decimal MinAge { get; init; }
    public decimal? MaxAge { get; init; }
    public decimal? NormalLow { get; init; }
    public decimal? NormalHigh { get; init; }
    public decimal? CritLow { get; init; }
    public decimal? CritHigh { get; init; }
    public string ReferenceRangeText { get; init; }

    public decimal StartDays => ToDayEquivalent(MinAge, AgeUnit);

    public decimal EndDays => MaxAge.HasValue
        ? ToDayEquivalent(MaxAge.Value, AgeUnit)
        : decimal.MaxValue;

    public bool IsGeneralAny =>
        Gender == LabReferenceGenderEnum.Any && MinAge == 0m && !MaxAge.HasValue;

    public static decimal ToDayEquivalent(decimal age, LabAgeUnitEnum unit) => unit switch
    {
        LabAgeUnitEnum.Day => age,
        LabAgeUnitEnum.Month => age * DaysPerMonth,
        LabAgeUnitEnum.Year => age * DaysPerYear,
        _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "Unsupported age unit.")
    };

    public static string FormatNumericRangeText(decimal? normalLow, decimal? normalHigh)
    {
        if (normalLow.HasValue && normalHigh.HasValue)
            return $"{normalLow.Value.ToString(CultureInfo.InvariantCulture)} - {normalHigh.Value.ToString(CultureInfo.InvariantCulture)}";

        if (!normalLow.HasValue && normalHigh.HasValue)
            return $"< {normalHigh.Value.ToString(CultureInfo.InvariantCulture)}";

        if (normalLow.HasValue && !normalHigh.HasValue)
            return $"> {normalLow.Value.ToString(CultureInfo.InvariantCulture)}";

        return string.Empty;
    }

    public static void ValidateRules(IEnumerable<LabReferenceRangeRuleModel> rules)
    {
        var ruleList = rules.ToList();
        if (ruleList.Count == 0)
            return;

        if (ruleList.GroupBy(x => x.RuleNo).Any(g => g.Count() > 1))
            throw new InvalidOperationException(
                "LAB_DUPLICATE_RULE_NO: RuleNo must be unique within a reference range rule set.");

        if (ruleList.Count(x => x.IsGeneralAny) > 1)
            throw new InvalidOperationException(
                "LAB_OVERLAPPING_REFERENCE_RANGE: Only one general 'Any' rule (MinAge = 0, MaxAge = null) is allowed.");

        foreach (var group in ruleList.Where(x => !x.IsGeneralAny).GroupBy(x => x.Gender))
        {
            var ordered = group.OrderBy(x => x.StartDays).ThenBy(x => x.EndDays).ToList();
            for (var i = 1; i < ordered.Count; i++)
            {
                var prev = ordered[i - 1];
                var curr = ordered[i];
                if (prev.StartDays < curr.EndDays && curr.StartDays < prev.EndDays)
                {
                    throw new InvalidOperationException(
                        $"LAB_OVERLAPPING_REFERENCE_RANGE: Age range for Gender '{group.Key}' overlaps between RuleNo {prev.RuleNo} and RuleNo {curr.RuleNo}.");
                }
            }
        }
    }
}
