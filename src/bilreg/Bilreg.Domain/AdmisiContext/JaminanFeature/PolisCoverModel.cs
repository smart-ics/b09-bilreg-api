using Bilreg.Domain.PasienContext.PasienFeature;

namespace Bilreg.Domain.AdmisiContext.JaminanFeature;

public record PolisCoverModel : IPolisKey
{
    public PolisCoverModel(string polisId, PasienReff pasien, StatusPesertaType status)
    {
        PolisId = polisId;
        Pasien = pasien;
        Status = status;
    }
    public string PolisId { get; init; }
    public PasienReff Pasien { get; init; }
    public StatusPesertaType Status { get; init; }
    public DateTime ExpiredDate { get; protected set; }
}

public record StatusPesertaType(string StatusCode, string StatusDesc)
{
    public static StatusPesertaType Create(string statusCode)
    {
        var normalizedCode = Normalize(statusCode);
        var statusDesc = ResolveDesc(normalizedCode)
            ?? throw new ArgumentException("Invalid status code");
        return new StatusPesertaType(normalizedCode, statusDesc);
    }

    public static StatusPesertaType FromDb(string? statusCode)
    {
        var normalizedCode = Normalize(statusCode);
        var statusDesc = ResolveDesc(normalizedCode) ?? "Lainnya";
        return new StatusPesertaType(normalizedCode, statusDesc);
    }

    private static string Normalize(string? statusCode)
        => (statusCode ?? string.Empty).Trim().ToUpperInvariant();

    private static string? ResolveDesc(string normalizedCode) => normalizedCode switch
    {
        "P" => "Peserta",
        "S" => "Suami",
        "I" => "Istri",
        "A" => "Anak",
        "O" => "Orang Tua",
        "X" => "Lainnya",
        _ => null
    };
}

