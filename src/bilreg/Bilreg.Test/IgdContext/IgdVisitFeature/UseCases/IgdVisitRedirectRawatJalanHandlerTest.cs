using Bilreg.Application.AdmisiContext.BookingFeature.UseCases;
using Bilreg.Application.IgdContext.BedIgdFeature;
using Bilreg.Application.IgdContext.IgdVisitFeature;
using Bilreg.Application.IgdContext.IgdVisitFeature.UseCases;
using Bilreg.Application.IgdContext.RedirectRajalFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.IgdContext.BedIgdFeature;
using Bilreg.Domain.IgdContext.IgdVisitFeature;
using Bilreg.Domain.IgdContext.RedirectRajalFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Test.Shared;
using FluentAssertions;
using MediatR;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.IgdContext.IgdVisitFeature.UseCases;

public class IgdVisitRedirectRawatJalanHandlerTest
{
    private readonly Mock<IIgdVisitRepo> _visitRepo = new();
    private readonly Mock<IRedirectRajalRepo> _redirectRepo = new();
    private readonly Mock<IBedIgdRepo> _bedRepo = new();
    private readonly Mock<IPakaiBedIgdRepo> _pakaiBedRepo = new();
    private readonly Mock<IMediator> _mediator = new();

    private const string IgdVisitId = "IGV-001";
    private const string UserId = "USER-01";

    private IgdVisitRedirectRawatJalanHandler CreateSut() => new(
        _visitRepo.Object,
        _redirectRepo.Object,
        _bedRepo.Object,
        _pakaiBedRepo.Object,
        _mediator.Object,
        TestTglJamProvider.Instance);

    private static IgdVisitRedirectRawatJalanCmd CreateValidCmd(
        string pasienName = "Budi Santoso",
        string tglLahir = "1990-05-12",
        string gender = "L",
        string noTelp = "08123456789",
        string alamat = "Jl. Merdeka 1") => new(
        IgdVisitId: IgdVisitId,
        TglBerobat: "2026-01-15",
        LayananId: "LYN-POLI-01",
        DokterId: "DOK-01",
        JamMulai: "09:00",
        PasienName: pasienName,
        TglLahir: tglLahir,
        Gender: gender,
        NoTelp: noTelp,
        Alamat: alamat,
        Reason: "Alihkan dari IGD ke Poliklinik",
        UserId: UserId);

    private static IgdVisitModel CreateActiveVisit(
        bool isAnonymous = false,
        string bedId = "-",
        bool hasReg = false,
        bool isVoided = false)
    {
        var audit = new AuditInfoType("creator", TestTglJamProvider.Instance.Now.AddMinutes(-30));
        var visitor = isAnonymous
            ? new VisitorType("Mr. X", "L", new DateOnly(3000, 1, 1), "-")
            : new VisitorType("Budi Lama", "L", new DateOnly(1990, 5, 12), "08111111");

        var reg = hasReg
            ? new RegReff("REG-001", "PSN-001", "Budi")
            : RegModel.Default.ToReff();

        var auditTrail = AuditTrailType.Create(audit.UserId, audit.Timestamp);
        if (isVoided)
            auditTrail.Batal(audit.UserId, audit.Timestamp);

        return new IgdVisitModel(
            igdVisitId: IgdVisitId,
            daftarDateTime: audit.Timestamp,
            visitor: visitor,
            dokter: PpaType.Default.ToReff(),
            hasTriage: bedId != "-",
            triage: IgdVisitTriageType.Default,
            administrativeState: hasReg ? AdministrativeStateEnum.Registered : AdministrativeStateEnum.Daftar,
            reg: reg,
            redirection: RedirectionType.Default,
            bedId: bedId,
            triageMethod: TriageMethodEnum.Ats,
            triageColor: TriageColorEnum.Green,
            lastTriageAt: audit.Timestamp,
            nextReTriageAt: new DateTime(3000, 1, 1),
            auditTrail: auditTrail,
            dischargeAudit: AuditInfoType.Default,
            listTriage: [],
            listEvent: []);
    }

    [Fact]
    public async Task Handle_WithoutBed_CreatesBookingUpdatesVisitorAndRedirects()
    {
        var visit = CreateActiveVisit(isAnonymous: true, bedId: "-");
        _visitRepo.Setup(r => r.LoadEntity(It.IsAny<IIgdVisitKey>())).Returns(MayBe.From(visit));

        BookingCreateCmd? capturedBookingCmd = null;
        _mediator
            .Setup(m => m.Send(It.IsAny<BookingCreateCmd>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<BookingCreateResponse>, CancellationToken>((req, _) => capturedBookingCmd = (BookingCreateCmd)req)
            .ReturnsAsync(new BookingCreateResponse(
                BookingId: "BOK-2026-001",
                NoAntrian: 7,
                IsDuplicated: false,
                IsCreated: true,
                PasienTrackerId: "TRK-001",
                Candidates: [],
                QueueLabel: "A-07",
                PrefixAntrian: "A"));

        RedirectRajalModel? savedRedirect = null;
        _redirectRepo
            .Setup(r => r.SaveChanges(It.IsAny<RedirectRajalModel>()))
            .Callback<RedirectRajalModel>(m => savedRedirect = m);

        var cmd = CreateValidCmd(noTelp: "", alamat: "");
        var response = await CreateSut().Handle(cmd, CancellationToken.None);

        response.IgdVisitId.Should().Be(IgdVisitId);
        response.BookingId.Should().Be("BOK-2026-001");
        response.NoAntrian.Should().Be(7);
        response.QueueLabel.Should().Be("A-07");
        response.RedirectRajalId.Should().NotBeNullOrWhiteSpace();

        capturedBookingCmd.Should().NotBeNull();
        capturedBookingCmd!.PasienId.Should().BeEmpty();
        capturedBookingCmd.IsForceDuplicatedTracker.Should().BeTrue();
        capturedBookingCmd.NoTelp.Should().Be("-");
        capturedBookingCmd.Alamat.Should().Be("-");
        capturedBookingCmd.PasienName.Should().Be("Budi Santoso");

        visit.IsRedirected.Should().BeTrue();
        visit.Visitor.VisitorName.Should().Be("Budi Santoso");
        visit.Visitor.TglLahir.Should().Be(new DateOnly(1990, 5, 12));
        visit.ListEvent.Should().Contain(e => e.EventKind == IgdEventEnum.Redirect && e.Notes.Contains("BOK-2026-001") && e.Notes.Contains("A-07"));

        savedRedirect.Should().NotBeNull();
        savedRedirect!.BookingId.Should().Be("BOK-2026-001");
        savedRedirect.VisitorName.Should().Be("Budi Santoso");

        _bedRepo.Verify(r => r.LoadEntity(It.IsAny<IBedIgdKey>()), Times.Never);
        _pakaiBedRepo.Verify(r => r.LoadOpenForBed(It.IsAny<IBedIgdKey>()), Times.Never);
        _redirectRepo.Verify(r => r.SaveChanges(It.IsAny<RedirectRajalModel>()), Times.Once);
        _visitRepo.Verify(r => r.SaveChanges(visit), Times.Once);
    }

    [Fact]
    public async Task Handle_WithOccupiedBed_ReleasesBedAutomaticallyAndRedirects()
    {
        var audit = new AuditInfoType("creator", TestTglJamProvider.Instance.Now.AddMinutes(-30));
        var bed = BedIgdModel.CreateMaster("BED-01", "Bed 01", "IGD", audit);
        bed.Occupy(IgdVisitId, audit);
        var visit = CreateActiveVisit(isAnonymous: false, bedId: "BED-01");
        var pakaiBed = PakaiBedIgdModel.Open(visit, bed, audit);

        _visitRepo.Setup(r => r.LoadEntity(It.IsAny<IIgdVisitKey>())).Returns(MayBe.From(visit));
        _bedRepo.Setup(r => r.LoadEntity(It.IsAny<IBedIgdKey>())).Returns(MayBe.From(bed));
        _pakaiBedRepo.Setup(r => r.LoadOpenForBed(It.IsAny<IBedIgdKey>())).Returns(MayBe.From(pakaiBed));

        _mediator
            .Setup(m => m.Send(It.IsAny<BookingCreateCmd>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BookingCreateResponse(
                BookingId: "BOK-2026-002",
                NoAntrian: 3,
                IsDuplicated: false,
                IsCreated: true,
                PasienTrackerId: "TRK-002",
                Candidates: [],
                QueueLabel: "B-03",
                PrefixAntrian: "B"));

        var response = await CreateSut().Handle(CreateValidCmd(), CancellationToken.None);

        response.BookingId.Should().Be("BOK-2026-002");
        bed.CurrentIgdVisitId.Should().Be("-");
        pakaiBed.CheckOutUserId.Should().Be(UserId);
        visit.HasObserved.Should().BeFalse();
        visit.BedId.Should().Be("-");
        visit.IsRedirected.Should().BeTrue();
        visit.ListEvent.Should().Contain(e => e.EventKind == IgdEventEnum.CheckOut);
        visit.ListEvent.Should().Contain(e => e.EventKind == IgdEventEnum.Redirect);

        _bedRepo.Verify(r => r.SaveChanges(bed), Times.Once);
        _pakaiBedRepo.Verify(r => r.SaveChanges(pakaiBed), Times.Once);
        _redirectRepo.Verify(r => r.SaveChanges(It.IsAny<RedirectRajalModel>()), Times.Once);
        _visitRepo.Verify(r => r.SaveChanges(visit), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenVisitHasReg_ThrowsInvalidOperationExceptionAndDoesNotCreateBooking()
    {
        var visit = CreateActiveVisit(hasReg: true);
        _visitRepo.Setup(r => r.LoadEntity(It.IsAny<IIgdVisitKey>())).Returns(MayBe.From(visit));

        var act = async () => await CreateSut().Handle(CreateValidCmd(), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _mediator.Verify(m => m.Send(It.IsAny<BookingCreateCmd>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenVisitIsTerminal_ThrowsInvalidOperationExceptionAndDoesNotCreateBooking()
    {
        var visit = CreateActiveVisit(isVoided: true);
        _visitRepo.Setup(r => r.LoadEntity(It.IsAny<IIgdVisitKey>())).Returns(MayBe.From(visit));

        var act = async () => await CreateSut().Handle(CreateValidCmd(), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _mediator.Verify(m => m.Send(It.IsAny<BookingCreateCmd>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("Mr. X", "1990-05-12")]
    [InlineData("Mrs. X", "1990-05-12")]
    [InlineData("Mr./Mrs. X", "1990-05-12")]
    [InlineData("Budi Santoso", "3000-01-01")]
    public async Task Handle_WhenAnonymousIdentity_ThrowsArgumentExceptionAndDoesNotCreateBooking(
        string pasienName,
        string tglLahir)
    {
        var visit = CreateActiveVisit(isAnonymous: true);
        _visitRepo.Setup(r => r.LoadEntity(It.IsAny<IIgdVisitKey>())).Returns(MayBe.From(visit));

        var cmd = CreateValidCmd(pasienName: pasienName, tglLahir: tglLahir);
        var act = async () => await CreateSut().Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
        _mediator.Verify(m => m.Send(It.IsAny<BookingCreateCmd>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenBookingCreateThrows_DoesNotModifyBedOrVisitOrRedirect()
    {
        var audit = new AuditInfoType("creator", new DateTime(2026, 1, 1, 8, 0, 0));
        var bed = BedIgdModel.CreateMaster("BED-01", "Bed 01", "IGD", audit);
        bed.Occupy(IgdVisitId, audit);
        var visit = CreateActiveVisit(bedId: "BED-01");

        _visitRepo.Setup(r => r.LoadEntity(It.IsAny<IIgdVisitKey>())).Returns(MayBe.From(visit));
        _mediator
            .Setup(m => m.Send(It.IsAny<BookingCreateCmd>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Kuota dokter penuh"));

        var act = async () => await CreateSut().Handle(CreateValidCmd(), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Kuota dokter penuh*");
        visit.BedId.Should().Be("BED-01");
        visit.IsRedirected.Should().BeFalse();
        bed.CurrentIgdVisitId.Should().Be(IgdVisitId);

        _bedRepo.Verify(r => r.SaveChanges(It.IsAny<BedIgdModel>()), Times.Never);
        _pakaiBedRepo.Verify(r => r.SaveChanges(It.IsAny<PakaiBedIgdModel>()), Times.Never);
        _redirectRepo.Verify(r => r.SaveChanges(It.IsAny<RedirectRajalModel>()), Times.Never);
        _visitRepo.Verify(r => r.SaveChanges(It.IsAny<IgdVisitModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenBookingNotCreated_ThrowsInvalidOperationExceptionAndDoesNotModifyState()
    {
        var visit = CreateActiveVisit(bedId: "BED-01");
        _visitRepo.Setup(r => r.LoadEntity(It.IsAny<IIgdVisitKey>())).Returns(MayBe.From(visit));
        _mediator
            .Setup(m => m.Send(It.IsAny<BookingCreateCmd>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BookingCreateResponse("-", 0, true, false, "-", []));

        var act = async () => await CreateSut().Handle(CreateValidCmd(), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        visit.BedId.Should().Be("BED-01");
        visit.IsRedirected.Should().BeFalse();

        _bedRepo.Verify(r => r.SaveChanges(It.IsAny<BedIgdModel>()), Times.Never);
        _pakaiBedRepo.Verify(r => r.SaveChanges(It.IsAny<PakaiBedIgdModel>()), Times.Never);
        _redirectRepo.Verify(r => r.SaveChanges(It.IsAny<RedirectRajalModel>()), Times.Never);
        _visitRepo.Verify(r => r.SaveChanges(It.IsAny<IgdVisitModel>()), Times.Never);
    }
}
