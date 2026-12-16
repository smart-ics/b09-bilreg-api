namespace Bilreg.Application.Shared.EmrOrderImpleFeature;

public enum EmrOrderTdkClaimStatus
{
    Success = 0,
    Conflict = 1,
    NotFound = 2,
    NetworkOrTimeoutError = 3
}

public class EmrOrderTdkDto
{
    public string ChartId { get; set; } = string.Empty;
    public string ChartOrderId { get; set; } = string.Empty;
    public string ReffId { get; set; } = string.Empty;
    public string RegId { get; set; } = string.Empty;
    public string LayananId { get; set; } = string.Empty;
    public string DokterId { get; set; } = string.Empty;
    public string DokterName { get; set; } = string.Empty;
    public DateTime TglJam { get; set; }
    public DateTime TglRencanaPeriksa { get; set; }
    public string Deskripsi { get; set; } = string.Empty;
    public List<EmrOrderTdkItemDto> Items { get; set; } = [];
}

public class EmrOrderTdkItemDto
{
    public string ChartOrderItemId { get; set; } = string.Empty;
    public string TarifId { get; set; } = string.Empty;
    public string TarifName { get; set; } = string.Empty;
    public int Qty { get; set; }
    public string Keterangan { get; set; } = string.Empty;
    public string ImpleId { get; set; } = string.Empty;
}

public record EmrOrderTdkQueryResult(
    bool Success,
    IReadOnlyList<EmrOrderTdkDto> Orders,
    string? ErrorMessage = null);

public record EmrOrderTdkClaimItemReq(
    string ChartOrderItemId,
    string TarifId,
    string ImpleId);

public record EmrOrderTdkClaimedItemDto(
    string ChartOrderImpleId,
    string ChartOrderItemId,
    string ImpleId);

public record EmrOrderTdkClaimResult(
    EmrOrderTdkClaimStatus Status,
    string? ErrorMessage = null,
    IReadOnlyList<EmrOrderTdkClaimedItemDto>? ClaimedItems = null)
{
    public bool IsSuccess => Status == EmrOrderTdkClaimStatus.Success;
}

public record EmrOrderTdkDeleteResult(
    bool Success,
    string? ErrorMessage = null);

public interface IEmrOrderTdkGateway
{
    Task<EmrOrderTdkQueryResult> ListByRegAsync(
        string regId,
        CancellationToken cancellationToken = default);

    Task<EmrOrderTdkQueryResult> GetByChartAsync(
        string chartId,
        CancellationToken cancellationToken = default);

    Task<EmrOrderTdkClaimResult> ClaimAsync(
        string chartId,
        string chartOrderId,
        IReadOnlyCollection<EmrOrderTdkClaimItemReq> items,
        CancellationToken cancellationToken = default);

    Task<EmrOrderTdkDeleteResult> DeleteImplementationAsync(
        string impleId,
        string? chartOrderItemId = null,
        CancellationToken cancellationToken = default);
}
