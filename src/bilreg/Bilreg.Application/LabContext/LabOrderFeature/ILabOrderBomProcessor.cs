using Bilreg.Domain.LabContext.LabOrderFeature;

namespace Bilreg.Application.LabContext.LabOrderFeature;

public record LabOrderBomPreviewItem(
    string BrgId,
    string BrgName,
    string SatuanBomId,
    decimal QtyBom,
    string SatuanKecilId,
    decimal QtyKecilRequested,
    decimal QtyAvailable,
    bool IsStockSufficient);

public record LabOrderBomValidationResult(
    bool IsSuccess,
    string ShortfallMessage,
    string PakaiBrgId,
    IReadOnlyList<LabOrderBomPreviewItem> InsufficientItems);

public interface ILabOrderBomProcessor
{
    IReadOnlyList<LabOrderBomPreviewItem> PreviewRequirements(
        LabOrderModel order,
        string layananLabId);

    Task<LabOrderBomValidationResult> ValidateAndDeductOnCharge(
        LabOrderModel order,
        string layananLabId,
        string userId,
        CancellationToken ct = default);

    Task ReverseOnCancel(
        LabOrderModel order,
        string userId,
        string reason,
        DateTime occurredAt,
        CancellationToken ct = default);
}
