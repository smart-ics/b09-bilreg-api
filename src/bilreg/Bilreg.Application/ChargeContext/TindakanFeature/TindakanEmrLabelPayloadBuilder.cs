using System.Globalization;
using System.Text.Json;
using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Bilreg.Domain.Shared.EmrLabelFeature;

namespace Bilreg.Application.ChargeContext.TindakanFeature;

public class TindakanEmrLabelPayloadBuilder : ITindakanEmrLabelPayloadBuilder
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public EmrLabelGenPayload Build(TindakanModel tindakan, string userId)
    {
        ArgumentNullException.ThrowIfNull(tindakan);

        var listPpa = tindakan.ListKomponen
            .OfType<TindakanKomponenWithPpaType>()
            .Select(k => new TindakanEmrLabelPpaPayload(
                k.Ppa.PpaId,
                k.Ppa.PpaName,
                k.Komponen.KomponenId,
                k.Komponen.KomponenName))
            .ToList();

        var value = new TindakanEmrLabelValuePayload(
            tindakan.TindakanId,
            tindakan.Tarif.TarifId,
            tindakan.Tarif.TarifName,
            tindakan.Layanan.LayananId,
            tindakan.Layanan.LayananName,
            tindakan.Qty,
            listPpa);

        return new EmrLabelGenPayload
        {
            RegId = tindakan.Reg.RegId,
            ReffId = tindakan.TindakanId,
            LabelTypeId = EmrLabelTypeEnum.MedicalProcedure.ToCode(),
            TglJam = tindakan.TindakanDate.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            Keterangan = tindakan.Tarif.TarifName,
            UserrId = userId ?? string.Empty,
            Content = new EmrLabelContentPayload
            {
                ContentType = "json",
                Value = value
            }
        };
    }

    public string BuildJson(TindakanModel tindakan, string userId)
    {
        var payload = Build(tindakan, userId);
        return JsonSerializer.Serialize(payload, JsonOptions);
    }
}

public record TindakanEmrLabelValuePayload(
    string TindakanId,
    string TarifId,
    string TarifName,
    string LayananId,
    string LayananName,
    int Qty,
    IReadOnlyList<TindakanEmrLabelPpaPayload> ListPpa);

public record TindakanEmrLabelPpaPayload(
    string PpaId,
    string PpaName,
    string KomponenId,
    string KomponenName);
