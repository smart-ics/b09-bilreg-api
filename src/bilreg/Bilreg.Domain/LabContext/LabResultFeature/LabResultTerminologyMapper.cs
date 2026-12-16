using System.Globalization;
using System.Text.RegularExpressions;
using Bilreg.Domain.LabContext.LabComponentMasterFeature;

namespace Bilreg.Domain.LabContext.LabResultFeature;

public static class LabResultTerminologyMapper
{
    public const string Hl7ObservationInterpretationSystem =
        "https://terminology.hl7.org/6.0.2/CodeSystem-v3-ObservationInterpretation.html";

    /// <summary>
    /// Deterministic mapping from <see cref="LabResultFlagEnum"/> to HL7 v3 ObservationInterpretation code.
    /// </summary>
    public static string ToHl7ObservationInterpretation(
        LabResultFlagEnum flag,
        decimal? numericValue = null,
        string? referenceRangeText = null)
    {
        return flag switch
        {
            LabResultFlagEnum.Normal => "N",
            LabResultFlagEnum.Low => "L",
            LabResultFlagEnum.High => "H",
            LabResultFlagEnum.Critical => ResolveCriticalDirection(numericValue, referenceRangeText),
            _ => "N"
        };
    }

    public static string? ResolveResultTerminologyCode(
        LoincScaleEnum? loincScale,
        LabResultFlagEnum flag,
        string? manualOverrideCode,
        decimal? numericValue = null,
        string? referenceRangeText = null)
    {
        if (!string.IsNullOrWhiteSpace(manualOverrideCode))
            return manualOverrideCode.Trim();

        if (loincScale == LoincScaleEnum.Narrative)
            return null;

        if (loincScale == LoincScaleEnum.Quantitative)
            return ToHl7ObservationInterpretation(flag, numericValue, referenceRangeText);

        return null;
    }

    private static string ResolveCriticalDirection(decimal? numericValue, string? referenceRangeText)
    {
        if (!numericValue.HasValue || string.IsNullOrWhiteSpace(referenceRangeText))
            return "AA";

        var text = referenceRangeText.Trim().Replace('–', '-').Replace('—', '-');

        var rangeMatch = Regex.Match(text, @"^\s*(\d+(?:\.\d+)?)\s*-\s*(\d+(?:\.\d+)?)\s*$");
        if (rangeMatch.Success
            && decimal.TryParse(rangeMatch.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var lo)
            && decimal.TryParse(rangeMatch.Groups[2].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var hi)
            && hi >= lo)
        {
            if (numericValue.Value < lo)
                return "LL";
            if (numericValue.Value > hi)
                return "HH";
            return "AA";
        }

        var ltMatch = Regex.Match(text, @"^\s*[<≤]\s*(\d+(?:\.\d+)?)\s*$");
        if (ltMatch.Success
            && decimal.TryParse(ltMatch.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var upper)
            && numericValue.Value >= upper)
        {
            return "HH";
        }

        var gtMatch = Regex.Match(text, @"^\s*[>≥]\s*(\d+(?:\.\d+)?)\s*$");
        if (gtMatch.Success
            && decimal.TryParse(gtMatch.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var lower)
            && numericValue.Value <= lower)
        {
            return "LL";
        }

        return "AA";
    }
}
