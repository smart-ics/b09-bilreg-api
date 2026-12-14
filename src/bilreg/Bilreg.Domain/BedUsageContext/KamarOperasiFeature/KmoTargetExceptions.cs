namespace Bilreg.Domain.BedUsageContext.KamarOperasiFeature;

/// <summary>Business exception carrying target KMO error contract metadata.</summary>
public sealed class KmoBusinessException : InvalidOperationException
{
    public KmoBusinessException(string code, string message, int statusCode = 422, object? data = null)
        : base(message)
    {
        Code = code;
        StatusCode = statusCode;
        DataPayload = data;
    }

    public string Code { get; }
    public int StatusCode { get; }
    public object? DataPayload { get; }
}
