using Bilreg.Application.AdmisiContext.PpaFeature;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature.UseCases;

public class OkPreOpClearanceEmrSignOffHandlerTest
{
    private static readonly DateTime OverriddenAt = new(2026, 11, 25, 9, 0, 0);
    private static readonly DateTime SignOffAt = new(2026, 11, 25, 11, 15, 0);

    private readonly Mock<IPreOpClearanceRepo> _clearanceRepoMock = new();
    private readonly Mock<IPpaRepo> _ppaRepoMock = new();
    private readonly Mock<ITglJamProvider> _tglJamProviderMock = new();

    private OkPreOpClearanceEmrSignOffHandler CreateSut()
    {
        _tglJamProviderMock.Setup(x => x.Now).Returns(SignOffAt);
        return new OkPreOpClearanceEmrSignOffHandler(
            _clearanceRepoMock.Object,
            _ppaRepoMock.Object,
            _tglJamProviderMock.Object);
    }

    private static PpaType CreatePpa(string ppaId, ProfesiType profesi)
    {
        var satTugas = new SatTugasType("ST-1", profesi.ProfesiName, profesi);
        return new PpaType(
            ppaId,
            $"PPA {ppaId}",
            ppaId,
            SmfType.Default,
            GroupSpesialisType.Default,
            [],
            [new PpaSatTugasType(satTugas, true)],
            []);
    }

    private static PreOpClearanceModel CreateOverriddenClearance(
        string clearanceId = "CLR-001",
        string scheduleOpId = "SCH-001",
        string orderOpId = "ORD-001",
        string dokterOverrideId = "DOC-01",
        PreOpOverrideEmrSignOffStatusEnum signOffStatus = PreOpOverrideEmrSignOffStatusEnum.PendingEmrSignOff)
    {
        return new PreOpClearanceModel(
            clearanceId,
            scheduleOpId,
            orderOpId,
            "REG-001",
            1,
            PreOpClearanceStatusEnum.EmergencyOverridden,
            [],
            "PRW-01",
            dokterOverrideId,
            OverriddenAt,
            dokterOverrideId,
            "PRW-01",
            "Pasien syok hemoragik butuh laparotomi segera",
            signOffStatus,
            signOffStatus == PreOpOverrideEmrSignOffStatusEnum.VerifiedByDoctor
                ? "Sudah diverifikasi klinis sebelumnya"
                : "",
            signOffStatus == PreOpOverrideEmrSignOffStatusEnum.VerifiedByDoctor
                ? OverriddenAt.AddMinutes(30)
                : new DateTime(3000, 1, 1),
            "",
            AuditTrailType.Create("PRW-01", OverriddenAt));
    }

    private static PreOpClearanceModel CreateNonOverrideClearance(
        PreOpClearanceStatusEnum status,
        string clearanceId = "CLR-002")
    {
        return new PreOpClearanceModel(
            clearanceId,
            "SCH-001",
            "ORD-001",
            "REG-001",
            1,
            status,
            [],
            "PRW-01",
            "DOC-01",
            status == PreOpClearanceStatusEnum.PendingClearance ? new DateTime(3000, 1, 1) : OverriddenAt,
            "",
            "",
            "",
            PreOpOverrideEmrSignOffStatusEnum.NotApplicable,
            "",
            new DateTime(3000, 1, 1),
            status == PreOpClearanceStatusEnum.NotCleared ? "Puasa belum cukup" : "",
            AuditTrailType.Create("PRW-01", OverriddenAt));
    }

    [Fact]
    public async Task Handle_WhenValidByClearanceIdAndOriginalDokter_ShouldVerifyAndPersist()
    {
        // Arrange
        var clearance = CreateOverriddenClearance();
        _ppaRepoMock.Setup(x => x.LoadEntity(It.Is<IPpaKey>(k => k.PpaId == "DOC-01")))
            .Returns(MayBe.From(CreatePpa("DOC-01", ProfesiType.Dokter)));
        _clearanceRepoMock.Setup(x => x.LoadEntity("CLR-001"))
            .Returns(MayBe.From(clearance));

        var sut = CreateSut();
        var cmd = new OkPreOpClearanceEmrSignOffCommand(
            ClearanceId: "CLR-001",
            OrderOpId: null,
            DokterId: "DOC-01",
            EmrClinicalReason: "Instruksi lisan CITO dikonfirmasi pasca stabilisasi hemodinamik.");

        // Act
        var result = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.ClearanceId.Should().Be("CLR-001");
        result.ScheduleOpId.Should().Be("SCH-001");
        result.OrderOpId.Should().Be("ORD-001");
        result.RegId.Should().Be("REG-001");
        result.NoUrut.Should().Be(1);
        result.ClearanceStatus.Should().Be("EMERGENCY_OVERRIDDEN");
        result.DokterOverrideId.Should().Be("DOC-01");
        result.OverrideRecordedByUserId.Should().Be("PRW-01");
        result.AlasanOverride.Should().Be("Pasien syok hemoragik butuh laparotomi segera");
        result.StatusSignOffOverrideEmr.Should().Be("VERIFIED_BY_DOCTOR");
        result.EmrClinicalReason.Should().Be("Instruksi lisan CITO dikonfirmasi pasca stabilisasi hemodinamik.");
        result.EmrSignOffAt.Should().Be(SignOffAt);

        _clearanceRepoMock.Verify(x => x.SaveChanges(It.Is<PreOpClearanceModel>(m =>
            m.ClearanceId == "CLR-001" &&
            m.StatusSignOffOverrideEmr == PreOpOverrideEmrSignOffStatusEnum.VerifiedByDoctor &&
            m.EmrSignOffAt == SignOffAt)), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenFallbackByOrderOpIdAndOtherAuthorizedDokter_ShouldVerifyAndPersist()
    {
        // Arrange
        var clearance = CreateOverriddenClearance(dokterOverrideId: "DOC-01");
        _ppaRepoMock.Setup(x => x.LoadEntity(It.Is<IPpaKey>(k => k.PpaId == "DOC-JAGA")))
            .Returns(MayBe.From(CreatePpa("DOC-JAGA", ProfesiType.Dokter)));
        _clearanceRepoMock.Setup(x => x.GetLatestByOrderOpId("ORD-001"))
            .Returns(MayBe.From(clearance));

        var sut = CreateSut();
        var cmd = new OkPreOpClearanceEmrSignOffCommand(
            ClearanceId: null,
            OrderOpId: "ORD-001",
            DokterId: "DOC-JAGA",
            EmrClinicalReason: "Diverifikasi dokter jaga bedah berwenang di EMR.");

        // Act
        var result = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.StatusSignOffOverrideEmr.Should().Be("VERIFIED_BY_DOCTOR");
        result.EmrClinicalReason.Should().Be("Diverifikasi dokter jaga bedah berwenang di EMR.");
        _clearanceRepoMock.Verify(x => x.GetLatestByOrderOpId("ORD-001"), Times.Once);
        _clearanceRepoMock.Verify(x => x.SaveChanges(clearance), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenExecutedDuringOrAfterOperation_ShouldStillSucceedWithoutOpCaseBlocking()
    {
        // Arrange: Handler tidak menginjeksi IOpCaseRepo / tidak memblokir state OpStarted, RecoveryStarted, atau Discharged (EX-06)
        var clearance = CreateOverriddenClearance();
        _ppaRepoMock.Setup(x => x.LoadEntity(It.Is<IPpaKey>(k => k.PpaId == "DOC-01")))
            .Returns(MayBe.From(CreatePpa("DOC-01", ProfesiType.Dokter)));
        _clearanceRepoMock.Setup(x => x.LoadEntity("CLR-001"))
            .Returns(MayBe.From(clearance));

        var sut = CreateSut();
        var cmd = new OkPreOpClearanceEmrSignOffCommand(
            ClearanceId: "CLR-001",
            OrderOpId: "ORD-001",
            DokterId: "DOC-01",
            EmrClinicalReason: "Sign-off dilakukan setelah pasien selesai operasi dan discharge.");

        // Act
        var result = await sut.Handle(cmd, CancellationToken.None);

        // Assert
        result.StatusSignOffOverrideEmr.Should().Be("VERIFIED_BY_DOCTOR");
        _clearanceRepoMock.Verify(x => x.SaveChanges(clearance), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenClearanceIdAndOrderOpIdBothEmpty_ShouldThrowArgumentException()
    {
        // Arrange
        var sut = CreateSut();
        var cmd = new OkPreOpClearanceEmrSignOffCommand(
            ClearanceId: "   ",
            OrderOpId: "",
            DokterId: "DOC-01",
            EmrClinicalReason: "Alasan klinis yang cukup panjang.");

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>();
        _clearanceRepoMock.Verify(x => x.SaveChanges(It.IsAny<PreOpClearanceModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenOrderOpIdDoesNotMatchClearance_ShouldThrowArgumentException()
    {
        // Arrange
        var clearance = CreateOverriddenClearance(orderOpId: "ORD-001");
        _ppaRepoMock.Setup(x => x.LoadEntity(It.Is<IPpaKey>(k => k.PpaId == "DOC-01")))
            .Returns(MayBe.From(CreatePpa("DOC-01", ProfesiType.Dokter)));
        _clearanceRepoMock.Setup(x => x.LoadEntity("CLR-001"))
            .Returns(MayBe.From(clearance));

        var sut = CreateSut();
        var cmd = new OkPreOpClearanceEmrSignOffCommand(
            ClearanceId: "CLR-001",
            OrderOpId: "ORD-999",
            DokterId: "DOC-01",
            EmrClinicalReason: "Alasan klinis yang cukup panjang.");

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>();
        _clearanceRepoMock.Verify(x => x.SaveChanges(It.IsAny<PreOpClearanceModel>()), Times.Never);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Pendek")]
    public async Task Handle_WhenEmrClinicalReasonTooShort_ShouldThrowArgumentException(string reason)
    {
        // Arrange
        var clearance = CreateOverriddenClearance();
        _ppaRepoMock.Setup(x => x.LoadEntity(It.Is<IPpaKey>(k => k.PpaId == "DOC-01")))
            .Returns(MayBe.From(CreatePpa("DOC-01", ProfesiType.Dokter)));
        _clearanceRepoMock.Setup(x => x.LoadEntity("CLR-001"))
            .Returns(MayBe.From(clearance));

        var sut = CreateSut();
        var cmd = new OkPreOpClearanceEmrSignOffCommand(
            ClearanceId: "CLR-001",
            DokterId: "DOC-01",
            EmrClinicalReason: reason);

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>();
        _clearanceRepoMock.Verify(x => x.SaveChanges(It.IsAny<PreOpClearanceModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenClearanceNotFoundByClearanceId_ShouldThrowKeyNotFoundException()
    {
        // Arrange
        _ppaRepoMock.Setup(x => x.LoadEntity(It.Is<IPpaKey>(k => k.PpaId == "DOC-01")))
            .Returns(MayBe.From(CreatePpa("DOC-01", ProfesiType.Dokter)));
        _clearanceRepoMock.Setup(x => x.LoadEntity("CLR-404"))
            .Returns(MayBe<PreOpClearanceModel>.None);

        var sut = CreateSut();
        var cmd = new OkPreOpClearanceEmrSignOffCommand(
            ClearanceId: "CLR-404",
            DokterId: "DOC-01",
            EmrClinicalReason: "Alasan klinis yang cukup panjang.");

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>();
        _clearanceRepoMock.Verify(x => x.SaveChanges(It.IsAny<PreOpClearanceModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenClearanceNotFoundByOrderOpId_ShouldThrowKeyNotFoundException()
    {
        // Arrange
        _ppaRepoMock.Setup(x => x.LoadEntity(It.Is<IPpaKey>(k => k.PpaId == "DOC-01")))
            .Returns(MayBe.From(CreatePpa("DOC-01", ProfesiType.Dokter)));
        _clearanceRepoMock.Setup(x => x.GetLatestByOrderOpId("ORD-404"))
            .Returns(MayBe<PreOpClearanceModel>.None);

        var sut = CreateSut();
        var cmd = new OkPreOpClearanceEmrSignOffCommand(
            OrderOpId: "ORD-404",
            DokterId: "DOC-01",
            EmrClinicalReason: "Alasan klinis yang cukup panjang.");

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>();
        _clearanceRepoMock.Verify(x => x.SaveChanges(It.IsAny<PreOpClearanceModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenDokterIdEmpty_ShouldThrowUnauthorizedAccessException()
    {
        // Arrange
        var sut = CreateSut();
        var cmd = new OkPreOpClearanceEmrSignOffCommand(
            ClearanceId: "CLR-001",
            DokterId: "  ",
            EmrClinicalReason: "Alasan klinis yang cukup panjang.");

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
        _clearanceRepoMock.Verify(x => x.SaveChanges(It.IsAny<PreOpClearanceModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenDokterNotRegisteredInOrgPpa_ShouldThrowUnauthorizedAccessException()
    {
        // Arrange
        _ppaRepoMock.Setup(x => x.LoadEntity(It.Is<IPpaKey>(k => k.PpaId == "DOC-UNKNOWN")))
            .Returns(MayBe<PpaType>.None);

        var sut = CreateSut();
        var cmd = new OkPreOpClearanceEmrSignOffCommand(
            ClearanceId: "CLR-001",
            DokterId: "DOC-UNKNOWN",
            EmrClinicalReason: "Alasan klinis yang cukup panjang.");

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
        _clearanceRepoMock.Verify(x => x.SaveChanges(It.IsAny<PreOpClearanceModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenPpaIsNotDokter_ShouldThrowUnauthorizedAccessException()
    {
        // Arrange
        _ppaRepoMock.Setup(x => x.LoadEntity(It.Is<IPpaKey>(k => k.PpaId == "PRW-01")))
            .Returns(MayBe.From(CreatePpa("PRW-01", ProfesiType.Perawat)));

        var sut = CreateSut();
        var cmd = new OkPreOpClearanceEmrSignOffCommand(
            ClearanceId: "CLR-001",
            DokterId: "PRW-01",
            EmrClinicalReason: "Alasan klinis yang cukup panjang.");

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
        _clearanceRepoMock.Verify(x => x.SaveChanges(It.IsAny<PreOpClearanceModel>()), Times.Never);
    }

    [Theory]
    [InlineData(PreOpClearanceStatusEnum.Cleared)]
    [InlineData(PreOpClearanceStatusEnum.PendingClearance)]
    [InlineData(PreOpClearanceStatusEnum.NotCleared)]
    public async Task Handle_WhenClearanceStatusIsNotEmergencyOverridden_ShouldThrowInvalidOperationException(
        PreOpClearanceStatusEnum status)
    {
        // Arrange
        var clearance = CreateNonOverrideClearance(status);
        _ppaRepoMock.Setup(x => x.LoadEntity(It.Is<IPpaKey>(k => k.PpaId == "DOC-01")))
            .Returns(MayBe.From(CreatePpa("DOC-01", ProfesiType.Dokter)));
        _clearanceRepoMock.Setup(x => x.LoadEntity("CLR-002"))
            .Returns(MayBe.From(clearance));

        var sut = CreateSut();
        var cmd = new OkPreOpClearanceEmrSignOffCommand(
            ClearanceId: "CLR-002",
            DokterId: "DOC-01",
            EmrClinicalReason: "Alasan klinis yang cukup panjang.");

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
        _clearanceRepoMock.Verify(x => x.SaveChanges(It.IsAny<PreOpClearanceModel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenAlreadyVerifiedByDoctor_ShouldThrowInvalidOperationException()
    {
        // Arrange
        var clearance = CreateOverriddenClearance(
            signOffStatus: PreOpOverrideEmrSignOffStatusEnum.VerifiedByDoctor);
        _ppaRepoMock.Setup(x => x.LoadEntity(It.Is<IPpaKey>(k => k.PpaId == "DOC-01")))
            .Returns(MayBe.From(CreatePpa("DOC-01", ProfesiType.Dokter)));
        _clearanceRepoMock.Setup(x => x.LoadEntity("CLR-001"))
            .Returns(MayBe.From(clearance));

        var sut = CreateSut();
        var cmd = new OkPreOpClearanceEmrSignOffCommand(
            ClearanceId: "CLR-001",
            DokterId: "DOC-01",
            EmrClinicalReason: "Mencoba sign-off ulang pada record yang sudah terverifikasi.");

        // Act
        var act = () => sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
        _clearanceRepoMock.Verify(x => x.SaveChanges(It.IsAny<PreOpClearanceModel>()), Times.Never);
    }
}
