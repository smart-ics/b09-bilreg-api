using Bilreg.Application.IgdContext.IgdVisitFeature;
using Bilreg.Application.IgdContext.IgdVisitFeature.UseCases;
using Bilreg.Domain.IgdContext.IgdVisitFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.IgdContext.IgdVisitFeature.UseCases;

public class IgdVisitGetQueryTest
{
    private readonly Mock<IIgdVisitRepo> _repo = new();

    private static IgdVisitModel CreateVisitWithVoidedTriage()
    {
        var t0 = new DateTime(2026, 1, 1, 8, 0, 0);
        var t1 = new DateTime(2026, 1, 1, 8, 10, 0);
        var t2 = new DateTime(2026, 1, 1, 8, 25, 0);
        var tVoid = new DateTime(2026, 1, 1, 8, 35, 0);

        var visitor = new VisitorType("Pasien Tes", "L", new DateOnly(1990, 1, 1), "0812000");
        var visit = IgdVisitModel.Create(visitor, new AuditInfoType("U1", t0));
        visit.AssessTriage(TriageLevelEnum.Ats3, "Triase 1", new AuditInfoType("U1", t1));
        visit.AssessTriage(TriageLevelEnum.Ats2, "Triase 2", new AuditInfoType("U1", t2));
        visit.VoidTriage(2, "Salah skor", new AuditInfoType("U2", tVoid));
        return visit;
    }

    [Fact]
    public async Task IgdVisitGetHandler_ReturnsVoidMetadataOnListTriage()
    {
        var visit = CreateVisitWithVoidedTriage();
        _repo.Setup(r => r.LoadEntity(It.IsAny<IIgdVisitKey>())).Returns(MayBe.From(visit));

        var sut = new IgdVisitGetHandler(_repo.Object);
        var res = await sut.Handle(new IgdVisitGetQuery(visit.IgdVisitId), CancellationToken.None);

        res.HasTriage.Should().BeTrue();
        res.TriageLevel.Should().Be("ATS3");
        var list = res.ListTriage.ToList();
        list.Should().HaveCount(2);

        var item1 = list.Single(x => x.NoTriage == 1);
        item1.IsVoided.Should().BeFalse();
        item1.VoidUserId.Should().Be("");
        item1.VoidDateTime.Should().Be(new DateTime(3000, 1, 1));
        item1.VoidReason.Should().Be("");

        var item2 = list.Single(x => x.NoTriage == 2);
        item2.IsVoided.Should().BeTrue();
        item2.VoidUserId.Should().Be("U2");
        item2.VoidDateTime.Should().Be(new DateTime(2026, 1, 1, 8, 35, 0));
        item2.VoidReason.Should().Be("Salah skor");
    }

    [Fact]
    public async Task IgdVisitGetTriageHistoryHandler_ReturnsVoidMetadataOrderedDescending()
    {
        var visit = CreateVisitWithVoidedTriage();
        _repo.Setup(r => r.LoadEntity(It.IsAny<IIgdVisitKey>())).Returns(MayBe.From(visit));

        var sut = new IgdVisitGetTriageHistoryHandler(_repo.Object);
        var items = (await sut.Handle(new IgdVisitGetTriageHistoryQuery(visit.IgdVisitId), CancellationToken.None)).ToList();

        items.Should().HaveCount(2);
        items[0].NoTriage.Should().Be(2);
        items[0].IsVoided.Should().BeTrue();
        items[0].VoidUserId.Should().Be("U2");
        items[0].VoidDateTime.Should().Be(new DateTime(2026, 1, 1, 8, 35, 0));
        items[0].VoidReason.Should().Be("Salah skor");

        items[1].NoTriage.Should().Be(1);
        items[1].IsVoided.Should().BeFalse();
        items[1].VoidUserId.Should().Be("");
        items[1].VoidDateTime.Should().Be(new DateTime(3000, 1, 1));
        items[1].VoidReason.Should().Be("");
    }

    [Fact]
    public async Task IgdVisitGetAndHistoryHandlers_ProjectNullableTtvFields()
    {
        var t0 = new DateTime(2026, 1, 1, 8, 0, 0);
        var visitor = new VisitorType("Pasien TTV", "P", new DateOnly(1995, 5, 5), "0812999");
        var visit = IgdVisitModel.Create(visitor, new AuditInfoType("U1", t0));

        // NoTriage 1: historical / without TTV
        visit.AssessTriage(
            assessment: new AtsAssessmentType(0, 3, 2, 4, 6, 5),
            method: TriageMethodEnum.Ats,
            level: TriageLevelEnum.Ats3,
            color: TriageColorEnum.Yellow,
            notes: "Tanpa TTV",
            isManualOverrideBlack: false,
            overrideByUserId: "-",
            overrideReason: "-",
            nextReTriageAt: t0.AddMinutes(30),
            audit: new AuditInfoType("U1", t0.AddMinutes(5)));

        // NoTriage 2: with TTV
        visit.AssessTriage(
            assessment: new AtsAssessmentType(0, 2, 1, 4, 6, 5),
            method: TriageMethodEnum.Ats,
            level: TriageLevelEnum.Ats4,
            color: TriageColorEnum.Green,
            notes: "Dengan TTV",
            isManualOverrideBlack: false,
            overrideByUserId: "-",
            overrideReason: "-",
            nextReTriageAt: t0.AddMinutes(90),
            audit: new AuditInfoType("U1", t0.AddMinutes(30)),
            vitalSign: new IgdVisitVitalSignType(118, 76, 82, 18, 99, 36.6m));

        _repo.Setup(r => r.LoadEntity(It.IsAny<IIgdVisitKey>())).Returns(MayBe.From(visit));

        // Act & Assert: IgdVisitGetHandler
        var getSut = new IgdVisitGetHandler(_repo.Object);
        var getRes = await getSut.Handle(new IgdVisitGetQuery(visit.IgdVisitId), CancellationToken.None);
        var getList = getRes.ListTriage.ToList();

        getList[0].Sistole.Should().BeNull();
        getList[0].BodyTemp.Should().BeNull();

        getList[1].Sistole.Should().Be(118);
        getList[1].Diastole.Should().Be(76);
        getList[1].HeartRate.Should().Be(82);
        getList[1].RespiratoryRate.Should().Be(18);
        getList[1].Spo2.Should().Be(99);
        getList[1].BodyTemp.Should().Be(36.6m);

        // Act & Assert: IgdVisitGetTriageHistoryHandler (ordered descending by NoTriage)
        var histSut = new IgdVisitGetTriageHistoryHandler(_repo.Object);
        var histList = (await histSut.Handle(new IgdVisitGetTriageHistoryQuery(visit.IgdVisitId), CancellationToken.None)).ToList();

        histList[0].NoTriage.Should().Be(2);
        histList[0].Sistole.Should().Be(118);
        histList[0].Diastole.Should().Be(76);
        histList[0].HeartRate.Should().Be(82);
        histList[0].RespiratoryRate.Should().Be(18);
        histList[0].Spo2.Should().Be(99);
        histList[0].BodyTemp.Should().Be(36.6m);

        histList[1].NoTriage.Should().Be(1);
        histList[1].Sistole.Should().BeNull();
        histList[1].BodyTemp.Should().BeNull();
    }
}
