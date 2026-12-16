namespace Bilreg.Application.LabContext.LabResultFeature;

/// <summary>
/// Unified outbound JSON payload contract pushed from BILREG to a054_emr25_api
/// endpoint POST /api/Label/syncHasilLab (architecture TD-03).
/// </summary>
public record LabEmrLabelSyncPayload
{
    public string ReffId { get; init; } = string.Empty;
    public string RegId { get; init; } = string.Empty;
    public string PasienId { get; init; } = string.Empty;
    public string PasienName { get; init; } = string.Empty;
    public string OrderId { get; init; } = string.Empty;
    public string OrderNo { get; init; } = string.Empty;
    public string ResultDocumentId { get; init; } = string.Empty;
    public int VersionNo { get; init; }
    public string Discipline { get; init; } = string.Empty;
    public DateTime TglJamHasil { get; init; }
    public string DokterPerujukId { get; init; } = string.Empty;
    public string DokterPerujukName { get; init; } = string.Empty;
    public string LayananPerujukId { get; init; } = string.Empty;
    public string LayananPerujukName { get; init; } = string.Empty;
    public string VerifiedUserId { get; init; } = string.Empty;
    public string VerifiedUserName { get; init; } = string.Empty;
    public bool IsVerified { get; init; } = true;
    public string ExpertiseNote { get; init; } = string.Empty;
    public string CriticalNote { get; init; } = string.Empty;

    public IReadOnlyList<LabEmrLabelPkItemPayload> PkItems { get; init; } = [];
    public LabEmrLabelPaPayload? PaPayload { get; init; }
    public LabEmrLabelMicroPayload? MicroPayload { get; init; }
}

/// <summary>
/// Clinical Pathology (PK) result parameter item within <see cref="LabEmrLabelSyncPayload"/>.
/// </summary>
public record LabEmrLabelPkItemPayload
{
    public string TestDepartement { get; init; } = string.Empty;
    public string TestGroup { get; init; } = string.Empty;
    public string TestId { get; init; } = string.Empty;
    public string TestName { get; init; } = string.Empty;
    public string ComponentId { get; init; } = string.Empty;
    public string ComponentCode { get; init; } = string.Empty;
    public string ComponentName { get; init; } = string.Empty;
    public string ResultValue { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;
    public string ReferenceRange { get; init; } = string.Empty;
    public string Flag { get; init; } = string.Empty;
    public string Note { get; init; } = string.Empty;
    public string Method { get; init; } = string.Empty;
    public string ValidatorName { get; init; } = string.Empty;
    public bool IsPending { get; init; }
}

/// <summary>
/// Anatomical Pathology (PA) narrative and coding payload aligned with Oware LabPaResultModel (TD-03).
/// </summary>
public record LabEmrLabelPaPayload
{
    public string CaseNumber { get; init; } = string.Empty;
    public string SlideNo { get; init; } = string.Empty;
    public string SpecimenSite { get; init; } = string.Empty;
    public string SpecimenAdequacy { get; init; } = string.Empty;
    public string ClinicalDiagnosis { get; init; } = string.Empty;
    public string ProcedureType { get; init; } = string.Empty;
    public string Macroscopic { get; init; } = string.Empty;
    public string Microscopic { get; init; } = string.Empty;
    public string Conclusion { get; init; } = string.Empty;
    public string Recommendation { get; init; } = string.Empty;
    public string ReceivedDate { get; init; } = string.Empty;
    public string ExamDate { get; init; } = string.Empty;
    public string CompletedDate { get; init; } = string.Empty;
    public bool CancerRegistry { get; init; }
    public string IcdOTopography { get; init; } = string.Empty;
    public string IcdOMorphology { get; init; } = string.Empty;
    public string CancerModule { get; init; } = string.Empty;
}

/// <summary>
/// Microbiology (MICRO) structured payload aligned with Oware LabMicroResultModel (TD-03).
/// </summary>
public record LabEmrLabelMicroPayload
{
    public string Specimen { get; init; } = string.Empty;
    public IReadOnlyList<LabEmrLabelMicroObservationPayload> Observations { get; init; } = [];
    public LabEmrLabelMicroCulturePayload? Culture { get; init; }
    public string? Conclusion { get; init; }
    public string? Recommendation { get; init; }
}

public record LabEmrLabelMicroObservationPayload(
    string ObservationName,
    string Result,
    string? Unit = null,
    string? ReferenceRange = null,
    string? Notes = null);

public record LabEmrLabelMicroCulturePayload(
    string GrowthStatus,
    string? GrowthDescription,
    string? Method,
    IReadOnlyList<LabEmrLabelMicroIsolatePayload> Isolates);

public record LabEmrLabelMicroIsolatePayload(
    string IsolateId,
    string? BacteriaGramClassification,
    IReadOnlyList<LabEmrLabelMicroIdentificationPayload> Identifications,
    IReadOnlyList<LabEmrLabelMicroAntibioticSusceptibilityPayload> AntibioticSusceptibilities);

public record LabEmrLabelMicroIdentificationPayload(string OrganismName);

public record LabEmrLabelMicroAntibioticSusceptibilityPayload(
    string AntibioticName,
    string? AntibioticCode,
    string RawValue,
    string Interpretation,
    string? ReferenceRange = null);
