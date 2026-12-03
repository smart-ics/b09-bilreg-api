using System.Globalization;
using System.Text.RegularExpressions;

namespace Bilreg.Domain.LabContext.LabResultFeature;

public static class LabResultFlagging
{
    /// <summary>
    /// Pragmatic auto-flag: numeric vs simple reference text only; otherwise Normal.
    /// </summary>
    public static LabResultFlagEnum Compute(LabResultTypeEnum resultType, decimal numericValue, string referenceRangeText)
        => Compute(resultType, numericValue, textValue: null, optionValue: null, referenceRangeText);

    /// <summary>
    /// Pragmatic auto-flag for numeric and qualitative (Text/Option) results; Narrative always returns Normal.
    /// </summary>
    public static LabResultFlagEnum Compute(
        LabResultTypeEnum resultType,
        decimal numericValue,
        string? textValue,
        string? optionValue,
        string referenceRangeText)
    {
        if (resultType == LabResultTypeEnum.Numeric)
            return ComputeNumeric(numericValue, referenceRangeText);

        if (resultType == LabResultTypeEnum.Text || resultType == LabResultTypeEnum.Option)
            return ComputeQualitative(resultType, textValue, optionValue, referenceRangeText);

        return LabResultFlagEnum.Normal;
    }

    private static LabResultFlagEnum ComputeQualitative(
        LabResultTypeEnum resultType,
        string? textValue,
        string? optionValue,
        string referenceRangeText)
    {
        var actualValue = (resultType == LabResultTypeEnum.Option ? optionValue : textValue)?.Trim() ?? string.Empty;
        var refText = (referenceRangeText ?? string.Empty).Trim();

        if (actualValue.Length == 0 || refText.Length == 0)
            return LabResultFlagEnum.Normal;

        if (string.Equals(actualValue, refText, StringComparison.OrdinalIgnoreCase))
            return LabResultFlagEnum.Normal;

        var tokens = refText.Split(['/', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Any(token => string.Equals(actualValue, token, StringComparison.OrdinalIgnoreCase)))
            return LabResultFlagEnum.Normal;

        return LabResultFlagEnum.High;
    }

    private static LabResultFlagEnum ComputeNumeric(decimal numericValue, string referenceRangeText)
    {

        var text = (referenceRangeText ?? string.Empty).Trim();
        if (text.Length == 0)
            return LabResultFlagEnum.Normal;

        text = text.Replace('–', '-').Replace('—', '-');

        // Range: "3.5-5.5" or "3.5 - 5.5"
        var rangeMatch = Regex.Match(text, @"^\s*(\d+(?:\.\d+)?)\s*-\s*(\d+(?:\.\d+)?)\s*$");
        if (rangeMatch.Success
            && decimal.TryParse(rangeMatch.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var lo)
            && decimal.TryParse(rangeMatch.Groups[2].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var hi)
            && hi >= lo)
        {
            if (numericValue < lo)
                return LabResultFlagEnum.Low;
            if (numericValue > hi)
                return LabResultFlagEnum.High;
            return LabResultFlagEnum.Normal;
        }

        // Upper bound: "< 5" or "<5" or "≤ 5"
        var ltMatch = Regex.Match(text, @"^\s*[<≤]\s*(\d+(?:\.\d+)?)\s*$");
        if (ltMatch.Success
            && decimal.TryParse(ltMatch.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var upper))
        {
            if (numericValue >= upper)
                return LabResultFlagEnum.High;
            return LabResultFlagEnum.Normal;
        }

        // Lower bound: "> 10" or ">10"
        var gtMatch = Regex.Match(text, @"^\s*[>≥]\s*(\d+(?:\.\d+)?)\s*$");
        if (gtMatch.Success
            && decimal.TryParse(gtMatch.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var lower))
        {
            if (numericValue <= lower)
                return LabResultFlagEnum.Low;
            return LabResultFlagEnum.Normal;
        }

        return LabResultFlagEnum.Normal;
    }
}
