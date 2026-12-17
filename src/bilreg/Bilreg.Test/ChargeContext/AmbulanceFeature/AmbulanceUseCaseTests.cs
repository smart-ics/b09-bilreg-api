using Bilreg.Application.ChargeContext.AmbulanceFeature;
using Bilreg.Application.ChargeContext.AmbulanceFeature.UseCases;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Domain.ChargeContext.AmbulanceFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.ChargeContext.AmbulanceFeature;

public class AmbulanceUseCaseTests
{
    private readonly Mock<IAmbulanceRepo> _ambulanceRepoMock = new();
    private readonly Mock<IKomponenRepo> _komponenRepoMock = new();

    [Fact]
    public async Task AmbulanceSaveHandler_GivenNewAmbulance_CreatesAndSaves()
    {
        // Arrange
        _ambulanceRepoMock
            .Setup(x => x.LoadEntity(It.IsAny<IAmbulanceKey>()))
            .Returns(MayBe<AmbulanceModel>.None);

        var handler = new AmbulanceSaveHandler(_ambulanceRepoMock.Object);
        var cmd = new AmbulanceSaveCommand("AMB-01", "Ambulance Alfa", 50000m);

        // Act
        var result = await handler.Handle(cmd, CancellationToken.None);

        // Assert
        result.AmbulanceId.Should().Be("AMB-01");
        _ambulanceRepoMock.Verify(x => x.SaveChanges(It.Is<AmbulanceModel>(a =>
            a.AmbulanceId == "AMB-01" &&
            a.AmbulanceName == "Ambulance Alfa" &&
            a.Abonement == 50000m)), Times.Once);
    }

    [Fact]
    public async Task AmbulanceSaveHandler_GivenExistingAmbulance_UpdatesAndSaves()
    {
        // Arrange
        var existing = new AmbulanceModel("AMB-01", "Old Name");
        _ambulanceRepoMock
            .Setup(x => x.LoadEntity(It.IsAny<IAmbulanceKey>()))
            .Returns(MayBe.From(existing));

        var handler = new AmbulanceSaveHandler(_ambulanceRepoMock.Object);
        var cmd = new AmbulanceSaveCommand("AMB-01", "Updated Name", 75000m);

        // Act
        var result = await handler.Handle(cmd, CancellationToken.None);

        // Assert
        result.AmbulanceId.Should().Be("AMB-01");
        existing.AmbulanceName.Should().Be("Updated Name");
        existing.Abonement.Should().Be(75000m);
        _ambulanceRepoMock.Verify(x => x.SaveChanges(existing), Times.Once);
    }

    [Fact]
    public async Task AmbulanceAddKomponenHandler_AddsComponent()
    {
        // Arrange
        var ambulance = new AmbulanceModel("AMB-01", "Ambulance Alfa");
        _ambulanceRepoMock
            .Setup(x => x.LoadEntity(It.IsAny<IAmbulanceKey>()))
            .Returns(MayBe.From(ambulance));

        var handler = new AmbulanceAddKomponenHandler(_ambulanceRepoMock.Object);
        var cmd = new AmbulanceAddKomponenCommand("AMB-01", "KOMP-01", 100000m, true);

        // Act
        await handler.Handle(cmd, CancellationToken.None);

        // Assert
        ambulance.ListKomponen.Should().HaveCount(1);
        ambulance.ListKomponen[0].KomponenId.Should().Be("KOMP-01");
        ambulance.ListKomponen[0].NilaiTarif.Should().Be(100000m);
        ambulance.ListKomponen[0].IsTetap.Should().BeTrue();
        _ambulanceRepoMock.Verify(x => x.SaveChanges(ambulance), Times.Once);
    }

    [Fact]
    public async Task AmbulanceRemoveKomponenHandler_RemovesComponent()
    {
        // Arrange
        var ambulance = new AmbulanceModel("AMB-01", "Ambulance Alfa");
        ambulance.Add(new AmbulanceKomponenModel("AMB-01", "KOMP-01", 100000m, true));
        _ambulanceRepoMock
            .Setup(x => x.LoadEntity(It.IsAny<IAmbulanceKey>()))
            .Returns(MayBe.From(ambulance));

        var handler = new AmbulanceRemoveKomponenHandler(_ambulanceRepoMock.Object);
        var cmd = new AmbulanceRemoveKomponenCommand("AMB-01", "KOMP-01");

        // Act
        await handler.Handle(cmd, CancellationToken.None);

        // Assert
        ambulance.ListKomponen.Should().BeEmpty();
        _ambulanceRepoMock.Verify(x => x.SaveChanges(ambulance), Times.Once);
    }

    [Fact]
    public async Task AmbulanceAddTujuanHandler_AddsTujuanMapping()
    {
        // Arrange
        var ambulance = new AmbulanceModel("AMB-01", "Ambulance Alfa");
        _ambulanceRepoMock
            .Setup(x => x.LoadEntity(It.IsAny<IAmbulanceKey>()))
            .Returns(MayBe.From(ambulance));

        var handler = new AmbulanceAddTujuanHandler(_ambulanceRepoMock.Object);
        var cmd = new AmbulanceAddTujuanCommand("AMB-01", "TJ-01", 1.5m);

        // Act
        await handler.Handle(cmd, CancellationToken.None);

        // Assert
        ambulance.ListTujuan.Should().HaveCount(1);
        ambulance.ListTujuan[0].TujuanTransportId.Should().Be("TJ-01");
        ambulance.ListTujuan[0].Konstanta.Should().Be(1.5m);
        _ambulanceRepoMock.Verify(x => x.SaveChanges(ambulance), Times.Once);
    }

    [Fact]
    public async Task AmbulanceRemoveTujuanHandler_RemovesTujuanMapping()
    {
        // Arrange
        var ambulance = new AmbulanceModel("AMB-01", "Ambulance Alfa");
        ambulance.AddTujuan(new TransportTujuanModel("AMB-01", "TJ-01", 1.5m));
        _ambulanceRepoMock
            .Setup(x => x.LoadEntity(It.IsAny<IAmbulanceKey>()))
            .Returns(MayBe.From(ambulance));

        var handler = new AmbulanceRemoveTujuanHandler(_ambulanceRepoMock.Object);
        var cmd = new AmbulanceRemoveTujuanCommand("AMB-01", "TJ-01");

        // Act
        await handler.Handle(cmd, CancellationToken.None);

        // Assert
        ambulance.ListTujuan.Should().BeEmpty();
        _ambulanceRepoMock.Verify(x => x.SaveChanges(ambulance), Times.Once);
    }

    [Fact]
    public async Task AmbulanceActivate_And_Deactivate_UpdatesStatus()
    {
        // Arrange
        var ambulance = new AmbulanceModel("AMB-01", "Ambulance Alfa");
        _ambulanceRepoMock
            .Setup(x => x.LoadEntity(It.IsAny<IAmbulanceKey>()))
            .Returns(MayBe.From(ambulance));

        var deactHandler = new AmbulanceDeactivateHandler(_ambulanceRepoMock.Object);
        var actHandler = new AmbulanceActivateHandler(_ambulanceRepoMock.Object);

        // Act & Assert Deactivate
        await deactHandler.Handle(new AmbulanceDeactivateCommand("AMB-01"), CancellationToken.None);
        ambulance.IsAktif.Should().BeFalse();

        // Act & Assert Activate
        await actHandler.Handle(new AmbulanceActivateCommand("AMB-01"), CancellationToken.None);
        ambulance.IsAktif.Should().BeTrue();
    }

    [Fact]
    public async Task AmbulanceGetHandler_ReturnsMappedResponse()
    {
        // Arrange
        var ambulance = new AmbulanceModel("AMB-01", "Ambulance Alfa");
        ambulance.SetAbonement(50000m);
        ambulance.Add(new AmbulanceKomponenModel("AMB-01", "KOMP-01", 100000m, true));
        ambulance.AddTujuan(new TransportTujuanModel("AMB-01", "TJ-01", 2.0m));

        _ambulanceRepoMock
            .Setup(x => x.LoadEntity(It.IsAny<IAmbulanceKey>()))
            .Returns(MayBe.From(ambulance));
        _komponenRepoMock
            .Setup(x => x.ListData(It.IsAny<IEnumerable<IKomponenKey>>()))
            .Returns([KomponenType.Default with { KomponenId = "KOMP-01", KomponenName = "Sewa Mobil" }]);

        var handler = new AmbulanceGetHandler(_ambulanceRepoMock.Object, _komponenRepoMock.Object);

        // Act
        var result = await handler.Handle(new AmbulanceGetQuery("AMB-01"), CancellationToken.None);

        // Assert
        result.AmbulanceId.Should().Be("AMB-01");
        result.AmbulanceName.Should().Be("Ambulance Alfa");
        result.Abonement.Should().Be(50000m);
        result.ListKomponen.Should().HaveCount(1);
        result.ListKomponen.First().DetilTarifId.Should().Be("KOMP-01");
        result.ListKomponen.First().DetilTarifName.Should().Be("Sewa Mobil");
        result.ListTujuan.Should().HaveCount(1);
    }

    [Fact]
    public async Task AmbulanceListHandler_ReturnsAllAmbulances()
    {
        // Arrange
        var amb1 = new AmbulanceModel("AMB-01", "Ambulance 1");
        amb1.Add(new AmbulanceKomponenModel("AMB-01", "KOMP-01", 100000m, true));
        var amb2 = new AmbulanceModel("AMB-02", "Ambulance 2");
        _ambulanceRepoMock.Setup(x => x.ListData()).Returns([amb1, amb2]);
        _komponenRepoMock
            .Setup(x => x.ListData(It.IsAny<IEnumerable<IKomponenKey>>()))
            .Returns([KomponenType.Default with { KomponenId = "KOMP-01", KomponenName = "Sewa Mobil" }]);

        var handler = new AmbulanceListHandler(_ambulanceRepoMock.Object, _komponenRepoMock.Object);

        // Act
        var result = (await handler.Handle(new ListMasterAmbulanceQuery(), CancellationToken.None)).ToList();

        // Assert
        result.Should().HaveCount(2);
        result[0].ListKomponen.Should().HaveCount(1);
        result[0].ListKomponen.First().DetilTarifName.Should().Be("Sewa Mobil");
    }

    [Fact]
    public async Task KomponenLookupHandler_ReturnsAllKomponenOrderedById()
    {
        // Arrange
        _komponenRepoMock
            .Setup(x => x.ListData())
            .Returns([
                KomponenType.Default with { KomponenId = "K-02", KomponenName = "BBM" },
                KomponenType.Default with { KomponenId = "K-01", KomponenName = "Administrasi" }
            ]);

        var handler = new KomponenLookupHandler(_komponenRepoMock.Object);

        // Act
        var result = (await handler.Handle(new KomponenLookupQuery(), CancellationToken.None)).ToList();

        // Assert
        result.Should().HaveCount(2);
        result[0].DetilTarifId.Should().Be("K-01");
        result[0].DetilTarifName.Should().Be("Administrasi");
        result[1].DetilTarifId.Should().Be("K-02");
        result[1].DetilTarifName.Should().Be("BBM");
    }
}
