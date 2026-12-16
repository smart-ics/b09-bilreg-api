using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;

namespace Bilreg.Infrastructure.LabContext.LabOrderFeature;

public record LabOrderItemComponentDto(
    string OrderId,
    int ItemNo,
    int ComponentNo,
    string ComponentId,
    string ComponentCode,
    string ComponentName,
    int ResultType,
    string Unit,
    string ReferenceRangeText,
    int SequenceNo,
    bool IsMandatory,
    string? LoincCode = null,
    string? LoincScale = null)
{
    public static LabOrderItemComponentDto FromModel(string orderId, LabOrderItemComponentModel model)
        => new(
            orderId,
            model.ItemNo,
            model.ComponentNo,
            model.ComponentId,
            model.ComponentCode,
            model.ComponentName,
            model.ResultType,
            model.Unit,
            model.ReferenceRangeText,
            model.SequenceNo,
            model.IsMandatory,
            model.LoincCode,
            model.LoincScale?.ToString());

    public LabOrderItemComponentModel ToModel()
    {
        LoincScaleEnum? scale = null;
        if (!string.IsNullOrWhiteSpace(LoincScale)
            && Enum.TryParse<LoincScaleEnum>(LoincScale.Trim(), ignoreCase: true, out var parsed)
            && Enum.IsDefined(typeof(LoincScaleEnum), parsed))
        {
            scale = parsed;
        }

        return new(
            ItemNo,
            ComponentNo,
            ComponentId,
            ComponentCode,
            ComponentName,
            ResultType,
            Unit,
            ReferenceRangeText,
            SequenceNo,
            IsMandatory,
            string.IsNullOrWhiteSpace(LoincCode) ? null : LoincCode.Trim(),
            scale);
    }
}
