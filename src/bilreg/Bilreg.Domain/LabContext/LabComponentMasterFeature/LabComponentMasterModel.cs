using Ardalis.GuardClauses;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;

namespace Bilreg.Domain.LabContext.LabComponentMasterFeature;

public record LabComponentMasterModel : ILabComponentMasterKey
{
    private readonly List<LabComponentOptionModel> _options;
    private readonly List<LabReferenceRangeRuleModel> _referenceRanges;

    #region CREATION

    public LabComponentMasterModel(
        string componentId,
        string? loincCode,
        string componentCode,
        string componentName,
        LabResultTypeEnum resultType,
        string defaultUnit,
        bool isSystem,
        bool isActive,
        string? componentNameIndonesia = null,
        LoincScaleEnum? loincScale = null,
        IEnumerable<LabComponentOptionModel>? options = null,
        IEnumerable<LabReferenceRangeRuleModel>? referenceRanges = null)
    {
        Guard.Against.NullOrWhiteSpace(componentId, nameof(componentId));
        Guard.Against.NullOrWhiteSpace(componentCode, nameof(componentCode));
        Guard.Against.NullOrWhiteSpace(componentName, nameof(componentName));

        if (loincScale.HasValue && !Enum.IsDefined(typeof(LoincScaleEnum), loincScale.Value))
            throw new ArgumentException("LoincScale is not valid.", nameof(loincScale));

        var optionList = options?.ToList() ?? [];
        if (optionList.GroupBy(x => x.SequenceNo).Any(g => g.Count() > 1))
            throw new InvalidOperationException(
                "LAB_DUPLICATE_OPTION_SEQUENCE: Option SequenceNo must be unique within a LabComponentMaster.");

        var referenceRangeList = referenceRanges?.ToList() ?? [];
        LabReferenceRangeRuleModel.ValidateRules(referenceRangeList);

        ComponentId = componentId;
        LoincCode = string.IsNullOrWhiteSpace(loincCode) ? null : loincCode.Trim();
        LoincScale = loincScale;
        ComponentCode = componentCode;
        ComponentName = componentName;
        ComponentNameIndonesia = componentNameIndonesia;
        ResultType = resultType;
        DefaultUnit = defaultUnit ?? string.Empty;
        IsSystem = isSystem;
        IsActive = isActive;
        _options = optionList;
        _referenceRanges = referenceRangeList;
    }

    public static LabComponentMasterModel Default =>
        new("-", null, "-", "-", LabResultTypeEnum.Numeric, string.Empty, false, false);

    public static ILabComponentMasterKey Key(string componentId) =>
        Default with { ComponentId = componentId };

    public static LabComponentMasterModel Create(
        string componentId,
        string? loincCode,
        string componentCode,
        string componentName,
        LabResultTypeEnum resultType,
        string defaultUnit,
        bool isSystem,
        bool isActive,
        string? componentNameIndonesia = null,
        LoincScaleEnum? loincScale = null,
        IEnumerable<LabComponentOptionModel>? options = null,
        IEnumerable<LabReferenceRangeRuleModel>? referenceRanges = null)
        => new(
            componentId,
            loincCode,
            componentCode,
            componentName,
            resultType,
            defaultUnit,
            isSystem,
            isActive,
            componentNameIndonesia,
            loincScale,
            options,
            referenceRanges);

    public LabComponentMasterModel ApplyUpdate(
        string? loincCode,
        string componentCode,
        string componentName,
        LabResultTypeEnum resultType,
        string defaultUnit,
        bool isSystem,
        bool isActive,
        string? componentNameIndonesia = null,
        LoincScaleEnum? loincScale = null,
        IEnumerable<LabComponentOptionModel>? options = null,
        IEnumerable<LabReferenceRangeRuleModel>? referenceRanges = null)
        => new(
            ComponentId,
            loincCode,
            componentCode,
            componentName,
            resultType,
            defaultUnit,
            isSystem,
            isActive,
            componentNameIndonesia,
            loincScale,
            options,
            referenceRanges);

    #endregion

    public string ComponentId { get; init; }
    public string? LoincCode { get; init; }
    public LoincScaleEnum? LoincScale { get; init; }
    public string ComponentCode { get; init; }
    public string ComponentName { get; init; }
    public string? ComponentNameIndonesia { get; init; }
    public LabResultTypeEnum ResultType { get; init; }
    public string DefaultUnit { get; init; }
    public bool IsSystem { get; init; }
    public bool IsActive { get; init; }
    public IReadOnlyList<LabComponentOptionModel> Options => _options;
    public IReadOnlyList<LabReferenceRangeRuleModel> ReferenceRanges => _referenceRanges;
}

public interface ILabComponentMasterKey
{
    string ComponentId { get; }
}
