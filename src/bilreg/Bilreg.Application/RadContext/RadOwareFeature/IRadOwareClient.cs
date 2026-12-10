namespace Bilreg.Application.RadContext.RadOwareFeature;

public record RadOwareSendResult(
    bool Success,
    string? AccessionNo = null,
    string? ErrorMessage = null);

public interface IRadOwareClient
{
    bool IsActive { get; }
    RadOwareSendResult SendOrder(string payloadJson);
}
