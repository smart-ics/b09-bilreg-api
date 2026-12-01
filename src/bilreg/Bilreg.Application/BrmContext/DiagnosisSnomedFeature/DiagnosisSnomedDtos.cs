namespace Bilreg.Application.BrmContext.DiagnosisSnomedFeature;

public record BrmSnomedProcedureItemDto
{
    public string RegId { get; init; } = string.Empty;
    public int NoUrut { get; init; }
    public string ProcedureCategoryId { get; init; } = string.Empty;
    public string ProcedureCategoryName { get; init; } = string.Empty;
    public string BodySiteId { get; init; } = string.Empty;
    public string BodySiteName { get; init; } = string.Empty;
    public string? UserrId { get; init; }
    public string? TglJam { get; init; }
}

public record AddSnomedProcedureRequest(
    string RegId,
    string ProcedureCategoryId,
    string BodySiteId,
    string UserrId);

public record RemoveSnomedProcedureRequest(
    string RegId,
    string? ProcedureCategoryId,
    string BodySiteId,
    int? NoUrut);

public record SnomedProcedureSetUrutRequest(
    string RegId,
    string? ProcedureCategoryId,
    string BodySiteId,
    int NoUrut);
