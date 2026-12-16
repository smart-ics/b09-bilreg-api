namespace Bilreg.Api.SignalR;

/// <summary>
/// Stable wire contract for Tindakan Rajal timeline and order list refresh hints.
/// Messages are non-authoritative; clients must invalidate/reload billing-summary and order list.
/// </summary>
public static class TindakanTimelineRefreshContracts
{
    public const string HubPath = "/hubs/admission-queue";
    public const string RefreshHintEvent = "TindakanTimelineRefreshHint";
}
