using System.Text.Json;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.ChargeContext.TindakanFeature;

public class TindakanEmrLabelPayloadBuilderTest
{
    private readonly TindakanEmrLabelPayloadBuilder _sut = new();

    private static TindakanModel CreateSampleTindakan()
    {
        var reg = RegModel.Default.ToReff() with { RegId = "RG00000001" };
        var layanan = LayananType.Default.ToReff() with { LayananId = "LYN01", LayananName = "Poli Penyakit Dalam" };
        var tarif = TarifType.Default.ToReff() with { TarifId = "TRF0001", TarifName = "Konsultasi Spesialis" };

        var kompDenganPpa = new TindakanKomponenWithPpaType(
            new KomponenReff("KMP01", "Jasa Dokter"),
            new PpaReff("PPA01", "dr. Andi, Sp.PD"),
            1, 150000m, 2, 300000m);

        var kompTanpaPpa = new TindakanKomponenWithoutPpaType(
            new KomponenReff("KMP02", "Jasa Sarana"),
            2, 50000m, 2, 100000m);

        return new TindakanModel(
            tindakanId: "TDK0000001",
            tindakanDate: new DateTime(2026, 12, 3, 14, 25, 30),
            orderTindakanId: string.Empty,
            reg: reg,
            layanan: layanan,
            kelas: KelasType.Default.ToReff(),
            tipeTarif: TipeTarifType.Default.ToReff(),
            tarif: tarif,
            listKomponen: [kompDenganPpa, kompTanpaPpa],
            auditTrail: AuditTrailType.Create("USER-01", new DateTime(2026, 12, 3, 14, 25, 30)),
            qty: 2);
    }

    [Fact]
    public void Build_MapsTindakanModelAndUserIdToEmrLabelGenPayload()
    {
        var tindakan = CreateSampleTindakan();

        var result = _sut.Build(tindakan, "USER-01");

        result.RegId.Should().Be("RG00000001");
        result.ReffId.Should().Be("TDK0000001");
        result.LabelTypeId.Should().Be("09");
        result.TglJam.Should().Be("2026-12-03 14:25:30");
        result.Keterangan.Should().Be("Konsultasi Spesialis");
        result.UserrId.Should().Be("USER-01");
        result.Content.ContentType.Should().Be("json");

        var value = result.Content.Value.Should().BeOfType<TindakanEmrLabelValuePayload>().Subject;
        value.TindakanId.Should().Be("TDK0000001");
        value.TarifId.Should().Be("TRF0001");
        value.TarifName.Should().Be("Konsultasi Spesialis");
        value.LayananId.Should().Be("LYN01");
        value.LayananName.Should().Be("Poli Penyakit Dalam");
        value.Qty.Should().Be(2);
        value.ListPpa.Should().ContainSingle();
        value.ListPpa[0].Should().Be(new TindakanEmrLabelPpaPayload(
            "PPA01", "dr. Andi, Sp.PD", "KMP01", "Jasa Dokter"));
    }

    [Fact]
    public void BuildJson_SerializesExpectedCamelCaseStructure()
    {
        var tindakan = CreateSampleTindakan();

        var json = _sut.BuildJson(tindakan, "USER-02");

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        root.GetProperty("regId").GetString().Should().Be("RG00000001");
        root.GetProperty("reffId").GetString().Should().Be("TDK0000001");
        root.GetProperty("labelTypeId").GetString().Should().Be("09");
        root.GetProperty("tglJam").GetString().Should().Be("2026-12-03 14:25:30");
        root.GetProperty("keterangan").GetString().Should().Be("Konsultasi Spesialis");
        root.GetProperty("userrId").GetString().Should().Be("USER-02");

        var content = root.GetProperty("content");
        content.GetProperty("contentType").GetString().Should().Be("json");

        var val = content.GetProperty("value");
        val.GetProperty("tindakanId").GetString().Should().Be("TDK0000001");
        val.GetProperty("tarifId").GetString().Should().Be("TRF0001");
        val.GetProperty("tarifName").GetString().Should().Be("Konsultasi Spesialis");
        val.GetProperty("layananId").GetString().Should().Be("LYN01");
        val.GetProperty("layananName").GetString().Should().Be("Poli Penyakit Dalam");
        val.GetProperty("qty").GetInt32().Should().Be(2);

        var listPpa = val.GetProperty("listPpa");
        listPpa.GetArrayLength().Should().Be(1);
        listPpa[0].GetProperty("ppaId").GetString().Should().Be("PPA01");
        listPpa[0].GetProperty("ppaName").GetString().Should().Be("dr. Andi, Sp.PD");
        listPpa[0].GetProperty("komponenId").GetString().Should().Be("KMP01");
        listPpa[0].GetProperty("komponenName").GetString().Should().Be("Jasa Dokter");
    }

    [Fact]
    public void Build_WhenTindakanIsNull_ThrowsArgumentNullException()
    {
        var act = () => _sut.Build(null!, "USER-01");

        act.Should().Throw<ArgumentNullException>();
    }
}
