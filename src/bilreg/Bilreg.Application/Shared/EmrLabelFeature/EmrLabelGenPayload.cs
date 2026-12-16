namespace Bilreg.Application.Shared.EmrLabelFeature;

/// <summary>
/// Generic outbound JSON payload contract pushed from BILREG to a054_emr25_api
/// endpoint POST /api/Label/genLabelFromBilreg.
/// </summary>
public record EmrLabelGenPayload
{
    public string RegId { get; init; } = string.Empty;
    public string ReffId { get; init; } = string.Empty;
    public string LabelTypeId { get; init; } = string.Empty;
    public string TglJam { get; init; } = string.Empty;
    public string Keterangan { get; init; } = string.Empty;
    public string UserrId { get; init; } = string.Empty;
    public EmrLabelContentPayload Content { get; init; } = new();
}

public record EmrLabelContentPayload
{
    public string ContentType { get; init; } = string.Empty;
    public object? Value { get; init; }
}
