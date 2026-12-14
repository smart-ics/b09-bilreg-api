using Bilreg.Domain.IgdContext.IgdVisitFeature;
using Bilreg.Infrastructure.IgdContext.IgdVisitFeature;
using FluentAssertions;
using Moq;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.IgdContext.IgdVisitFeature;

public class IgdVisitRepoTest
{
    private readonly Mock<IIgdVisitDal> _visitDal = new();
    private readonly Mock<IIgdVisitEventDal> _eventDal = new();
    private readonly Mock<IIgdVisitTriageDal> _triageDal = new();

    private IgdVisitRepo CreateSut()
        => new(_visitDal.Object, _eventDal.Object, _triageDal.Object);

    private static IgdVisitDto CreateTestDto(
        string igdVisitId = "IGV-2026-0001",
        DateTime? visitorTglLahir = null,
        string visitorKontak = "081234567890",
        string regId = "REG-001")
    {
        return new IgdVisitDto(
            IgdVisitId: igdVisitId,
            DaftarDateTime: new DateTime(2026, 12, 4, 8, 30, 0),
            VisitorName: "Budi Santoso",
            VisitorGender: "L",
            VisitorTglLahir: visitorTglLahir ?? new DateTime(1992, 5, 14),
            VisitorKontak: visitorKontak,
            DokterId: "DR-01",
            DokterName: "dr. Andi",
            HasTriage: false,
            TriageMethod: "",
            TriageLevel: "",
            TriageColor: "",
            LastTriageAt: new DateTime(3000, 1, 1),
            NextReTriageAt: new DateTime(3000, 1, 1),
            AdministrativeState: "DAFTAR",
            RegId: regId,
            PasienId: "",
            PasienName: "",
            RedirectRajalId: "",
            RedirectDateTime: new DateTime(3000, 1, 1),
            RedirectReason: "",
            BedIgdId: "",
            DischargeUser: "",
            DischargeDateTime: new DateTime(3000, 1, 1),
            CrtUser: "USER-1",
            CrtDate: new DateTime(2026, 12, 4, 8, 30, 0),
            UpdUser: "",
            UpdDate: new DateTime(3000, 1, 1),
            VodUser: "",
            VodDate: new DateTime(3000, 1, 1),
            HasPendingBilling: false);
    }

    [Fact]
    public void ListAktif_MapsTglLahirAndVisitorKontak()
    {
        var dto = CreateTestDto(
            visitorTglLahir: new DateTime(1992, 5, 14),
            visitorKontak: "081234567890");
        _visitDal.Setup(d => d.ListAktif()).Returns([dto]);

        var sut = CreateSut();
        var result = sut.ListAktif().ToList();

        result.Should().HaveCount(1);
        result[0].TglLahir.Should().Be("1992-05-14");
        result[0].VisitorKontak.Should().Be("081234567890");
    }

    [Fact]
    public void ListData_MapsTglLahirAndVisitorKontak_WithFallbackForEmptyKontak()
    {
        var periode = new Periode(new DateTime(2026, 12, 1), new DateTime(2026, 12, 31));
        var dto = CreateTestDto(
            visitorTglLahir: new DateTime(3000, 1, 1),
            visitorKontak: "");
        _visitDal.Setup(d => d.ListData(periode)).Returns([dto]);

        var sut = CreateSut();
        var result = sut.ListData(periode).ToList();

        result.Should().HaveCount(1);
        result[0].TglLahir.Should().Be("3000-01-01");
        result[0].VisitorKontak.Should().Be("-");
    }

    [Fact]
    public void GetByRegId_MapsTglLahirAndVisitorKontak()
    {
        var dto = CreateTestDto(
            visitorTglLahir: new DateTime(1985, 11, 2),
            visitorKontak: "085678901234",
            regId: "REG-777");
        _visitDal.Setup(d => d.GetByRegId("REG-777")).Returns(dto);

        var sut = CreateSut();
        var result = sut.GetByRegId("REG-777");

        result.HasValue.Should().BeTrue();
        result.Value.TglLahir.Should().Be("1985-11-02");
        result.Value.VisitorKontak.Should().Be("085678901234");
    }
}
