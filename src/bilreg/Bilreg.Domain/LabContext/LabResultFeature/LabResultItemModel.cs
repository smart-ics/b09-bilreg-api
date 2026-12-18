using Bilreg.Domain.LabContext.LabComponentMasterFeature;

namespace Bilreg.Domain.LabContext.LabResultFeature;

public record LabResultItemModel(
    int ItemNo,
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
    LabResultFlagEnum FlagStatus,
    bool IsValueFilled = true,
    string? LoincCode = null,
    LoincScaleEnum? LoincScale = null,
    string? ResultTerminologyCode = null,
    decimal? RefRangeLow = null,
    decimal? RefRangeHigh = null,
    decimal? CritLow = null,
    decimal? CritHigh = null);
