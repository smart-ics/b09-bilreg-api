using Bilreg.Domain.LabContext.LabComponentMasterFeature;

namespace Bilreg.Domain.LabContext.LabResultFeature;

/// <summary>
/// Fully resolved result line (server scaffold + client value) for aggregate persistence.
/// </summary>
public record LabResultItemCapture(
    string ComponentId,
    string TestId,
    string TestName,
    string ComponentCode,
    string ComponentName,
    int SequenceNo,
    LabResultTypeEnum ResultType,
    decimal NumericValue,
    string TextValue,
    string OptionValue,
    string NarrativeValue,
    string Unit,
    string ReferenceRangeText,
    bool IsMandatory,
    bool IsValueFilled = true,
    LabResultFlagEnum? FlagStatusOverride = null,
    string? LoincCode = null,
    LoincScaleEnum? LoincScale = null,
    string? ResultTerminologyCode = null,
    decimal? RefRangeLow = null,
    decimal? RefRangeHigh = null,
    decimal? CritLow = null,
    decimal? CritHigh = null);
