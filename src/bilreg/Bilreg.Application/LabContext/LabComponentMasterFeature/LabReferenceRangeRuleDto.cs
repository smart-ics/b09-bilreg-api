using Bilreg.Domain.LabContext.LabComponentMasterFeature;

namespace Bilreg.Application.LabContext.LabComponentMasterFeature;

public record LabReferenceRangeRuleInput(
    int RuleNo,
    string Gender,
    LabAgeUnitEnum AgeUnit,
    decimal MinAge,
    decimal? MaxAge,
    decimal? NormalLow,
    decimal? NormalHigh,
    decimal? CritLow = null,
    decimal? CritHigh = null,
    string? ReferenceRangeText = null);

public record LabReferenceRangeRuleResponse(
    int RuleNo,
    string Gender,
    int AgeUnit,
    decimal MinAge,
    decimal? MaxAge,
    decimal? NormalLow,
    decimal? NormalHigh,
    decimal? CritLow,
    decimal? CritHigh,
    string ReferenceRangeText);
