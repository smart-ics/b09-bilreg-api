using System.Globalization;
using System.Text.Json;
using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.IgdContext.TindakanIgdFeature;
using Bilreg.Domain.Shared.EmrLabelFeature;

namespace Bilreg.Application.IgdContext.TindakanIgdFeature;

public class TindakanIgdEmrLabelPayloadBuilder : ITindakanIgdEmrLabelPayloadBuilder
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public EmrLabelGenPayload Build(TindakanIgdModel tindakan, string labelUserName)
    {
        ArgumentNullException.ThrowIfNull(tindakan);

        var listPpa = tindakan.ListPpa
            .Select(p => new TindakanIgdEmrLabelPpaPayload(
                p.KomponenId,
                p.PpaId,
                p.PpaName))
            .ToList();

        var value = new TindakanIgdEmrLabelValuePayload(
            tindakan.TindakanIgdId,
            tindakan.IgdVisitId,
            tindakan.ReffId,
            tindakan.Descriptions,
            tindakan.LayananId,
            tindakan.Qty,
            tindakan.Ppa.PpaId,
            tindakan.Ppa.PpaName,
            listPpa);

        return new EmrLabelGenPayload
        {
            RegId = tindakan.RegId,
            ReffId = tindakan.TindakanIgdId,
            LabelTypeId = EmrLabelTypeEnum.MedicalProcedure.ToCode(),
            TglJam = tindakan.Audit.Timestamp.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            Keterangan = tindakan.Descriptions,
            UserrId = labelUserName ?? string.Empty,
            Content = new EmrLabelContentPayload
            {
                ContentType = "json",
                Value = value
            }
        };
    }

    public string BuildJson(TindakanIgdModel tindakan, string labelUserName)
    {
        var payload = Build(tindakan, labelUserName);
        return JsonSerializer.Serialize(payload, JsonOptions);
    }
}

public record TindakanIgdEmrLabelValuePayload(
    string TindakanIgdId,
    string IgdVisitId,
    string TarifId,
    string Descriptions,
    string LayananId,
    int Qty,
    string PpaId,
    string PpaName,
    IReadOnlyList<TindakanIgdEmrLabelPpaPayload> ListPpa);

public record TindakanIgdEmrLabelPpaPayload(
    string KomponenId,
    string PpaId,
    string PpaName);
