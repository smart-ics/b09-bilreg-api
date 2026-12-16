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
            options);
    }
}
