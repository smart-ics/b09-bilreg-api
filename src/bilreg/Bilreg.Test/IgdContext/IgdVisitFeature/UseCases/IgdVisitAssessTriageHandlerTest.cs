using Bilreg.Application.AdmisiContext.PpaFeature;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.IgdContext;
using Bilreg.Application.IgdContext.IgdVisitFeature;
using Bilreg.Application.IgdContext.IgdVisitFeature.TriageEngine;
using Bilreg.Application.IgdContext.IgdVisitFeature.UseCases;
using Bilreg.Application.IgdContext.IgdVisitSmassTaskFeature;
using Bilreg.Application.IgdContext.Integration;
using Bilreg.Domain.AdmisiContext.PpaFeature;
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

public class IgdVisitAssessTriageHandlerTest
{
    private readonly Mock<IIgdVisitRepo> _visitRepo = new();
    private readonly Mock<IPpaRepo> _ppaRepo = new();
    private readonly Mock<IIgdVisitSmassTaskRepo> _smassTaskRepo = new();
    private readonly Mock<ISmassAssessmentGateway> _smassGateway = new();
    private readonly Mock<IEmrLabelGateway> _emrLabelGateway = new();
    private readonly Mock<IRegRepo> _regRepo = new();
    private readonly ITglJamProvider _tglJamProvider = new TestTglJamProvider(new DateTime(2026, 1, 1, 9, 0, 0));
    private readonly ITriageMethodEngineResolver _engineResolver =
        new TriageMethodEngineResolver(new[] { new AtsTriageEngine() });

    private readonly IgdVisitOptions _options = new()
    {
        EnableSmassIntegration = false
    };

    private const string IgdVisitId = "IGV-2026-0001";
    private const string DoctorUserId = "DK01";
    private const string NurseUserId = "PR01";

    public IgdVisitAssessTriageHandlerTest()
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

    private IgdVisitAssessTriageHandler CreateSut()
    {
        var evaluationService = new TriageEvaluationService(
            _smassGateway.Object,
            _engineResolver,
            Options.Create(_options));

        return new IgdVisitAssessTriageHandler(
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

    private static IgdVisitModel CreateTestVisit(string igdVisitId = IgdVisitId)
    {
        var audit = new AuditInfoType("creator", new DateTime(2026, 1, 1, 8, 0, 0));
        var visitor = new VisitorType("Pasien Tes", "L", new DateOnly(1990, 1, 1), "0812000");
        return IgdVisitModel.Create(visitor, audit);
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

        var cmd = new IgdVisitAssessTriageCmd(
            IgdVisitId: IgdVisitId,
            AirwaysScore: 0,
            BreathingScore: 0,
            BloodCirculationScore: 0,
            GcsEyeScore: 1,
            GcsMotorScore: 1,
            GcsVoiceScore: 1,
            IsManualOverrideBlack: true,
            OverrideReason: "Pasien DOA tiba di IGD henti sirkulasi",
            Notes: "Triase DOA",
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

        var cmd = new IgdVisitAssessTriageCmd(
            IgdVisitId: IgdVisitId,
            AirwaysScore: 0,
            BreathingScore: 0,
            BloodCirculationScore: 0,
            GcsEyeScore: 1,
            GcsMotorScore: 1,
            GcsVoiceScore: 1,
            IsManualOverrideBlack: true,
            OverrideReason: "Pasien henti napas",
            Notes: "DOA",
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
        var cmd = new IgdVisitAssessTriageCmd(
            IgdVisitId: IgdVisitId,
            AirwaysScore: 0,
            BreathingScore: 0,
            BloodCirculationScore: 0,
            GcsEyeScore: 1,
            GcsMotorScore: 1,
            GcsVoiceScore: 1,
            IsManualOverrideBlack: true,
            OverrideReason: badReason!,
            Notes: "Override test",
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
        var visit = CreateTestVisit();

        _ppaRepo.Setup(r => r.LoadEntity(It.Is<IPpaKey>(k => k.PpaId == DoctorUserId)))
            .Returns(MayBe.From(doctor));
        _visitRepo.Setup(r => r.LoadEntity(It.Is<IIgdVisitKey>(k => k.IgdVisitId == IgdVisitId)))
            .Returns(MayBe.From(visit));

        var cmd = new IgdVisitAssessTriageCmd(
            IgdVisitId: IgdVisitId,
            AirwaysScore: 0,
            BreathingScore: 0,
            BloodCirculationScore: 0,
            GcsEyeScore: 1,
            GcsMotorScore: 1,
            GcsVoiceScore: 1,
            IsManualOverrideBlack: true,
            OverrideReason: "   Pasien DOA di TKP lebam mayat positif   ",
            Notes: "Kasus DOA",
            UserId: DoctorUserId);

        var sut = CreateSut();

        // Act
        var response = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        response.Should().NotBeNull();
        response.TriageColor.Should().Be("BLACK");
        response.TriageLevel.Should().Be("ATS1");

        visit.HasTriage.Should().BeTrue();
        visit.TriageColor.Should().Be(TriageColorEnum.Black);
        visit.Triage.Color.Should().Be(TriageColorEnum.Black);
        visit.Triage.IsManualOverrideBlack.Should().BeTrue();
        visit.Triage.OverrideByUserId.Should().Be(DoctorUserId);
        visit.Triage.OverrideReason.Should().Be("Pasien DOA di TKP lebam mayat positif");

        _visitRepo.Verify(r => r.SaveChanges(It.Is<IgdVisitModel>(v =>
            v.TriageColor == TriageColorEnum.Black &&
            v.Triage.IsManualOverrideBlack == true &&
            v.Triage.OverrideByUserId == DoctorUserId &&
            v.Triage.OverrideReason == "Pasien DOA di TKP lebam mayat positif"
        )), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenNormalTriageByNurse_SucceedsWithoutQueryingPpaRepo()
    {
        // Arrange
        var visit = CreateTestVisit();
        _visitRepo.Setup(r => r.LoadEntity(It.Is<IIgdVisitKey>(k => k.IgdVisitId == IgdVisitId)))
            .Returns(MayBe.From(visit));

        var cmd = new IgdVisitAssessTriageCmd(
            IgdVisitId: IgdVisitId,
            AirwaysScore: 0,
            BreathingScore: 3,
            BloodCirculationScore: 2,
            GcsEyeScore: 4,
            GcsMotorScore: 6,
            GcsVoiceScore: 5,
            IsManualOverrideBlack: false,
            OverrideReason: "",
            Notes: "Triase normal oleh perawat",
            UserId: NurseUserId);

        var sut = CreateSut();

        // Act
        var response = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        response.Should().NotBeNull();
        response.TriageColor.Should().Be("RED");
        response.TriageLevel.Should().Be("ATS1");

        visit.HasTriage.Should().BeTrue();
        visit.TriageColor.Should().Be(TriageColorEnum.Red);
        visit.Triage.IsManualOverrideBlack.Should().BeFalse();
        visit.Triage.OverrideByUserId.Should().Be("-");
        visit.Triage.OverrideReason.Should().Be("-");

        _ppaRepo.Verify(r => r.LoadEntity(It.IsAny<IPpaKey>()), Times.Never);
        _visitRepo.Verify(r => r.SaveChanges(It.IsAny<IgdVisitModel>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WithValidTtv_StoresVitalSignAndForwardsToSmassPayload()
    {
        // Arrange
        _options.EnableSmassIntegration = true;
        _options.SmassTriagePaperId = "PP-ICS-TRGE";
        _options.SmassLayananId = "LY-IGD";

        var visit = CreateTestVisit();
        _visitRepo.Setup(r => r.LoadEntity(It.Is<IIgdVisitKey>(k => k.IgdVisitId == IgdVisitId)))
            .Returns(MayBe.From(visit));
        _smassTaskRepo.Setup(r => r.FindByBusinessKey(visit.IgdVisitId, It.IsAny<int>(), It.IsAny<SmassTaskTypeEnum>()))
            .Returns(MayBe<Domain.IgdContext.IgdVisitSmassTaskFeature.IgdVisitSmassTaskModel>.None);

        SmassGenerateIgdTriageRequest? capturedPayload = null;
        _smassGateway.Setup(g => g.GenerateIgdTriage(It.IsAny<SmassGenerateIgdTriageRequest>(), It.IsAny<CancellationToken>()))
            .Callback<SmassGenerateIgdTriageRequest, CancellationToken>((req, _) => capturedPayload = req)
            .ReturnsAsync(new SmassGatewayResult(true, "AS-TTV-01", null));

        var cmd = new IgdVisitAssessTriageCmd(
            IgdVisitId: IgdVisitId,
            AirwaysScore: 0,
            BreathingScore: 3,
            BloodCirculationScore: 2,
            GcsEyeScore: 4,
            GcsMotorScore: 6,
            GcsVoiceScore: 5,
            IsManualOverrideBlack: false,
            OverrideReason: "",
            Notes: "Triase dengan TTV",
            UserId: NurseUserId,
            Sistole: 120,
            Diastole: 80,
            HeartRate: 88,
            RespiratoryRate: 20,
            Spo2: 98,
            BodyTemp: 36.7m);

        var sut = CreateSut();

        // Act
        var response = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        response.TriageLevel.Should().Be("ATS1");
        response.TriageColor.Should().Be("RED");
        visit.Triage.Sistole.Should().Be(120);
        visit.Triage.Diastole.Should().Be(80);
        visit.Triage.HeartRate.Should().Be(88);
        visit.Triage.RespiratoryRate.Should().Be(20);
        visit.Triage.Spo2.Should().Be(98);
        visit.Triage.BodyTemp.Should().Be(36.7m);

        capturedPayload.Should().NotBeNull();
        capturedPayload!.Sistole.Should().Be(120);
        capturedPayload.Diastole.Should().Be(80);
        capturedPayload.HeartRate.Should().Be(88);
        capturedPayload.RespiratoryRate.Should().Be(20);
        capturedPayload.Spo2.Should().Be(98);
        capturedPayload.BodyTemp.Should().Be(36.7m);
    }

    [Fact]
    public async Task Handle_WithZeroTtvValues_Succeeds()
    {
        // Arrange
        var visit = CreateTestVisit();
        _visitRepo.Setup(r => r.LoadEntity(It.Is<IIgdVisitKey>(k => k.IgdVisitId == IgdVisitId)))
            .Returns(MayBe.From(visit));

        var cmd = new IgdVisitAssessTriageCmd(
            IgdVisitId: IgdVisitId,
            AirwaysScore: 0,
            BreathingScore: 0,
            BloodCirculationScore: 0,
            GcsEyeScore: 1,
            GcsMotorScore: 1,
            GcsVoiceScore: 1,
            IsManualOverrideBlack: false,
            OverrideReason: "",
            Notes: "Henti jantung / apnea",
            UserId: NurseUserId,
            Sistole: 0,
            Diastole: 0,
            HeartRate: 0,
            RespiratoryRate: 0,
            Spo2: 0,
            BodyTemp: 25.0m);

        var sut = CreateSut();

        // Act
        var response = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        response.Should().NotBeNull();
        visit.Triage.Sistole.Should().Be(0);
        visit.Triage.Diastole.Should().Be(0);
        visit.Triage.HeartRate.Should().Be(0);
        visit.Triage.RespiratoryRate.Should().Be(0);
        visit.Triage.Spo2.Should().Be(0);
        visit.Triage.BodyTemp.Should().Be(25.0m);
        _visitRepo.Verify(r => r.SaveChanges(It.IsAny<IgdVisitModel>()), Times.Once);
    }

    [Theory]
    [InlineData(-1, null, null, null, null, null)]
    [InlineData(301, null, null, null, null, null)]
    [InlineData(null, -1, null, null, null, null)]
    [InlineData(null, 251, null, null, null, null)]
    [InlineData(null, null, -1, null, null, null)]
    [InlineData(null, null, 301, null, null, null)]
    [InlineData(null, null, null, -1, null, null)]
    [InlineData(null, null, null, 101, null, null)]
    [InlineData(null, null, null, null, -1, null)]
    [InlineData(null, null, null, null, 101, null)]
    [InlineData(null, null, null, null, null, 24.9)]
    [InlineData(null, null, null, null, null, 45.1)]
    public async Task Handle_WithOutOfRangeTtv_ThrowsArgumentOutOfRangeException(
        int? sistole, int? diastole, int? heartRate, int? respiratoryRate, int? spo2, double? bodyTempDouble)
    {
        // Arrange
        decimal? bodyTemp = bodyTempDouble.HasValue ? (decimal)bodyTempDouble.Value : null;
        var cmd = new IgdVisitAssessTriageCmd(
            IgdVisitId: IgdVisitId,
            AirwaysScore: 0,
            BreathingScore: 3,
            BloodCirculationScore: 2,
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

    [Theory]
    [InlineData(120, 120)]
    [InlineData(110, 120)]
    public async Task Handle_WhenDiastoleGreaterOrEqualSistoleAndBothPositive_ThrowsArgumentException(int sistole, int diastole)
    {
        // Arrange
        var cmd = new IgdVisitAssessTriageCmd(
            IgdVisitId: IgdVisitId,
            AirwaysScore: 0,
            BreathingScore: 3,
            BloodCirculationScore: 2,
            GcsEyeScore: 4,
            GcsMotorScore: 6,
            GcsVoiceScore: 5,
            IsManualOverrideBlack: false,
            OverrideReason: "",
            Notes: "Invalid BP",
            UserId: NurseUserId,
            Sistole: sistole,
            Diastole: diastole);

        var sut = CreateSut();

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*Diastole*Sistole*");
        _visitRepo.Verify(r => r.SaveChanges(It.IsAny<IgdVisitModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenSmassIntegrationEnabledAndEvaluateSucceeds_UsesSmassResult()
    {
        // Arrange
        _options.EnableSmassIntegration = true;
        var visit = CreateTestVisit();
        _visitRepo.Setup(r => r.LoadEntity(It.Is<IIgdVisitKey>(k => k.IgdVisitId == IgdVisitId)))
            .Returns(MayBe.From(visit));

        _smassGateway.Setup(g => g.EvaluateIgdTriage(It.IsAny<SmassEvaluateIgdTriageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SmassEvaluateIgdTriageResult(
                Success: true,
                TriageScore: 3,
                AtsLevel: "ATS2",
                TriageColor: "YELLOW",
                AirwaysComponentScore: 1,
                BreathingComponentScore: 3,
                CirculationComponentScore: 2,
                GcsComponentScore: 1,
                ErrorMessage: null));

        _smassTaskRepo.Setup(r => r.LoadEntity(It.IsAny<IIgdVisitSmassTaskKey>()))
            .Returns(MayBe<IgdVisitSmassTaskModel>.None);
        _regRepo.Setup(r => r.LoadEntity(It.IsAny<Bilreg.Domain.AdmisiContext.RegFeature.IRegKey>()))
            .Returns(MayBe<Bilreg.Domain.AdmisiContext.RegFeature.RegModel>.None);

        var cmd = new IgdVisitAssessTriageCmd(
            IgdVisitId: IgdVisitId,
            AirwaysScore: 0,
            BreathingScore: 2,
            BloodCirculationScore: 1,
            GcsEyeScore: 4,
            GcsMotorScore: 6,
            GcsVoiceScore: 5,
            IsManualOverrideBlack: false,
            OverrideReason: "",
            Notes: "Evaluasi via SMASS",
            UserId: NurseUserId);

        var sut = CreateSut();

        // Act
        var response = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        response.TriageLevel.Should().Be("ATS2");
        response.TriageColor.Should().Be("YELLOW");
        _smassGateway.Verify(g => g.EvaluateIgdTriage(It.IsAny<SmassEvaluateIgdTriageRequest>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenSmassEnabledAndManualOverrideBlackByDoctor_PreservesBlackColor()
    {
        // Arrange
        _options.EnableSmassIntegration = true;
        var doctor = CreateDoctorPpa();
        _ppaRepo.Setup(r => r.LoadEntity(It.Is<IPpaKey>(k => k.PpaId == DoctorUserId)))
            .Returns(MayBe.From(doctor));

        var visit = CreateTestVisit();
        _visitRepo.Setup(r => r.LoadEntity(It.Is<IIgdVisitKey>(k => k.IgdVisitId == IgdVisitId)))
            .Returns(MayBe.From(visit));

        _smassGateway.Setup(g => g.EvaluateIgdTriage(It.IsAny<SmassEvaluateIgdTriageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SmassEvaluateIgdTriageResult(
                Success: true,
                TriageScore: 4,
                AtsLevel: "ATS1",
                TriageColor: "RED",
                AirwaysComponentScore: 4,
                BreathingComponentScore: 4,
                CirculationComponentScore: 4,
                GcsComponentScore: 4,
                ErrorMessage: null));

        _smassTaskRepo.Setup(r => r.LoadEntity(It.IsAny<IIgdVisitSmassTaskKey>()))
            .Returns(MayBe<IgdVisitSmassTaskModel>.None);

        var cmd = new IgdVisitAssessTriageCmd(
            IgdVisitId: IgdVisitId,
            AirwaysScore: 2,
            BreathingScore: 4,
            BloodCirculationScore: 4,
            GcsEyeScore: 1,
            GcsMotorScore: 1,
            GcsVoiceScore: 1,
            IsManualOverrideBlack: true,
            OverrideReason: "Pasien DOA oleh dokter",
            Notes: "DOA",
            UserId: DoctorUserId);

        var sut = CreateSut();

        // Act
        var response = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        response.TriageColor.Should().Be("BLACK");
        visit.Triage.IsManualOverrideBlack.Should().BeTrue();
        visit.Triage.Color.Should().Be(TriageColorEnum.Black);
    }
}
