using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.ApotekContext.QueueFeature;
using Bilreg.Application.ApotekContext.QueueFeature.UseCases;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.ApotekContext.QueueFeature;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Test.ApotekContext.QueueFeature;

public class ServicePointCommandsTest
{
    private readonly Mock<IPharmacyServicePointRepo> _spRepo = new();
    private readonly Mock<ILayananRepo> _layananRepo = new();

    private static LayananType FakeLayanan(string id, string name)
        => LayananType.Default with { LayananId = id, LayananName = name };

    [Fact]
    public async Task CreateServicePoint_CreatesAndSaves_WhenValid()
    {
        _spRepo.Setup(x => x.LoadEntity(It.IsAny<IPharmacyServicePointKey>()))
            .Returns(MayBe<PharmacyServicePointModel>.None);
        _layananRepo.Setup(x => x.LoadEntity(It.IsAny<ILayananKey>()))
            .Returns(MayBe.From(FakeLayanan("LYAPT", "Apotek Rawat Jalan")));

        var sut = new ServicePointCommandsHandler(_spRepo.Object, _layananRepo.Object);
        var res = await sut.Handle(
            new CreateServicePointCmd("SP-BPJS", "LYAPT", "Antrean BPJS", "A", ServiceStageEnum.Intake, IntakeScopeEnum.Bpjs),
            CancellationToken.None);

        res.ServicePointId.Should().Be("SP-BPJS");
        res.ServiceStage.Should().Be(ServiceStageEnum.Intake);
        res.IntakeScope.Should().Be(IntakeScopeEnum.Bpjs);
        res.LayananName.Should().Be("Apotek Rawat Jalan");
        _spRepo.Verify(x => x.SaveChanges(It.IsAny<PharmacyServicePointModel>()), Times.Once);
    }

    [Fact]
    public async Task DeleteServicePoint_Throws_WhenInUse()
    {
        var model = PharmacyServicePointModel.Create("SP-BPJS", "LYAPT", "BPJS", "A", ServiceStageEnum.Intake, IntakeScopeEnum.Bpjs);
        _spRepo.Setup(x => x.LoadEntity(It.IsAny<IPharmacyServicePointKey>()))
            .Returns(MayBe.From(model));
        _spRepo.Setup(x => x.IsInUse("SP-BPJS")).Returns(true);

        var sut = new ServicePointCommandsHandler(_spRepo.Object, _layananRepo.Object);
        var act = () => sut.Handle(new DeleteServicePointCmd("SP-BPJS"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _spRepo.Verify(x => x.DeleteEntity(It.IsAny<IPharmacyServicePointKey>()), Times.Never);
    }

    [Fact]
    public async Task UpdateServicePoint_UpdatesStageAndActive()
    {
        var model = PharmacyServicePointModel.Create("SP-1", "LYAPT", "Intake", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All);
        _spRepo.Setup(x => x.LoadEntity(It.IsAny<IPharmacyServicePointKey>()))
            .Returns(MayBe.From(model));
        _layananRepo.Setup(x => x.LoadEntity(It.IsAny<ILayananKey>()))
            .Returns(MayBe.From(FakeLayanan("LYAPT", "Apotek Rawat Jalan")));

        var sut = new ServicePointCommandsHandler(_spRepo.Object, _layananRepo.Object);
        var res = await sut.Handle(
            new UpdateServicePointCmd("SP-1", "Serah Obat", "", ServiceStageEnum.Handover, IntakeScopeEnum.None, false),
            CancellationToken.None);

        res.ServiceStage.Should().Be(ServiceStageEnum.Handover);
        res.IntakeScope.Should().Be(IntakeScopeEnum.None);
        res.QueuePrefix.Should().BeEmpty();
        res.Active.Should().BeFalse();
    }
}
