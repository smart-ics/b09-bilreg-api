using Bilreg.Application.PaymentContext.KasirFeature;
using Bilreg.Domain.PaymentContext.KasirFeature;
using Bilreg.Domain.Shared;
using FluentAssertions;
using Moq;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.PaymentContext.KasirFeature.UseCases;

public class ReopenKasirShiftCommandTest
{
    private readonly Mock<IKasirShiftRepo> _kasirShiftRepoMock;
    private readonly Mock<IKasirSupervisorAuthDal> _supervisorAuthDalMock;
    private readonly Mock<ITglJamProvider> _tglJamProviderMock;
    private readonly ReopenKasirShiftHandler _sut;
    private readonly ReopenKasirShiftValidator _validator;

    private static readonly DateTime OpenTime = new(2026, 11, 7, 7, 0, 0);
    private static readonly DateTime CloseTime = new(2026, 11, 7, 14, 0, 0);
    private static readonly DateTime VoidTime = new(2026, 11, 7, 15, 30, 0);

    public ReopenKasirShiftCommandTest()
    {
        _kasirShiftRepoMock = new Mock<IKasirShiftRepo>();
        _supervisorAuthDalMock = new Mock<IKasirSupervisorAuthDal>();
        _tglJamProviderMock = new Mock<ITglJamProvider>();
        _tglJamProviderMock.Setup(x => x.Now).Returns(VoidTime);

        _sut = new ReopenKasirShiftHandler(
            _kasirShiftRepoMock.Object,
            _supervisorAuthDalMock.Object,
            _tglJamProviderMock.Object);
        _validator = new ReopenKasirShiftValidator();
    }

    private static KasirShiftModel CreateClosedShift(string kasirId = "KASIR-01")
    {
        var shift = KasirShiftModel.OpenShift("1", kasirId, "Loket 01", 500_000m, OpenTime);
        shift.CloseShift(500_000m, 0m, 0m, CloseTime);
        return shift;
    }

    [Fact]
    public async Task GivenValidClosedShiftAndSupervisor_WhenHandle_ThenReopensShiftSavesAndReturnsAuditResponse()
    {
        // Arrange
        var shift = CreateClosedShift();
        var originalLapKas = shift.NoLapKas;

        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);
        _supervisorAuthDalMock.Setup(x => x.ValidateSupervisor("SPV-01", "spvpass")).Returns(true);
        _kasirShiftRepoMock.Setup(x => x.GetActiveShift(shift.KasirId)).Returns((KasirShiftModel?)null);

        var cmd = new ReopenKasirShiftCommand(shift.ShiftId, "SPV-01", "spvpass", "Salah hitung uang tunai");

        // Act
        var response = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        response.Should().NotBeNull();
        response.ShiftId.Should().Be(shift.ShiftId);
        response.KasirId.Should().Be(shift.KasirId);
        response.StatusShift.Should().Be(KasirConst.StatusShiftBuka);
        response.LastVoidedLapKas.Should().Be(originalLapKas);
        response.TglVoid.Should().Be("2026-11-07");
        response.JamVoid.Should().Be("15:30:00");
        response.PetugasVoid.Should().Be("SPV-01");
        response.AlasanVoid.Should().Be("Salah hitung uang tunai");

        _kasirShiftRepoMock.Verify(x => x.Save(It.Is<KasirShiftModel>(s =>
            s.ShiftId == shift.ShiftId
            && s.IsOpen
            && s.NoLapKas == string.Empty
            && s.LastVoidedLapKas == originalLapKas
            && s.PetugasVoid == "SPV-01"
            && s.AlasanVoid == "Salah hitung uang tunai")), Times.Once);
    }

    [Fact]
    public async Task GivenInvalidSupervisorCredentials_WhenHandle_ThenThrowsBusinessValidationException()
    {
        // Arrange
        var shift = CreateClosedShift();
        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);
        _supervisorAuthDalMock.Setup(x => x.ValidateSupervisor("SPV-01", "wrongpass")).Returns(false);

        var cmd = new ReopenKasirShiftCommand(shift.ShiftId, "SPV-01", "wrongpass", "Koreksi kas");

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<BusinessValidationException>()
            .WithMessage("*Kredensial supervisor tidak valid*");
        _kasirShiftRepoMock.Verify(x => x.Save(It.IsAny<KasirShiftModel>()), Times.Never);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GivenEmptyAlasanVoid_WhenHandle_ThenThrowsArgumentException(string alasanVoid)
    {
        // Arrange
        var cmd = new ReopenKasirShiftCommand("SH00000001", "SPV-01", "spvpass", alasanVoid);

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>();
        _kasirShiftRepoMock.Verify(x => x.Save(It.IsAny<KasirShiftModel>()), Times.Never);
    }

    [Fact]
    public async Task GivenKasirHasAnotherOpenShift_WhenHandle_ThenThrowsBusinessValidationException()
    {
        // Arrange
        var closedShift = CreateClosedShift("KASIR-01");
        var otherOpenShift = KasirShiftModel.OpenShift("2", "KASIR-01", "Loket 02", 100_000m, CloseTime.AddMinutes(10));

        _kasirShiftRepoMock.Setup(x => x.GetKey(closedShift.ShiftId)).Returns(closedShift);
        _supervisorAuthDalMock.Setup(x => x.ValidateSupervisor("SPV-01", "spvpass")).Returns(true);
        _kasirShiftRepoMock.Setup(x => x.GetActiveShift("KASIR-01")).Returns(otherOpenShift);

        var cmd = new ReopenKasirShiftCommand(closedShift.ShiftId, "SPV-01", "spvpass", "Koreksi kas");

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<BusinessValidationException>()
            .WithMessage($"*masih memiliki shift aktif*{otherOpenShift.ShiftId}*");
        _kasirShiftRepoMock.Verify(x => x.Save(It.IsAny<KasirShiftModel>()), Times.Never);
    }

    [Fact]
    public async Task GivenShiftNotFound_WhenHandle_ThenThrowsKeyNotFoundException()
    {
        // Arrange
        _kasirShiftRepoMock.Setup(x => x.GetKey("SH_MISSING")).Returns((KasirShiftModel?)null);
        var cmd = new ReopenKasirShiftCommand("SH_MISSING", "SPV-01", "spvpass", "Koreksi");

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("*tidak ditemukan*");
    }

    [Fact]
    public async Task GivenShiftStillOpen_WhenHandle_ThenThrowsBusinessValidationException()
    {
        // Arrange
        var openShift = KasirShiftModel.OpenShift("1", "KASIR-01", "Loket 01", 500_000m, OpenTime);
        _kasirShiftRepoMock.Setup(x => x.GetKey(openShift.ShiftId)).Returns(openShift);

        var cmd = new ReopenKasirShiftCommand(openShift.ShiftId, "SPV-01", "spvpass", "Koreksi");

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<BusinessValidationException>()
            .WithMessage("*harus berstatus TUTUP*");
    }

    [Fact]
    public void Validator_WhenValidCommand_ShouldPassValidation()
    {
        var cmd = new ReopenKasirShiftCommand("SH00000001", "SPV-01", "spvpass", "Koreksi kas");
        var result = _validator.Validate(cmd);
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("", "SPV-01", "spvpass", "Koreksi", nameof(ReopenKasirShiftCommand.ShiftId))]
    [InlineData("SH00000001", "", "spvpass", "Koreksi", nameof(ReopenKasirShiftCommand.SupervisorId))]
    [InlineData("SH00000001", "SPV-01", "", "Koreksi", nameof(ReopenKasirShiftCommand.SupervisorPassword))]
    [InlineData("SH00000001", "SPV-01", "spvpass", "", nameof(ReopenKasirShiftCommand.AlasanVoid))]
    [InlineData("SH00000001", "SPV-01", "spvpass", "   ", nameof(ReopenKasirShiftCommand.AlasanVoid))]
    public void Validator_WhenRequiredFieldEmpty_ShouldFailValidation(
        string shiftId,
        string supervisorId,
        string supervisorPassword,
        string alasanVoid,
        string expectedProperty)
    {
        var cmd = new ReopenKasirShiftCommand(shiftId, supervisorId, supervisorPassword, alasanVoid);
        var result = _validator.Validate(cmd);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == expectedProperty);
    }
}
