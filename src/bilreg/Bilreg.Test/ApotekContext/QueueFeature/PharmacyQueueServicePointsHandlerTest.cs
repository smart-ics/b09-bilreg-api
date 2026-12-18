using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.ApotekContext.QueueFeature;
using Bilreg.Application.ApotekContext.QueueFeature.UseCases;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.ApotekContext.QueueFeature;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.ApotekContext.QueueFeature;

public class PharmacyQueueServicePointsHandlerTest
{
    private readonly Mock<IPharmacyServicePointRepo> _repoMock = new();
    private readonly PharmacyQueueServicePointsHandler _sut;

    public PharmacyQueueServicePointsHandlerTest()
    {
        _sut = new PharmacyQueueServicePointsHandler(_repoMock.Object);
    }

    [Fact]
    public async Task Handle_WithoutDepo_CallsListActive_AndMapsResponses()
    {
        // Arrange
        var list = new List<PharmacyServicePointModel>
        {
            PharmacyServicePointModel.Rehydrate("SP01", "DEPO01", "Non Racikan", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All, true),
            PharmacyServicePointModel.Rehydrate("SP02", "DEPO01", "Racikan", "B", ServiceStageEnum.Intake, IntakeScopeEnum.All, true)
        };
        _repoMock.Setup(r => r.ListAll(true)).Returns(list);

        // Act
        var result = await _sut.Handle(new PharmacyQueueServicePointsQry(), default);

        // Assert
        result.Should().HaveCount(2);
        result[0].ServicePointId.Should().Be("SP01");
        result[0].DisplayName.Should().Be("Non Racikan");
        result[0].QueuePrefix.Should().Be("A");
        result[0].Active.Should().BeTrue();
        _repoMock.Verify(r => r.ListAll(true), Times.Once);
    }

    [Fact]
    public async Task Handle_WithDepo_CallsListByLayanan_AndFiltersActive()
    {
        // Arrange
        var activeOnly = new List<PharmacyServicePointModel>
        {
            PharmacyServicePointModel.Rehydrate("SP01", "DEPO01", "Non Racikan", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All, true),
        };
        var all = new List<PharmacyServicePointModel>
        {
            PharmacyServicePointModel.Rehydrate("SP01", "DEPO01", "Non Racikan", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All, true),
            PharmacyServicePointModel.Rehydrate("SP03", "DEPO01", "Layanan Tutup", "D", ServiceStageEnum.Intake, IntakeScopeEnum.All, false)
        };
        _repoMock.Setup(r => r.ListData("DEPO01", true)).Returns(activeOnly);
        _repoMock.Setup(r => r.ListData("DEPO01", false)).Returns(all);

        // Act
        var resultActiveOnly = await _sut.Handle(new PharmacyQueueServicePointsQry("DEPO01", ActiveOnly: true), default);
        var resultAll = await _sut.Handle(new PharmacyQueueServicePointsQry("DEPO01", ActiveOnly: false), default);

        // Assert
        resultActiveOnly.Should().ContainSingle();
        resultActiveOnly[0].ServicePointId.Should().Be("SP01");

        resultAll.Should().HaveCount(2);
        _repoMock.Verify(r => r.ListData("DEPO01", true), Times.Once);
        _repoMock.Verify(r => r.ListData("DEPO01", false), Times.Once);
    }

    [Fact]
    public async Task Handle_WithLayananRepo_EnrichesLayananName()
    {
        var layananRepoMock = new Mock<ILayananRepo>();
        layananRepoMock
            .Setup(r => r.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "LYAPT")))
            .Returns(MayBe.From(LayananType.Default with { LayananId = "LYAPT", LayananName = "Apotek Rawat Jalan" }));
        _repoMock
            .Setup(r => r.ListData("LYAPT", true))
            .Returns([
                PharmacyServicePointModel.Rehydrate("SP01", "LYAPT", "Non Racikan", "A", ServiceStageEnum.Intake, IntakeScopeEnum.All, true),
                PharmacyServicePointModel.Rehydrate("SP-SERAH", "LYAPT", "Serah Obat", "", ServiceStageEnum.Handover, IntakeScopeEnum.None, true)
            ]);

        var sut = new PharmacyQueueServicePointsHandler(_repoMock.Object, layananRepoMock.Object);
        var result = await sut.Handle(new PharmacyQueueServicePointsQry("LYAPT", ServiceStage: ServiceStageEnum.Handover), default);

        result.Should().ContainSingle();
        result[0].ServicePointId.Should().Be("SP-SERAH");
        result[0].LayananId.Should().Be("LYAPT");
        result[0].LayananName.Should().Be("Apotek Rawat Jalan");
    }
}
