namespace Bilreg.Application.LabContext.LabComponentMasterFeature;

public record LabComponentOptionInput(
    int SequenceNo,
    string OptionValue,
    string OptionLabel,
    string TerminologyCode,
    string TerminologySystem,
    bool IsActive = true);

public record LabComponentOptionResponse(
    int SequenceNo,
    string OptionValue,
    string OptionLabel,
    string TerminologyCode,
    string TerminologySystem,
    bool IsActive);
