using Bilreg.Domain.LabContext.LabComponentMasterFeature;

namespace Bilreg.Application.LabContext.LabComponentMasterFeature;

internal static class LabComponentMasterSupport
{
    public static LoincScaleEnum? ParseLoincScale(string? loincScale)
    {
        if (string.IsNullOrWhiteSpace(loincScale))
            return null;

        if (Enum.TryParse<LoincScaleEnum>(loincScale.Trim(), ignoreCase: true, out var parsed)
            && Enum.IsDefined(typeof(LoincScaleEnum), parsed))
            return parsed;

        throw new ArgumentException($"Invalid LoincScale '{loincScale}'. Allowed values: Quantitative, Ordinal, Nominal, Narrative.", nameof(loincScale));
    }

    public static IReadOnlyList<LabComponentOptionModel> ToOptionModels(
        IEnumerable<LabComponentOptionInput>? inputs)
    {
        if (inputs is null)
            return [];

        return inputs
            .Select(x => new LabComponentOptionModel(
                x.SequenceNo,
                x.OptionValue,
                x.OptionLabel,
                x.TerminologyCode,
                x.TerminologySystem,
                x.IsActive))
            .ToList();
    }

    public static LabReferenceGenderEnum ParseGender(string? gender)
    {
        if (string.IsNullOrWhiteSpace(gender))
            return LabReferenceGenderEnum.Any;

        return gender.Trim().ToUpperInvariant() switch
        {
            "ANY" or "SEMUA" => LabReferenceGenderEnum.Any,
            "MALE" or "L" => LabReferenceGenderEnum.Male,
            "FEMALE" or "P" => LabReferenceGenderEnum.Female,
            _ => throw new ArgumentException(
                $"Invalid Gender '{gender}'. Allowed values: Any, Male, Female, L, P.",
                nameof(gender))
        };
    }

    public static IReadOnlyList<LabReferenceRangeRuleModel> ToReferenceRangeModels(
        IEnumerable<LabReferenceRangeRuleInput>? inputs)
    {
        if (inputs is null)
            return [];

        return inputs
            .Select(x => new LabReferenceRangeRuleModel(
                x.RuleNo,
                ParseGender(x.Gender),
                x.AgeUnit,
                x.MinAge,
                x.MaxAge,
                x.NormalLow,
                x.NormalHigh,
                x.CritLow,
                x.CritHigh,
                x.ReferenceRangeText))
            .ToList();
    }

    public static LabReferenceRangeRuleResponse ToReferenceRangeResponse(LabReferenceRangeRuleModel model) =>
        new(
            model.RuleNo,
            model.Gender.ToString(),
            (int)model.AgeUnit,
            model.MinAge,
            model.MaxAge,
            model.NormalLow,
            model.NormalHigh,
            model.CritLow,
            model.CritHigh,
            model.ReferenceRangeText);

    public static LabComponentMasterGetResponse ToGetResponse(LabComponentMasterModel model)
    {
        var options = model.Options
            .OrderBy(o => o.SequenceNo)
            .Select(o => new LabComponentOptionResponse(
                o.SequenceNo,
                o.OptionValue,
                o.OptionLabel,
                o.TerminologyCode,
                o.TerminologySystem,
                o.IsActive))
            .ToList();

        var referenceRanges = model.ReferenceRanges
            .OrderBy(r => r.RuleNo)
            .Select(ToReferenceRangeResponse)
            .ToList();

        return new LabComponentMasterGetResponse(
            model.ComponentId,
            model.LoincCode,
            model.ComponentCode,
            model.ComponentName,
            model.ComponentNameIndonesia,
            (int)model.ResultType,
            model.DefaultUnit,
            model.IsSystem,
            model.IsActive,
            model.LoincScale?.ToString(),
            options,
            referenceRanges);
    }
}
