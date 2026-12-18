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

public class PharmacyQueueIntakeCallCommandsTest
{
    private readonly Mock<IPharmacyQueueOperationRepo> _opRepo = new();
    private readonly Mock<IApotekQueueEntryRepo> _queueRepo = new();
    private readonly Mock<IPharmacyQueuePublisher> _publisher = new();
    private readonly Mock<ITglJamProvider> _clock = new();
    private readonly Mock<IAptAuthorizationPolicy> _auth = new();

    private PharmacyQueueIntakeCallCommandsHandler CreateSut() => new(
        _opRepo.Object, _queueRepo.Object, _publisher.Object, _clock.Object, _auth.Object);

    [Fact]
    public async Task CallNext_CallsRepo_And_PublishesWorklistAndDisplayRefresh()
    {
        var now = new DateTime(2026, 12, 18, 10, 0, 0);
        _clock.Setup(x => x.Now).Returns(now);

        var ws = PharmacyWorkstationModel.Create("WS-OP-01", "LYAPT", WorkstationTypeEnum.Operator, "Loket 1");
        var rv = new byte[] { 1, 2, 3 };
        var session = new PharmacyWorkstationCallSession(
            "WS-OP-01", "ANT-1", 1, "SP-BPJS", WorkstationClaimStateEnum.Called, true, 1, now, now, now, rv);

        _opRepo.Setup(x => x.CallNextWorkstation("WS-OP-01", null, null, It.IsAny<byte[]>(), "usr1", now))
            .Returns(new WorkstationCallMutationResult(true, "ANT-1", 1, "SP-BPJS", 1, rv));
        _opRepo.Setup(x => x.GetWorkstationCall("WS-OP-01"))
            .Returns(MayBe.From(new PharmacyWorkstationCallRecord(ws, session)));
        _queueRepo.Setup(x => x.LoadEntity(It.IsAny<IApotekQueueEntryKey>()))
            .Returns(MayBe.From(ApotekQueueEntryModel.Create("ANT-1", 1, "SP-BPJS", "A", now, "REG-1", "PAS-1")));

        var res = await CreateSut().Handle(new PharmacyQueueCallNextCmd("WS-OP-01", UserId: "usr1"), CancellationToken.None);

        res.Success.Should().BeTrue();
        res.QueueLabel.Should().Be("A001");
        res.CalledServicePointId.Should().Be("SP-BPJS");
        _publisher.Verify(x => x.PublishWorklistRefresh("LYAPT", It.IsAny<CancellationToken>()), Times.Once);
        _publisher.Verify(x => x.PublishDisplayRefresh("WS-OP-01", "LYAPT", "SP-BPJS", 1, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Recall_StartService_Skip_Release_DelegateToRepo()
    {
        var now = new DateTime(2026, 12, 18, 10, 0, 0);
        _clock.Setup(x => x.Now).Returns(now);
        var ws = PharmacyWorkstationModel.Create("WS-OP-01", "LYAPT", WorkstationTypeEnum.Operator, "Loket 1");
        var rv = new byte[] { 1 };
        var session = PharmacyWorkstationCallSession.Idle("WS-OP-01");

        _opRepo.Setup(x => x.GetWorkstationCall("WS-OP-01"))
            .Returns(MayBe.From(new PharmacyWorkstationCallRecord(ws, session)));
        _opRepo.Setup(x => x.RecallWorkstation("WS-OP-01", rv, "u", now))
            .Returns(new WorkstationCallMutationResult(true, "ANT-1", 1, "SP-BPJS", 2, rv));
        _opRepo.Setup(x => x.StartServiceWorkstation("WS-OP-01", rv, "u", now))
            .Returns(new WorkstationCallMutationResult(true, "ANT-1", 1, "SP-BPJS", 2, rv));
        _opRepo.Setup(x => x.SkipWorkstation("WS-OP-01", "Tidak ada", rv, "u", now))
            .Returns(new WorkstationCallMutationResult(true, "ANT-1", 1, "SP-BPJS", 2, rv));
        _opRepo.Setup(x => x.ReleaseWorkstation("WS-OP-01", rv, "u", now))
            .Returns(new WorkstationCallMutationResult(true, "ANT-1", 1, "SP-BPJS", 2, rv));

        var sut = CreateSut();
        (await sut.Handle(new PharmacyQueueRecallWorkstationCmd("WS-OP-01", rv, "u"), CancellationToken.None)).Success.Should().BeTrue();
        (await sut.Handle(new PharmacyQueueStartServiceWorkstationCmd("WS-OP-01", rv, "u"), CancellationToken.None)).Success.Should().BeTrue();
        (await sut.Handle(new PharmacyQueueSkipWorkstationCmd("WS-OP-01", "Tidak ada", rv, "u"), CancellationToken.None)).Success.Should().BeTrue();
        (await sut.Handle(new PharmacyQueueReleaseWorkstationCmd("WS-OP-01", rv, "u"), CancellationToken.None)).Success.Should().BeTrue();
    }
}
