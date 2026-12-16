using Ardalis.GuardClauses;

namespace Bilreg.Domain.LabContext.LabComponentMasterFeature;

public record LabComponentOptionModel
{
    public LabComponentOptionModel(
        int sequenceNo,
        string optionValue,
        string optionLabel,
        string terminologyCode,
        string terminologySystem,
        bool isActive = true)
    {
        Guard.Against.NegativeOrZero(sequenceNo, nameof(sequenceNo));
        Guard.Against.NullOrWhiteSpace(optionValue, nameof(optionValue));

        SequenceNo = sequenceNo;
        OptionValue = optionValue.Trim();
        OptionLabel = string.IsNullOrWhiteSpace(optionLabel) ? OptionValue : optionLabel.Trim();
        TerminologyCode = terminologyCode?.Trim() ?? string.Empty;
        TerminologySystem = terminologySystem?.Trim() ?? string.Empty;
        IsActive = isActive;
    }

    public int SequenceNo { get; init; }
    public string OptionValue { get; init; }
    public string OptionLabel { get; init; }
    public string TerminologyCode { get; init; }
    public string TerminologySystem { get; init; }
    public bool IsActive { get; init; }
}
