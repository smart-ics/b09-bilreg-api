using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;

namespace Bilreg.Application.LabContext.LabOrderFeature;

public interface ILabOrderEmrLabelPayloadBuilder
{
    string BuildReffId(string orderId, int itemNo);

    EmrLabelGenPayload Build(
        LabOrderModel order,
        LabOrderItemModel item,
        string layananLabId,
        string layananLabName,
        string userId,
        DateTime occurredAt);

    string BuildJson(
        LabOrderModel order,
        LabOrderItemModel item,
        string layananLabId,
        string layananLabName,
        string userId,
        DateTime occurredAt);
}
