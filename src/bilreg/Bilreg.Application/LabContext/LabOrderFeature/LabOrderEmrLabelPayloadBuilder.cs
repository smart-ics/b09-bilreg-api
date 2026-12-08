using System.Globalization;
using System.Text.Json;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.Shared.EmrLabelFeature;

namespace Bilreg.Application.LabContext.LabOrderFeature;

public class LabOrderEmrLabelPayloadBuilder : ILabOrderEmrLabelPayloadBuilder
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public string BuildReffId(string orderId, int itemNo)
        => $"{orderId}-{itemNo:D2}";

    public EmrLabelGenPayload Build(
        LabOrderModel order,
        LabOrderItemModel item,
        string layananLabId,
        string layananLabName,
        string userId,
        DateTime occurredAt)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(item);

        var regId = !string.IsNullOrWhiteSpace(order.ExecutionRegId)
            ? order.ExecutionRegId
            : order.Patient?.RegId ?? string.Empty;

        var reffId = BuildReffId(order.OrderId, item.ItemNo);
        var keterangan = !string.IsNullOrWhiteSpace(item.TarifName)
            ? item.TarifName
            : item.LabTestName ?? string.Empty;

        var value = new TindakanEmrLabelValuePayload(
            TindakanId: reffId,
            TarifId: item.TarifId ?? string.Empty,
            TarifName: keterangan,
            LayananId: layananLabId ?? string.Empty,
            LayananName: layananLabName ?? string.Empty,
            Qty: 1,
            ListPpa: []);

        return new EmrLabelGenPayload
        {
            RegId = regId,
            ReffId = reffId,
            LabelTypeId = EmrLabelTypeEnum.MedicalProcedure.ToCode(),
            TglJam = occurredAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            Keterangan = keterangan,
            UserrId = userId ?? string.Empty,
            Content = new EmrLabelContentPayload
            {
                ContentType = "json",
                Value = value
            }
        };
    }

    public string BuildJson(
        LabOrderModel order,
        LabOrderItemModel item,
        string layananLabId,
        string layananLabName,
        string userId,
        DateTime occurredAt)
    {
        var payload = Build(order, item, layananLabId, layananLabName, userId, occurredAt);
        return JsonSerializer.Serialize(payload, JsonOptions);
    }
}
