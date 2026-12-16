using Bilreg.Domain.LabContext.LabComponentMasterFeature;

namespace Bilreg.Infrastructure.LabContext.LabComponentMasterFeature;

public record LabComponentOptionDto(
    string ComponentId,
    int SequenceNo,
    string OptionValue,
    string OptionLabel,
    string TerminologyCode,
    string TerminologySystem,
    bool IsActive)
{
    public static LabComponentOptionDto FromModel(string componentId, LabComponentOptionModel model) =>
        new(
            ComponentId: componentId,
            SequenceNo: model.SequenceNo,
            OptionValue: model.OptionValue,
            OptionLabel: model.OptionLabel,
            TerminologyCode: model.TerminologyCode,
            TerminologySystem: model.TerminologySystem,
            IsActive: model.IsActive);

    public LabComponentOptionModel ToModel() =>
        new(
            sequenceNo: SequenceNo,
            optionValue: OptionValue,
            optionLabel: OptionLabel,
            terminologyCode: TerminologyCode,
            terminologySystem: TerminologySystem,
            isActive: IsActive);
}
