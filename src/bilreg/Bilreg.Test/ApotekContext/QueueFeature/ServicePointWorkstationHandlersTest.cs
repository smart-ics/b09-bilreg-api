using Bilreg.Application.ApotekContext.QueueFeature;
using Bilreg.Application.ApotekContext.QueueFeature.UseCases;
using Bilreg.Domain.ApotekContext.QueueFeature;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Test.ApotekContext.QueueFeature;

public class ServicePointWorkstationHandlersTest
{
    private readonly Mock<IPharmacyWorkstationRepo> _wsRepo = new();
    private readonly Mock<IPharmacyServicePointRepo> _spRepo = new();
    private readonly Mock<IServicePointWorkstationRepo> _spwRepo = new();

    [Fact]
    public async Task UpdateWorkstationServicePoints_RejectsCrossLayanan()
    {
        var ws = PharmacyWorkstationModel.Create("WS-OP-01", "LYAPT", WorkstationTypeEnum.Operator, "Loket 1");
        var spOther = PharmacyServicePointModel.Create("SP-IGD", "LYIGD", "IGD", "G", ServiceStageEnum.Intake, IntakeScopeEnum.All);

        _wsRepo.Setup(x => x.LoadEntity(It.IsAny<IPharmacyWorkstationKey>())).Returns(MayBe.From(ws));
        _spRepo.Setup(x => x.LoadEntity(It.IsAny<IPharmacyServicePointKey>())).Returns(MayBe.From(spOther));

        var sut = new ServicePointWorkstationHandlers(_wsRepo.Object, _spRepo.Object, _spwRepo.Object);
        var act = () => sut.Handle(
            new UpdateWorkstationServicePointsCmd("WS-OP-01", ["SP-IGD"], "admin"),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Layanan*");
    }

    [Fact]
    public async Task UpdateWorkstationServicePoints_RejectsHandoverOnKiosk()
    {
        var ws = PharmacyWorkstationModel.Create("WS-KIOSK-01", "LYAPT", WorkstationTypeEnum.Kiosk, "Kiosk 1");
        var spHandover = PharmacyServicePointModel.Create("SP-SERAH", "LYAPT", "Serah", "", ServiceStageEnum.Handover, IntakeScopeEnum.None);

        _wsRepo.Setup(x => x.LoadEntity(It.IsAny<IPharmacyWorkstationKey>())).Returns(MayBe.From(ws));
        _spRepo.Setup(x => x.LoadEntity(It.IsAny<IPharmacyServicePointKey>())).Returns(MayBe.From(spHandover));

        var sut = new ServicePointWorkstationHandlers(_wsRepo.Object, _spRepo.Object, _spwRepo.Object);
        var act = () => sut.Handle(
            new UpdateWorkstationServicePointsCmd("WS-KIOSK-01", ["SP-SERAH"], "admin"),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Kiosk*Handover*");
    }

    [Fact]
    public async Task UpdateWorkstationServicePoints_SavesValidAssignmentsInOrder()
    {
        var ws = PharmacyWorkstationModel.Create("WS-OP-01", "LYAPT", WorkstationTypeEnum.Operator, "Loket 1");
        var sp1 = PharmacyServicePointModel.Create("SP-BPJS", "LYAPT", "BPJS", "A", ServiceStageEnum.Intake, IntakeScopeEnum.Bpjs);
        var sp2 = PharmacyServicePointModel.Create("SP-SERAH", "LYAPT", "Serah", "", ServiceStageEnum.Handover, IntakeScopeEnum.None);

        _wsRepo.Setup(x => x.LoadEntity(It.IsAny<IPharmacyWorkstationKey>())).Returns(MayBe.From(ws));
        _spRepo.Setup(x => x.LoadEntity(It.Is<IPharmacyServicePointKey>(k => k.ServicePointId == "SP-BPJS"))).Returns(MayBe.From(sp1));
        _spRepo.Setup(x => x.LoadEntity(It.Is<IPharmacyServicePointKey>(k => k.ServicePointId == "SP-SERAH"))).Returns(MayBe.From(sp2));

        var sut = new ServicePointWorkstationHandlers(_wsRepo.Object, _spRepo.Object, _spwRepo.Object);
        var res = await sut.Handle(
            new UpdateWorkstationServicePointsCmd("WS-OP-01", ["SP-BPJS", "SP-SERAH", "SP-BPJS"], "admin"),
            CancellationToken.None);

        res.ServicePointIds.Should().Equal("SP-BPJS", "SP-SERAH");
        _spwRepo.Verify(x => x.ReplaceByWorkstation("WS-OP-01", It.Is<IReadOnlyList<ServicePointWorkstationModel>>(l =>
            l.Count == 2 && l[0].SortOrder == 1 && l[1].SortOrder == 2)), Times.Once);
    }
}
