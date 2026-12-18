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
        string referenceRangeText,
        decimal? refRangeLow = null,
        decimal? refRangeHigh = null,
        decimal? critLow = null,
        decimal? critHigh = null)
    {
        if (resultType == LabResultTypeEnum.Numeric)
            return ComputeNumeric(numericValue, referenceRangeText, refRangeLow, refRangeHigh, critLow, critHigh);

        if (resultType == LabResultTypeEnum.Text || resultType == LabResultTypeEnum.Option)
            return ComputeQualitative(resultType, textValue, optionValue, referenceRangeText);

        return LabResultFlagEnum.Normal;
    }

    private static readonly HashSet<string> EmptyQualitativeRefPlaceholders =
        new(StringComparer.OrdinalIgnoreCase) { "-", "—", "–", "n/a", "na", "null", "none", "." };

    private static readonly Dictionary<string, string> QualitativeSynonyms =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["negatif"] = "negative",
            ["negative"] = "negative",
            ["positif"] = "positive",
            ["positive"] = "positive",
            ["non-reaktif"] = "non-reactive",
            ["non reaktif"] = "non-reactive",
            ["non reactive"] = "non-reactive",
            ["non-reactive"] = "non-reactive",
            ["reaktif"] = "reactive",
            ["reactive"] = "reactive",
        };

    private static string NormalizeQualitativeToken(string raw)
    {
        var stripped = Regex.Replace(raw.Trim(), @"\s*\([^)]*\)\s*", " ");
        var collapsed = Regex.Replace(stripped, @"\s+", " ").Trim().ToLowerInvariant();
        return QualitativeSynonyms.TryGetValue(collapsed, out var mapped) ? mapped : collapsed;
    }

    private static LabResultFlagEnum ComputeQualitative(
        LabResultTypeEnum resultType,
        string? textValue,
        string? optionValue,
        string referenceRangeText)
    {
        var actualValue = (resultType == LabResultTypeEnum.Option ? optionValue : textValue)?.Trim() ?? string.Empty;
        var refText = (referenceRangeText ?? string.Empty).Trim();

        if (actualValue.Length == 0 || refText.Length == 0 || EmptyQualitativeRefPlaceholders.Contains(refText))
            return LabResultFlagEnum.Normal;

        var normalizedActual = NormalizeQualitativeToken(actualValue);
        if (string.Equals(normalizedActual, NormalizeQualitativeToken(refText), StringComparison.OrdinalIgnoreCase))
            return LabResultFlagEnum.Normal;

        var tokens = refText.Split(['/', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Any(token => string.Equals(normalizedActual, NormalizeQualitativeToken(token), StringComparison.OrdinalIgnoreCase)))
            return LabResultFlagEnum.Normal;

        return LabResultFlagEnum.High;
    }

    private static LabResultFlagEnum ComputeNumeric(
        decimal numericValue,
        string referenceRangeText,
        decimal? refRangeLow,
        decimal? refRangeHigh,
        decimal? critLow,
        decimal? critHigh)
    {
        if (critLow.HasValue && numericValue < critLow.Value)
            return LabResultFlagEnum.Critical;
        if (critHigh.HasValue && numericValue > critHigh.Value)
            return LabResultFlagEnum.Critical;

        if (refRangeLow.HasValue || refRangeHigh.HasValue)
        {
            if (refRangeLow.HasValue && numericValue < refRangeLow.Value)
                return LabResultFlagEnum.Low;
            if (refRangeHigh.HasValue && numericValue > refRangeHigh.Value)
                return LabResultFlagEnum.High;
            return LabResultFlagEnum.Normal;
        }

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
