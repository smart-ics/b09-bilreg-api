using Bilreg.Domain.LabContext.LabComponentMasterFeature;

namespace Bilreg.Infrastructure.LabContext.LabComponentMasterFeature;

public record LabComponentRefRangeDto(
    string ComponentId,
    int RuleNo,
    string Gender,
    int AgeUnit,
    decimal MinAge,
    decimal? MaxAge,
    decimal? NormalLow,
    decimal? NormalHigh,
    decimal? CritLow,
    decimal? CritHigh,
    string ReferenceRangeText)
{
    public static LabComponentRefRangeDto FromModel(string componentId, LabReferenceRangeRuleModel model) =>
        new(
            ComponentId: componentId,
            RuleNo: model.RuleNo,
            Gender: model.Gender.ToString(),
            AgeUnit: (int)model.AgeUnit,
            MinAge: model.MinAge,
            MaxAge: model.MaxAge,
            NormalLow: model.NormalLow,
            NormalHigh: model.NormalHigh,
            CritLow: model.CritLow,
            CritHigh: model.CritHigh,
            ReferenceRangeText: model.ReferenceRangeText);

    public LabReferenceRangeRuleModel ToModel() =>
        new(
            ruleNo: RuleNo,
            gender: ParseGender(Gender),
            ageUnit: (LabAgeUnitEnum)AgeUnit,
            minAge: MinAge,
            maxAge: MaxAge,
            normalLow: NormalLow,
            normalHigh: NormalHigh,
            critLow: CritLow,
            critHigh: CritHigh,
            referenceRangeText: ReferenceRangeText);

    internal static LabReferenceGenderEnum ParseGender(string? gender)
    {
        if (string.IsNullOrWhiteSpace(gender))
            return LabReferenceGenderEnum.Any;

        return gender.Trim().ToUpperInvariant() switch
        {
            "ANY" or "SEMUA" => LabReferenceGenderEnum.Any,
            "MALE" or "L" => LabReferenceGenderEnum.Male,
            "FEMALE" or "P" => LabReferenceGenderEnum.Female,
            _ => throw new ArgumentException($"Invalid Gender '{gender}'.", nameof(gender))
        };
    }
}
