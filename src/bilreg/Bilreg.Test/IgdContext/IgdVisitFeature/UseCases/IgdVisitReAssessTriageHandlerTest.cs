using Bilreg.Application.AdmisiContext.PpaFeature;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.IgdContext;
using Bilreg.Application.IgdContext.IgdVisitFeature;
using Bilreg.Application.IgdContext.IgdVisitFeature.TriageEngine;
using Bilreg.Application.IgdContext.IgdVisitFeature.UseCases;
using Bilreg.Application.IgdContext.IgdVisitSmassTaskFeature;
using Bilreg.Application.IgdContext.Integration;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.IgdContext.IgdVisitFeature;
using Bilreg.Domain.IgdContext.IgdVisitSmassTaskFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Test.Shared;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.IgdContext.IgdVisitFeature.UseCases;

public class IgdVisitReAssessTriageHandlerTest
{
    private readonly Mock<IIgdVisitRepo> _visitRepo = new();
    private readonly Mock<IPpaRepo> _ppaRepo = new();
    private readonly Mock<IIgdVisitSmassTaskRepo> _smassTaskRepo = new();
    private readonly Mock<ISmassAssessmentGateway> _smassGateway = new();
    private readonly Mock<IEmrLabelGateway> _emrLabelGateway = new();
    private readonly Mock<IRegRepo> _regRepo = new();
    private readonly ITglJamProvider _tglJamProvider = new TestTglJamProvider(new DateTime(2026, 1, 1, 10, 0, 0));
    private readonly ITriageMethodEngineResolver _engineResolver =
        new TriageMethodEngineResolver(new[] { new AtsTriageEngine() });

    private readonly IgdVisitOptions _options = new()
    {
        EnableSmassIntegration = false
    };

    private const string IgdVisitId = "IGV-2026-0001";
    private const string DoctorUserId = "DK01";
    private const string NurseUserId = "PR01";

    public IgdVisitReAssessTriageHandlerTest()
    {
        _smassGateway
            .Setup(g => g.EvaluateIgdTriage(It.IsAny<SmassEvaluateIgdTriageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SmassEvaluateIgdTriageResult(
                Success: false,
                TriageScore: 0,
                AtsLevel: null,
                TriageColor: null,
                AirwaysComponentScore: 0,
                BreathingComponentScore: 0,
                CirculationComponentScore: 0,
                GcsComponentScore: 0,
                ErrorMessage: "Default mock fallback"));
    }

    private IgdVisitReAssessTriageHandler CreateSut()
    {
        var evaluationService = new TriageEvaluationService(
            _smassGateway.Object,
            _engineResolver,
            Options.Create(_options));

        return new IgdVisitReAssessTriageHandler(
            _visitRepo.Object,
            _ppaRepo.Object,
            evaluationService,
            _tglJamProvider,
            _smassTaskRepo.Object,
            _smassGateway.Object,
            _emrLabelGateway.Object,
            _regRepo.Object,
            Options.Create(_options));
    }

    private static IgdVisitModel CreateTestVisitWithInitialTriage(string igdVisitId = IgdVisitId)
    {
        var audit = new AuditInfoType("creator", new DateTime(2026, 1, 1, 8, 0, 0));
        var visitor = new VisitorType("Pasien Tes", "L", new DateOnly(1990, 1, 1), "0812000");
        var visit = IgdVisitModel.Create(visitor, audit);

        // Initial triage: ATS3 (Yellow)
        visit.AssessTriage(
            assessment: new AtsAssessmentType(0, 3, 2, 4, 6, 5),
            method: TriageMethodEnum.Ats,
            level: TriageLevelEnum.Ats3,
            color: TriageColorEnum.Yellow,
            notes: "Triase Awal",
            isManualOverrideBlack: false,
            overrideByUserId: "-",
            overrideReason: "-",
            nextReTriageAt: new DateTime(2026, 1, 1, 8, 30, 0),
            audit: audit);

        return visit;
    }

    private static PpaType CreateDoctorPpa(string ppaId = DoctorUserId)
    {
        var satTugas = new SatTugasType("ST-DOK", "Dokter Umum", ProfesiType.Dokter);
        var listSatTugas = new[] { new PpaSatTugasType(satTugas, true) };
        return new PpaType(ppaId, "dr. Budi", "Budi", SmfType.Default, GroupSpesialisType.Default,
            listLayanan: [], listSatTugas: listSatTugas, listContact: []);
    }

    private static PpaType CreateNursePpa(string ppaId = NurseUserId)
    {
        var satTugas = new SatTugasType("ST-PRW", "Perawat IGD", ProfesiType.Perawat);
        var listSatTugas = new[] { new PpaSatTugasType(satTugas, true) };
        return new PpaType(ppaId, "Ns. Siti", "Siti", SmfType.Default, GroupSpesialisType.Default,
            listLayanan: [], listSatTugas: listSatTugas, listContact: []);
    }

    [Fact]
    public async Task Handle_WhenManualOverrideBlackAndUserNotDoctor_ThrowsUnauthorizedAccessException()
    {
        // Arrange
        var nurse = CreateNursePpa();
        _ppaRepo.Setup(r => r.LoadEntity(It.Is<IPpaKey>(k => k.PpaId == NurseUserId)))
            .Returns(MayBe.From(nurse));

        var cmd = new IgdVisitReAssessTriageCmd(
            IgdVisitId: IgdVisitId,
            AirwaysScore: 0,
            BreathingScore: 0,
            BloodCirculationScore: 0,
            GcsEyeScore: 1,
            GcsMotorScore: 1,
            GcsVoiceScore: 1,
            IsManualOverrideBlack: true,
            OverrideReason: "Kondisi memburuk, henti jantung di ruang tindakan",
            Notes: "Re-triase henti jantung",
            UserId: NurseUserId);

        var sut = CreateSut();

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<UnauthorizedAccessException>()
            .WithMessage($"Petugas '{NurseUserId}' bukan dokter; tidak berwenang menetapkan status Black.");
        _visitRepo.Verify(r => r.SaveChanges(It.IsAny<IgdVisitModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenManualOverrideBlackAndUserNotFound_ThrowsKeyNotFoundException()
    {
        // Arrange
        const string unknownUser = "UNKNOWN-99";
        _ppaRepo.Setup(r => r.LoadEntity(It.Is<IPpaKey>(k => k.PpaId == unknownUser)))
            .Returns(MayBe<PpaType>.None);

        var cmd = new IgdVisitReAssessTriageCmd(
            IgdVisitId: IgdVisitId,
            AirwaysScore: 0,
            BreathingScore: 0,
            BloodCirculationScore: 0,
            GcsEyeScore: 1,
            GcsMotorScore: 1,
            GcsVoiceScore: 1,
            IsManualOverrideBlack: true,
            OverrideReason: "Pasien henti napas saat observasi",
            Notes: "Re-triase",
            UserId: unknownUser);

        var sut = CreateSut();

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage($"Petugas '{unknownUser}' tidak ditemukan.");
        _visitRepo.Verify(r => r.SaveChanges(It.IsAny<IgdVisitModel>()), Times.Never);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-")]
    [InlineData(" - ")]
    public async Task Handle_WhenManualOverrideBlackAndEmptyReason_ThrowsArgumentException(string? badReason)
    {
        // Arrange
        var cmd = new IgdVisitReAssessTriageCmd(
            IgdVisitId: IgdVisitId,
            AirwaysScore: 0,
            BreathingScore: 0,
            BloodCirculationScore: 0,
            GcsEyeScore: 1,
            GcsMotorScore: 1,
            GcsVoiceScore: 1,
            IsManualOverrideBlack: true,
            OverrideReason: badReason!,
            Notes: "Re-triase override test",
            UserId: DoctorUserId);

        var sut = CreateSut();

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("Alasan klinis Manual Override Black wajib diisi.");
        _ppaRepo.Verify(r => r.LoadEntity(It.IsAny<IPpaKey>()), Times.Never);
        _visitRepo.Verify(r => r.SaveChanges(It.IsAny<IgdVisitModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenManualOverrideBlackAndDoctorValid_SavesTriageWithBlackStatus()
    {
        // Arrange
        var doctor = CreateDoctorPpa();
        var visit = CreateTestVisitWithInitialTriage();

        _ppaRepo.Setup(r => r.LoadEntity(It.Is<IPpaKey>(k => k.PpaId == DoctorUserId)))
            .Returns(MayBe.From(doctor));
        _visitRepo.Setup(r => r.LoadEntity(It.Is<IIgdVisitKey>(k => k.IgdVisitId == IgdVisitId)))
            .Returns(MayBe.From(visit));

        var cmd = new IgdVisitReAssessTriageCmd(
            IgdVisitId: IgdVisitId,
            AirwaysScore: 0,
            BreathingScore: 0,
            BloodCirculationScore: 0,
            GcsEyeScore: 1,
            GcsMotorScore: 1,
            GcsVoiceScore: 1,
            IsManualOverrideBlack: true,
            OverrideReason: "   Pasien henti jantung pasca resusitasi 30 menit tidak ada respon   ",
            Notes: "Re-triase meninggal",
            UserId: DoctorUserId);

        var sut = CreateSut();

        // Act
        var response = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        response.Should().NotBeNull();
        response.TriageColor.Should().Be("BLACK");
        response.TriageLevel.Should().Be("ATS1");
        response.NoTriage.Should().Be(2);

        visit.HasTriage.Should().BeTrue();
        visit.TriageColor.Should().Be(TriageColorEnum.Black);
        visit.Triage.Color.Should().Be(TriageColorEnum.Black);
        visit.Triage.IsManualOverrideBlack.Should().BeTrue();
        visit.Triage.OverrideByUserId.Should().Be(DoctorUserId);
        visit.Triage.OverrideReason.Should().Be("Pasien henti jantung pasca resusitasi 30 menit tidak ada respon");
        visit.ListTriage.Should().HaveCount(2);

        _visitRepo.Verify(r => r.SaveChanges(It.Is<IgdVisitModel>(v =>
            v.TriageColor == TriageColorEnum.Black &&
            v.Triage.IsManualOverrideBlack == true &&
            v.Triage.OverrideByUserId == DoctorUserId &&
            v.Triage.OverrideReason == "Pasien henti jantung pasca resusitasi 30 menit tidak ada respon"
        )), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenNormalReTriageByNurse_SucceedsWithoutQueryingPpaRepo()
    {
        // Arrange
        var visit = CreateTestVisitWithInitialTriage();
        _visitRepo.Setup(r => r.LoadEntity(It.Is<IIgdVisitKey>(k => k.IgdVisitId == IgdVisitId)))
            .Returns(MayBe.From(visit));

        var cmd = new IgdVisitReAssessTriageCmd(
            IgdVisitId: IgdVisitId,
            AirwaysScore: 0,
            BreathingScore: 2,
            BloodCirculationScore: 1,
            GcsEyeScore: 4,
            GcsMotorScore: 6,
            GcsVoiceScore: 5,
            IsManualOverrideBlack: false,
            OverrideReason: "",
            Notes: "Kondisi pasien membaik",
            UserId: NurseUserId);

        var sut = CreateSut();

        // Act
        var response = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        response.Should().NotBeNull();
        response.TriageColor.Should().Be("YELLOW");
        response.TriageLevel.Should().Be("ATS2");
        response.NoTriage.Should().Be(2);

        visit.HasTriage.Should().BeTrue();
        visit.TriageColor.Should().Be(TriageColorEnum.Yellow);
        visit.Triage.IsManualOverrideBlack.Should().BeFalse();
        visit.Triage.OverrideByUserId.Should().Be("-");
        visit.Triage.OverrideReason.Should().Be("-");

        _ppaRepo.Verify(r => r.LoadEntity(It.IsAny<IPpaKey>()), Times.Never);
        _visitRepo.Verify(r => r.SaveChanges(It.IsAny<IgdVisitModel>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenVisitHasRegAndSmassEnabled_LinksGeneratedAssessmentToRegId()
    {
        // Arrange
        _options.EnableSmassIntegration = true;
        var visit = CreateTestVisitWithInitialTriage();
        var reg = (RegModel)RegModel.Key("REG-IGD-01");
        visit.AssignRegister(reg, new AuditInfoType("regUser", new DateTime(2026, 1, 1, 9, 0, 0)));

        _visitRepo.Setup(r => r.LoadEntity(It.Is<IIgdVisitKey>(k => k.IgdVisitId == IgdVisitId)))
            .Returns(MayBe.From(visit));
        _regRepo.Setup(r => r.LoadEntity(It.Is<IRegKey>(k => k.RegId == "REG-IGD-01")))
            .Returns(MayBe.From(reg));
        _smassTaskRepo.Setup(r => r.FindByBusinessKey(visit.IgdVisitId, It.IsAny<int>(), It.IsAny<SmassTaskTypeEnum>()))
            .Returns(MayBe<IgdVisitSmassTaskModel>.None);
        _smassGateway.Setup(g => g.GenerateIgdTriage(It.IsAny<SmassGenerateIgdTriageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SmassGatewayResult(true, "AS-NEW-02", null));
        _smassGateway.Setup(g => g.LinkIgdVisit(It.IsAny<SmassLinkIgdVisitRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SmassGatewayResult(true, null, null, new[] { "AS-NEW-02" }));

        var cmd = new IgdVisitReAssessTriageCmd(
            IgdVisitId: IgdVisitId,
            AirwaysScore: 0,
            BreathingScore: 2,
            BloodCirculationScore: 1,
            GcsEyeScore: 4,
            GcsMotorScore: 6,
            GcsVoiceScore: 5,
            IsManualOverrideBlack: false,
            OverrideReason: "",
            Notes: "Re-triase setelah registrasi",
            UserId: NurseUserId);

        var sut = CreateSut();

        // Act
        var response = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        response.SmassGenerationStatus.Should().Be("Generated");
        response.SmassAssessmentId.Should().Be("AS-NEW-02");
        _smassGateway.Verify(
            g => g.LinkIgdVisit(
                It.Is<SmassLinkIgdVisitRequest>(r => r.IgdVisitId == visit.IgdVisitId && r.RegId == "REG-IGD-01"),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_WithValidTtv_StoresVitalSignAndForwardsToSmassPayload()
    {
        // Arrange
        _options.EnableSmassIntegration = true;
        _options.SmassTriagePaperId = "PP-ICS-TRGE";
        _options.SmassLayananId = "LY-IGD";

        var visit = CreateTestVisitWithInitialTriage();
        _visitRepo.Setup(r => r.LoadEntity(It.Is<IIgdVisitKey>(k => k.IgdVisitId == IgdVisitId)))
            .Returns(MayBe.From(visit));
        _smassTaskRepo.Setup(r => r.FindByBusinessKey(visit.IgdVisitId, It.IsAny<int>(), It.IsAny<SmassTaskTypeEnum>()))
            .Returns(MayBe<IgdVisitSmassTaskModel>.None);

        SmassGenerateIgdTriageRequest? capturedPayload = null;
        _smassGateway.Setup(g => g.GenerateIgdTriage(It.IsAny<SmassGenerateIgdTriageRequest>(), It.IsAny<CancellationToken>()))
            .Callback<SmassGenerateIgdTriageRequest, CancellationToken>((req, _) => capturedPayload = req)
            .ReturnsAsync(new SmassGatewayResult(true, "AS-TTV-02", null));

        var cmd = new IgdVisitReAssessTriageCmd(
            IgdVisitId: IgdVisitId,
            AirwaysScore: 0,
            BreathingScore: 2,
            BloodCirculationScore: 1,
            GcsEyeScore: 4,
            GcsMotorScore: 6,
            GcsVoiceScore: 5,
            IsManualOverrideBlack: false,
            OverrideReason: "",
            Notes: "Re-triase dengan TTV parsial",
            UserId: NurseUserId,
            Sistole: 130,
            Diastole: 85,
            Spo2: 99,
            BodyTemp: 37.2m);

        var sut = CreateSut();

        // Act
        var response = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        response.NoTriage.Should().Be(2);
        visit.Triage.Sistole.Should().Be(130);
        visit.Triage.Diastole.Should().Be(85);
        visit.Triage.HeartRate.Should().BeNull();
        visit.Triage.RespiratoryRate.Should().BeNull();
        visit.Triage.Spo2.Should().Be(99);
        visit.Triage.BodyTemp.Should().Be(37.2m);

        capturedPayload.Should().NotBeNull();
        capturedPayload!.Sistole.Should().Be(130);
        capturedPayload.Diastole.Should().Be(85);
        capturedPayload.HeartRate.Should().BeNull();
        capturedPayload.RespiratoryRate.Should().BeNull();
        capturedPayload.Spo2.Should().Be(99);
        capturedPayload.BodyTemp.Should().Be(37.2m);
    }

    [Theory]
    [InlineData(301, null, null, null, null, null)]
    [InlineData(null, 251, null, null, null, null)]
    [InlineData(null, null, null, null, null, 24.9)]
    public async Task Handle_WithOutOfRangeTtv_ThrowsArgumentOutOfRangeException(
        int? sistole, int? diastole, int? heartRate, int? respiratoryRate, int? spo2, double? bodyTempDouble)
    {
        // Arrange
        decimal? bodyTemp = bodyTempDouble.HasValue ? (decimal)bodyTempDouble.Value : null;
        var cmd = new IgdVisitReAssessTriageCmd(
            IgdVisitId: IgdVisitId,
            AirwaysScore: 0,
            BreathingScore: 2,
            BloodCirculationScore: 1,
            GcsEyeScore: 4,
            GcsMotorScore: 6,
            GcsVoiceScore: 5,
            IsManualOverrideBlack: false,
            OverrideReason: "",
            Notes: "Invalid TTV",
            UserId: NurseUserId,
            Sistole: sistole,
            Diastole: diastole,
            HeartRate: heartRate,
            RespiratoryRate: respiratoryRate,
            Spo2: spo2,
            BodyTemp: bodyTemp);

        var sut = CreateSut();

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
        _visitRepo.Verify(r => r.SaveChanges(It.IsAny<IgdVisitModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenDiastoleGreaterOrEqualSistoleAndBothPositive_ThrowsArgumentException()
    {
        // Arrange
        var cmd = new IgdVisitReAssessTriageCmd(
            IgdVisitId: IgdVisitId,
            AirwaysScore: 0,
            BreathingScore: 2,
            BloodCirculationScore: 1,
            GcsEyeScore: 4,
            GcsMotorScore: 6,
            GcsVoiceScore: 5,
            IsManualOverrideBlack: false,
            OverrideReason: "",
            Notes: "Invalid BP",
            UserId: NurseUserId,
            Sistole: 100,
            Diastole: 110);

        var sut = CreateSut();

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*Diastole*Sistole*");
        _visitRepo.Verify(r => r.SaveChanges(It.IsAny<IgdVisitModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenSmassIntegrationEnabledAndEvaluateFails_FallsBackToLocalAtsEngine()
    {
        // Arrange
        _options.EnableSmassIntegration = true;
        var visit = CreateTestVisitWithInitialTriage();
        _visitRepo.Setup(r => r.LoadEntity(It.Is<IIgdVisitKey>(k => k.IgdVisitId == IgdVisitId)))
            .Returns(MayBe.From(visit));

        _smassGateway.Setup(g => g.EvaluateIgdTriage(It.IsAny<SmassEvaluateIgdTriageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SmassEvaluateIgdTriageResult(
                Success: false,
                TriageScore: 0,
                AtsLevel: null,
                TriageColor: null,
                AirwaysComponentScore: 0,
                BreathingComponentScore: 0,
                CirculationComponentScore: 0,
                GcsComponentScore: 0,
                ErrorMessage: "Timeout"));

        _smassTaskRepo.Setup(r => r.LoadEntity(It.IsAny<IIgdVisitSmassTaskKey>()))
            .Returns(MayBe<IgdVisitSmassTaskModel>.None);

        var cmd = new IgdVisitReAssessTriageCmd(
            IgdVisitId: IgdVisitId,
            AirwaysScore: 0,
            BreathingScore: 2,
            BloodCirculationScore: 1,
            GcsEyeScore: 4,
            GcsMotorScore: 6,
            GcsVoiceScore: 5,
            IsManualOverrideBlack: false,
            OverrideReason: "",
            Notes: "Re-triase fallback lokal",
            UserId: NurseUserId);

        var sut = CreateSut();

        // Act
        var response = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        response.NoTriage.Should().Be(2);
        response.TriageLevel.Should().Be("ATS2");
        response.TriageColor.Should().Be("YELLOW");
        _visitRepo.Verify(r => r.SaveChanges(It.IsAny<IgdVisitModel>()), Times.Once);
    }
}
