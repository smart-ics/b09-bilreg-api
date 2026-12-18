using Ardalis.GuardClauses;
using Bilreg.Domain.LabContext.LabComponentMasterFeature;

namespace Bilreg.Domain.LabContext.LabTestDefinitionFeature;

public record LabTestComponentModel
{
    private readonly List<LabReferenceRangeRuleModel> _referenceRangeOverrides;

    #region CREATION

    public LabTestComponentModel(
        int sequenceNo,
        string componentId,
        string referenceRangeOverride,
        bool requiredFlagging,
        bool isMandatory,
        IEnumerable<LabReferenceRangeRuleModel>? referenceRangeOverrides = null)
    {
        Guard.Against.OutOfRange(sequenceNo, nameof(sequenceNo), 1, int.MaxValue);
        Guard.Against.NullOrWhiteSpace(componentId, nameof(componentId));

        if (!LabMasterIdFormat.IsValidMlc(componentId))
            throw new ArgumentException(
                "LAB_INVALID_MLC_FORMAT: ComponentId must be MLC + 4 uppercase hex.",
                nameof(componentId));

        var overrideList = referenceRangeOverrides?.ToList() ?? [];
        LabReferenceRangeRuleModel.ValidateRules(overrideList);

        SequenceNo = sequenceNo;
        ComponentId = componentId;
        ReferenceRangeOverride = referenceRangeOverride ?? string.Empty;
        RequiredFlagging = requiredFlagging;
        IsMandatory = isMandatory;
        _referenceRangeOverrides = overrideList;
    }

    public static LabTestComponentModel Default =>
        new(1, "-", string.Empty, false, false);

    #endregion

    public int SequenceNo { get; init; }
    public string ComponentId { get; init; }
    public string ReferenceRangeOverride { get; init; }
    public bool RequiredFlagging { get; init; }
    public bool IsMandatory { get; init; }
    public IReadOnlyList<LabReferenceRangeRuleModel> ReferenceRangeOverrides => _referenceRangeOverrides;
}
