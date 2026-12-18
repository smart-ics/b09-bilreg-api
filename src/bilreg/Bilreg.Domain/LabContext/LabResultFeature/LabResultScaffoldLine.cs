using Bilreg.Domain.LabContext.LabComponentMasterFeature;

namespace Bilreg.Domain.LabContext.LabResultFeature;

/// <summary>
/// Server-owned result line structure derived from <c>LabOrderItemComponent</c> snapshots.
/// </summary>
public record LabResultScaffoldLine(
    string ComponentId,
    string ComponentCode,
    string ComponentName,
    LabResultTypeEnum ResultType,
    string Unit,
    string ReferenceRangeText,
    int SequenceNo,
    bool IsMandatory,
    string TestDefinitionId,
    string LabTestName,
    string? LoincCode = null,
    LoincScaleEnum? LoincScale = null,
    string? SnomedSpecimenCode = null,
    IReadOnlyList<LabComponentOptionModel>? Options = null,
    decimal? RefRangeLow = null,
    decimal? RefRangeHigh = null,
    decimal? CritLow = null,
    decimal? CritHigh = null);
