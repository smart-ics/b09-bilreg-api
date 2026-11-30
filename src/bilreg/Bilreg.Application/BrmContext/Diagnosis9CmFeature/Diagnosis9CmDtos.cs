namespace Bilreg.Application.BrmContext.Diagnosis9CmFeature;

public record BrmDiagnosis9CmItemDto
{
    public string RegId { get; init; } = string.Empty;
    public string PasienId { get; init; } = string.Empty;
    public string PasienName { get; init; } = string.Empty;

    public int NoUrut { get; init; }
    public string Icd9CmId { get; init; } = string.Empty;
    public string Icd9CmName { get; init; } = string.Empty;
    public string Icd9CmNote { get; init; } = string.Empty;

    public string UserrId { get; init; } = string.Empty;
    public string TglJam { get; init; } = string.Empty;
}

public record BrmAddDiagnosis9CmResultDto
{
    public string RegId { get; init; } = string.Empty;
    public string PasienId { get; init; } = string.Empty;
    public string PasienName { get; init; } = string.Empty;

    public string Icd9CmId { get; init; } = string.Empty;
    public string Icd9CmName { get; init; } = string.Empty;
    public string Icd9CmNote { get; init; } = string.Empty;

    public string UserrId { get; init; } = string.Empty;
    public string TglJam { get; init; } = string.Empty;
}

public record AddDiagnosis9CmRequest(string RegId, string Icd9CmId, string UserrId);

public record RemoveDiagnosis9CmRequest(string RegId, string Icd9CmId);

public record DeleteRegDiagnosis9CmRequest(string RegId);

public record Diagnosis9CmSetUrutRequest(string RegId, string Icd9CmId, int NoUrut);
