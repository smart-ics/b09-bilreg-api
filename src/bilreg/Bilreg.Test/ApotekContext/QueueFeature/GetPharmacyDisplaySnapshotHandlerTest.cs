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

public class GetPharmacyDisplaySnapshotHandlerTest
{
    [Fact]
    public async Task Handle_FiltersActiveCallsByAssignedServicePoints_And_ExposesZeroPii()
    {
        var wsRepo = new Mock<IPharmacyWorkstationRepo>();
        var spwRepo = new Mock<IServicePointWorkstationRepo>();
        var spRepo = new Mock<IPharmacyServicePointRepo>();
        var opRepo = new Mock<IPharmacyQueueOperationRepo>();
        var queueRepo = new Mock<IApotekQueueEntryRepo>();
        var configLocalRepo = new Mock<IAptConfigLocalRepo>();
        var layananRepo = new Mock<ILayananRepo>();

        var now = new DateTime(2026, 12, 18, 10, 0, 0);
        var disp = PharmacyWorkstationModel.Create("DISP-01", "LYAPT", WorkstationTypeEnum.Display, "TV Ruang Tunggu");
        var spBpjs = PharmacyServicePointModel.Create("SP-BPJS", "LYAPT", "BPJS", "A", ServiceStageEnum.Intake, IntakeScopeEnum.Bpjs);

        wsRepo.Setup(x => x.LoadEntity(It.IsAny<IPharmacyWorkstationKey>())).Returns(MayBe.From(disp));
        layananRepo.Setup(x => x.LoadEntity(It.IsAny<ILayananKey>()))
            .Returns(MayBe.From(LayananType.Default with { LayananId = "LYAPT", LayananName = "Apotek Rajal" }));
        spwRepo.Setup(x => x.ListByWorkstation("DISP-01"))
            .Returns([ServicePointWorkstationModel.Create("SP-BPJS", "DISP-01", 1, "sys", now)]);
        spRepo.Setup(x => x.LoadEntity(It.Is<IPharmacyServicePointKey>(k => k.ServicePointId == "SP-BPJS")))
            .Returns(MayBe.From(spBpjs));

        configLocalRepo.Setup(x => x.ListByKeyWorkstation(AptConfigKeys.AudioEnabled, "DISP-01"))
            .Returns([new AptConfigLocalModel(AptConfigKeys.AudioEnabled, "DISP-01", "true", "u", now, "u", now)]);
        configLocalRepo.Setup(x => x.ListByKeyWorkstation(AptConfigKeys.PollIntervalMs, "DISP-01"))
            .Returns([new AptConfigLocalModel(AptConfigKeys.PollIntervalMs, "DISP-01", "10000", "u", now, "u", now)]);
        configLocalRepo.Setup(x => x.ListByKeyWorkstation(AptConfigKeys.LocationName, "DISP-01"))
            .Returns([new AptConfigLocalModel(AptConfigKeys.LocationName, "DISP-01", "Lantai 1", "u", now, "u", now)]);

        var op1 = PharmacyWorkstationModel.Create("OP-1", "LYAPT", WorkstationTypeEnum.Operator, "Loket 1");
        var op2 = PharmacyWorkstationModel.Create("OP-2", "LYAPT", WorkstationTypeEnum.Operator, "Loket 2");
        opRepo.Setup(x => x.ListActiveWorkstationCalls("LYAPT"))
            .Returns([
                new PharmacyWorkstationCallRecord(op1, new PharmacyWorkstationCallSession("OP-1", "ANT-1", 1, "SP-BPJS", WorkstationClaimStateEnum.Called, true, 1, now, now, now, [1])),
                new PharmacyWorkstationCallRecord(op2, new PharmacyWorkstationCallSession("OP-2", "ANT-1", 2, "SP-UMUM", WorkstationClaimStateEnum.Called, true, 2, now, now, now, [2]))
            ]);

        var e1 = ApotekQueueEntryModel.Create("ANT-1", 1, "SP-BPJS", "A", now, "REG-1", "PAS-1");
        var e2 = ApotekQueueEntryModel.Create("ANT-1", 2, "SP-UMUM", "B", now, "REG-2", "PAS-2");
        queueRepo.Setup(x => x.ListActiveByDepo("LYAPT")).Returns([e1, e2]);

        var sut = new GetPharmacyDisplaySnapshotHandler(
            wsRepo.Object, spwRepo.Object, spRepo.Object, opRepo.Object, queueRepo.Object, configLocalRepo.Object, layananRepo.Object);

        var res = await sut.Handle(new GetPharmacyDisplaySnapshotQry("DISP-01"), CancellationToken.None);

        res.Workstation.WorkstationId.Should().Be("DISP-01");
        res.DeviceConfig.AudioEnabled.Should().BeTrue();
        res.DeviceConfig.PollIntervalMs.Should().Be(10000);
        res.ActiveCalls.Should().ContainSingle(c => c.WorkstationId == "OP-1" && c.QueueLabel == "A001");
        res.Waiting.Should().ContainSingle(w => w.QueueLabel == "A001");
    }
}
