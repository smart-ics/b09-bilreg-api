using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.ApotekContext.ConfigFeature;
using Bilreg.Application.ApotekContext.QueueFeature;
using Bilreg.Application.ApotekContext.QueueFeature.UseCases;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.ApotekContext.ConfigFeature;
using Bilreg.Domain.ApotekContext.QueueFeature;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Test.ApotekContext.QueueFeature;

public class WorkstationCommandsTest
{
    private readonly Mock<IPharmacyWorkstationRepo> _wsRepo = new();
    private readonly Mock<IServicePointWorkstationRepo> _spwRepo = new();
    private readonly Mock<IPharmacyServicePointRepo> _spRepo = new();
    private readonly Mock<IPharmacyQueueOperationRepo> _opRepo = new();
    private readonly Mock<IApotekQueueEntryRepo> _queueRepo = new();
    private readonly Mock<IAptConfigLocalRepo> _configLocalRepo = new();
    private readonly Mock<ILayananRepo> _layananRepo = new();

    private WorkstationCommandsHandler CreateSut() => new(
        _wsRepo.Object, _spwRepo.Object, _spRepo.Object,
        _opRepo.Object, _queueRepo.Object, _configLocalRepo.Object, _layananRepo.Object);

    private static LayananType FakeLayanan(string id, string name)
        => LayananType.Default with { LayananId = id, LayananName = name };

    [Fact]
    public async Task CreateWorkstation_SavesAndReturnsSummary()
    {
        _wsRepo.Setup(x => x.LoadEntity(It.IsAny<IPharmacyWorkstationKey>()))
            .Returns(MayBe<PharmacyWorkstationModel>.None);
        _layananRepo.Setup(x => x.LoadEntity(It.IsAny<ILayananKey>()))
            .Returns(MayBe.From(FakeLayanan("LYAPT", "Apotek Rajal")));

        var res = await CreateSut().Handle(
            new CreateWorkstationCmd("WS-OP-01", "LYAPT", WorkstationTypeEnum.Operator, "Loket 1"),
            CancellationToken.None);

        res.WorkstationId.Should().Be("WS-OP-01");
        res.LayananName.Should().Be("Apotek Rajal");
        res.WorkstationType.Should().Be(WorkstationTypeEnum.Operator);
        _wsRepo.Verify(x => x.SaveChanges(It.IsAny<PharmacyWorkstationModel>()), Times.Once);
    }

    [Fact]
    public async Task DeleteWorkstation_Throws_WhenHasActiveCall()
    {
        var ws = PharmacyWorkstationModel.Create("WS-OP-01", "LYAPT", WorkstationTypeEnum.Operator, "Loket 1");
        _wsRepo.Setup(x => x.LoadEntity(It.IsAny<IPharmacyWorkstationKey>())).Returns(MayBe.From(ws));
        _wsRepo.Setup(x => x.HasActiveCall("WS-OP-01")).Returns(true);

        var act = () => CreateSut().Handle(new DeleteWorkstationCmd("WS-OP-01"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _wsRepo.Verify(x => x.DeleteEntity(It.IsAny<IPharmacyWorkstationKey>()), Times.Never);
    }

    [Fact]
    public async Task GetWorkstation_HydratesServicePoints_DeviceConfig_And_ActiveCall()
    {
        var ws = PharmacyWorkstationModel.Create("WS-OP-01", "LYAPT", WorkstationTypeEnum.Operator, "Loket 1");
        var sp = PharmacyServicePointModel.Create("SP-BPJS", "LYAPT", "BPJS", "A", ServiceStageEnum.Intake, IntakeScopeEnum.Bpjs);
        var now = new DateTime(2026, 12, 18, 10, 0, 0);

        _wsRepo.Setup(x => x.LoadEntity(It.IsAny<IPharmacyWorkstationKey>())).Returns(MayBe.From(ws));
        _layananRepo.Setup(x => x.LoadEntity(It.IsAny<ILayananKey>())).Returns(MayBe.From(FakeLayanan("LYAPT", "Apotek Rajal")));
        _spwRepo.Setup(x => x.ListByWorkstation("WS-OP-01"))
            .Returns([ServicePointWorkstationModel.Create("SP-BPJS", "WS-OP-01", 1, "sys", now)]);
        _spRepo.Setup(x => x.LoadEntity(It.IsAny<IPharmacyServicePointKey>())).Returns(MayBe.From(sp));
        _configLocalRepo.Setup(x => x.ListByKeyWorkstation(AptConfigKeys.PrinterProxyPort, "WS-OP-01"))
            .Returns([new AptConfigLocalModel(AptConfigKeys.PrinterProxyPort, "WS-OP-01", "9100", "u", now, "u", now)]);
        _configLocalRepo.Setup(x => x.ListByKeyWorkstation(AptConfigKeys.AudioEnabled, "WS-OP-01")).Returns([]);
        _configLocalRepo.Setup(x => x.ListByKeyWorkstation(AptConfigKeys.PollIntervalMs, "WS-OP-01")).Returns([]);
        _configLocalRepo.Setup(x => x.ListByKeyWorkstation(AptConfigKeys.LocationName, "WS-OP-01"))
            .Returns([new AptConfigLocalModel(AptConfigKeys.LocationName, "WS-OP-01", "Lantai 1", "u", now, "u", now)]);
        _opRepo.Setup(x => x.GetWorkstationCall("WS-OP-01"))
            .Returns(MayBe.From(new PharmacyWorkstationCallRecord(ws, PharmacyWorkstationCallSession.Idle("WS-OP-01"))));

        var res = await CreateSut().Handle(new GetWorkstationQry("WS-OP-01"), CancellationToken.None);

        res.LayananName.Should().Be("Apotek Rajal");
        res.ServicePoints.Should().ContainSingle(x => x.ServicePointId == "SP-BPJS");
        res.DeviceConfig.PrinterProxyPort.Should().Be(9100);
        res.DeviceConfig.LocationName.Should().Be("Lantai 1");
        res.ActiveCall.Should().NotBeNull();
        res.ActiveCall!.IsActive.Should().BeFalse();
    }
}
