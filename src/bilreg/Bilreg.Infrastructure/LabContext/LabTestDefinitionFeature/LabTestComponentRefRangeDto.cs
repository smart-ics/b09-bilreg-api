using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Infrastructure.LabContext.LabComponentMasterFeature;

namespace Bilreg.Infrastructure.LabContext.LabTestDefinitionFeature;

public record LabTestComponentRefRangeDto(
    string TestDefinitionId,
    int SequenceNo,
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
    public static LabTestComponentRefRangeDto FromModel(
        string testDefinitionId,
        int sequenceNo,
        LabReferenceRangeRuleModel model) =>
        new(
            TestDefinitionId: testDefinitionId,
            SequenceNo: sequenceNo,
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
            gender: LabComponentRefRangeDto.ParseGender(Gender),
            ageUnit: (LabAgeUnitEnum)AgeUnit,
            minAge: MinAge,
            maxAge: MaxAge,
            normalLow: NormalLow,
            normalHigh: NormalHigh,
            critLow: CritLow,
            critHigh: CritHigh,
            referenceRangeText: ReferenceRangeText);
}
