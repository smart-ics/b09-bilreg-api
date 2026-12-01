namespace Bilreg.Application.BrmContext.RencanaKontrolFeature;

public record BrmRencanaKontrolItemDto
{
    public string RencanaKontrolId { get; init; } = string.Empty;
    public string? RegId { get; init; }
    public string PasienId { get; init; } = string.Empty;
    public string? TglKontrol { get; init; }
    public string? LayananId { get; init; }
    public string? LayananName { get; init; }
    public string? DokterId { get; init; }
    public string? DokterName { get; init; }
    public string? EocTypeId { get; init; }
    public string? EocTypeName { get; init; }
    public string? Keterangan { get; init; }
}

public record PatchRencanaKontrolEocRequest(
    string RencanaKontrolId,
    string EocTypeId,
    string? UserId = null);
