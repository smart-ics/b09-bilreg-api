using System.Text.Json;
using System.Text.Json.Serialization;
using Bilreg.Domain.RadContext.RadOrderFeature;

namespace Bilreg.Application.RadContext.RadOwareFeature;

public static class RadOwarePayloadBuilder
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static RadOwareOutboundPayload Build(RadOrderModel order)
    {
        var patient = new RadOwarePatientPayload(
            order.Patient.RegId,
            order.Patient.PatientId,
            order.Patient.PatientName,
            order.Patient.BirthDate,
            order.Patient.Gender,
            order.Patient.AgeAtOrder);

        var items = order.Items
            .Select(x => new RadOwareOrderItemPayload(
                x.ItemNo,
                x.TarifId,
                x.TarifName,
                x.Modality.ToString()))
            .ToList();

        return new RadOwareOutboundPayload(
            order.OrderId,
            order.OrderNo,
            order.Modality.ToString(),
            (int)order.Urgency,
            order.ClinicalNote,
            patient,
            items);
    }

    public static string Serialize(RadOwareOutboundPayload payload)
        => JsonSerializer.Serialize(payload, SerializerOptions);
}
