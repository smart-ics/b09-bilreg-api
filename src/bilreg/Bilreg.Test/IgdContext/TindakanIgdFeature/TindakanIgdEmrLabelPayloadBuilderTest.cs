using System.Text.Json;
using Bilreg.Application.IgdContext.TindakanIgdFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.IgdContext.TindakanIgdFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.IgdContext.TindakanIgdFeature;

public class TindakanIgdEmrLabelPayloadBuilderTest
{
    private readonly TindakanIgdEmrLabelPayloadBuilder _sut = new();

    private static TindakanIgdModel CreateSampleTindakanIgd()
    {
        return new TindakanIgdModel(
            tindakanIgdId: "TKI000000001",
            igdVisitId: "IGV000000001",
            regId: "RG00000001",
            reffId: "TRF0001",
            descriptions: "Pemasangan Infus IGD",
            qty: 2,
            aktifitas: ActivityTindakanIgd.Tindakan,
            ppa: new PpaReff("PPA01", "dr. Budi, Sp.EM"),
            audit: new AuditInfoType("USR-01", new DateTime(2026, 12, 9, 10, 15, 30)),
            layananId: "LYN-IGD",
            listPpa:
            [
                new TindakanIgdPpaType("KMP01", "PPA01", "dr. Budi, Sp.EM"),
                new TindakanIgdPpaType("KMP02", "PPA02", "Ns. Sari")
            ]);
    }

    [Fact]
    public void Build_MapsTindakanIgdModelAndUserNameToEmrLabelGenPayload()
    {
        var tindakan = CreateSampleTindakanIgd();

        var result = _sut.Build(tindakan, "budi.dokter");

        result.RegId.Should().Be("RG00000001");
        result.ReffId.Should().Be("TKI000000001");
        result.LabelTypeId.Should().Be("09");
        result.TglJam.Should().Be("2026-12-09 10:15:30");
        result.Keterangan.Should().Be("Pemasangan Infus IGD");
        result.UserrId.Should().Be("budi.dokter");
        result.Content.ContentType.Should().Be("json");

        var value = result.Content.Value.Should().BeOfType<TindakanIgdEmrLabelValuePayload>().Subject;
        value.TindakanIgdId.Should().Be("TKI000000001");
        value.IgdVisitId.Should().Be("IGV000000001");
        value.TarifId.Should().Be("TRF0001");
        value.Descriptions.Should().Be("Pemasangan Infus IGD");
        value.LayananId.Should().Be("LYN-IGD");
        value.Qty.Should().Be(2);
        value.PpaId.Should().Be("PPA01");
        value.PpaName.Should().Be("dr. Budi, Sp.EM");
        value.ListPpa.Should().HaveCount(2);
        value.ListPpa[0].Should().Be(new TindakanIgdEmrLabelPpaPayload("KMP01", "PPA01", "dr. Budi, Sp.EM"));
        value.ListPpa[1].Should().Be(new TindakanIgdEmrLabelPpaPayload("KMP02", "PPA02", "Ns. Sari"));
    }

    [Fact]
    public void BuildJson_SerializesExpectedCamelCaseStructure()
    {
        var tindakan = CreateSampleTindakanIgd();

        var json = _sut.BuildJson(tindakan, "budi.dokter");

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        root.GetProperty("regId").GetString().Should().Be("RG00000001");
        root.GetProperty("reffId").GetString().Should().Be("TKI000000001");
        root.GetProperty("labelTypeId").GetString().Should().Be("09");
        root.GetProperty("tglJam").GetString().Should().Be("2026-12-09 10:15:30");
        root.GetProperty("keterangan").GetString().Should().Be("Pemasangan Infus IGD");
        root.GetProperty("userrId").GetString().Should().Be("budi.dokter");

        var content = root.GetProperty("content");
        content.GetProperty("contentType").GetString().Should().Be("json");

        var val = content.GetProperty("value");
        val.GetProperty("tindakanIgdId").GetString().Should().Be("TKI000000001");
        val.GetProperty("igdVisitId").GetString().Should().Be("IGV000000001");
        val.GetProperty("tarifId").GetString().Should().Be("TRF0001");
        val.GetProperty("descriptions").GetString().Should().Be("Pemasangan Infus IGD");
        val.GetProperty("layananId").GetString().Should().Be("LYN-IGD");
        val.GetProperty("qty").GetInt32().Should().Be(2);
        val.GetProperty("ppaId").GetString().Should().Be("PPA01");
        val.GetProperty("ppaName").GetString().Should().Be("dr. Budi, Sp.EM");

        var listPpa = val.GetProperty("listPpa");
        listPpa.GetArrayLength().Should().Be(2);
        listPpa[0].GetProperty("komponenId").GetString().Should().Be("KMP01");
        listPpa[0].GetProperty("ppaId").GetString().Should().Be("PPA01");
        listPpa[0].GetProperty("ppaName").GetString().Should().Be("dr. Budi, Sp.EM");
    }

    [Fact]
    public void Build_WhenTindakanIsNull_ThrowsArgumentNullException()
    {
        var act = () => _sut.Build(null!, "budi.dokter");

        act.Should().Throw<ArgumentNullException>();
    }
}
