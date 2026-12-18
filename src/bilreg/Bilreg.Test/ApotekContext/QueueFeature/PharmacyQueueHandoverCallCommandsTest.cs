using Bilreg.Application.ApotekContext.QueueFeature;
using Bilreg.Application.ApotekContext.QueueFeature.UseCases;
using Bilreg.Application.ApotekContext.Shared;
using Bilreg.Domain.ApotekContext.QueueFeature;
using Bilreg.Domain.Shared.Helpers;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Test.ApotekContext.QueueFeature;

public class PharmacyQueueHandoverCallCommandsTest
{
    [Fact]
    public async Task CallSerah_CallsRepo_And_PublishesDisplayRefreshWithHandoverServicePoint()
    {
        var opRepo = new Mock<IPharmacyQueueOperationRepo>();
        var queueRepo = new Mock<IApotekQueueEntryRepo>();
        var publisher = new Mock<IPharmacyQueuePublisher>();
        var clock = new Mock<ITglJamProvider>();
        var auth = new Mock<IAptAuthorizationPolicy>();

        var now = new DateTime(2026, 12, 18, 11, 0, 0);
        clock.Setup(x => x.Now).Returns(now);

        var ws = PharmacyWorkstationModel.Create("WS-SRH-01", "LYAPT", WorkstationTypeEnum.Operator, "Loket Serah 1");
        var rv = new byte[] { 5 };
        var session = new PharmacyWorkstationCallSession(
            "WS-SRH-01", "ANT-1", 3, "SP-FAR-SERAH", WorkstationClaimStateEnum.Called, true, 4, now, now, now, rv);

        opRepo.Setup(x => x.CallSerahWorkstation("WS-SRH-01", null, null, It.IsAny<byte[]>(), "u1", now))
            .Returns(new WorkstationCallMutationResult(true, "ANT-1", 3, "SP-FAR-SERAH", 4, rv));
        opRepo.Setup(x => x.GetWorkstationCall("WS-SRH-01"))
            .Returns(MayBe.From(new PharmacyWorkstationCallRecord(ws, session)));
        queueRepo.Setup(x => x.LoadEntity(It.IsAny<IApotekQueueEntryKey>()))
            .Returns(MayBe.From(ApotekQueueEntryModel.Create("ANT-1", 3, "SP-FAR-BPJS", "A", now, "REG-1", "PAS-1")));

        var sut = new PharmacyQueueHandoverCallCommandsHandler(
            opRepo.Object, queueRepo.Object, publisher.Object, clock.Object, auth.Object);

        var res = await sut.Handle(new PharmacyQueueCallSerahWorkstationCmd("WS-SRH-01", UserId: "u1"), CancellationToken.None);

        res.Success.Should().BeTrue();
        res.QueueLabel.Should().Be("A003");
        res.CalledServicePointId.Should().Be("SP-FAR-SERAH");
        publisher.Verify(x => x.PublishWorklistRefresh("LYAPT", It.IsAny<CancellationToken>()), Times.Once);
        publisher.Verify(x => x.PublishDisplayRefresh("WS-SRH-01", "LYAPT", "SP-FAR-SERAH", 4, It.IsAny<CancellationToken>()), Times.Once);
    }
}
