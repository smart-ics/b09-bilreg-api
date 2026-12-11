using Bilreg.Application.PaymentContext.KasirFeature;
using Bilreg.Application.Shared.User;
using Bilreg.Domain.PaymentContext.KasirFeature;
using Bilreg.Domain.Shared;
using FluentAssertions;
using Moq;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.PaymentContext.KasirFeature.UseCases;

public class CloseKasirShiftCommandTest
{
    private readonly Mock<IKasirShiftRepo> _kasirShiftRepoMock;
    private readonly Mock<ITrsKasirRepo> _trsKasirRepoMock;
    private readonly Mock<ITglJamProvider> _tglJamProviderMock;
    private readonly Mock<IUsmanGetUserService> _usmanGetUserServiceMock;
    private readonly Mock<IKasirReceiptContextDal> _receiptContextDalMock;
    private readonly CloseKasirShiftHandler _sut;
    private readonly CloseKasirShiftValidator _validator;

    private static readonly DateTime OpenTime = new(2026, 11, 7, 7, 0, 0);
    private static readonly DateTime CloseTime = new(2026, 11, 7, 15, 0, 0);

    public CloseKasirShiftCommandTest()
    {
        _kasirShiftRepoMock = new Mock<IKasirShiftRepo>();
        _trsKasirRepoMock = new Mock<ITrsKasirRepo>();
        _tglJamProviderMock = new Mock<ITglJamProvider>();
        _usmanGetUserServiceMock = new Mock<IUsmanGetUserService>();
        _usmanGetUserServiceMock
            .Setup(x => x.Execute(It.IsAny<UsmanGetUserRequest>()))
            .Throws(new ArgumentException("User invalid"));
        _receiptContextDalMock = new Mock<IKasirReceiptContextDal>();
        _tglJamProviderMock.Setup(x => x.Now).Returns(CloseTime);
        _receiptContextDalMock.Setup(x => x.GetNamaLoket(It.IsAny<string>())).Returns("Loket Kasir 01");
        _receiptContextDalMock.Setup(x => x.GetNamaShift(It.IsAny<string>())).Returns("Shift 1 - Pagi");

        _sut = new CloseKasirShiftHandler(
            _kasirShiftRepoMock.Object,
            _trsKasirRepoMock.Object,
            _tglJamProviderMock.Object,
            _usmanGetUserServiceMock.Object,
            _receiptContextDalMock.Object);
        _validator = new CloseKasirShiftValidator();
    }

    private static UsmanGetUserResponse CreateUsmanUser(string pegId, string email, params string[] roles)
        => new(
            pegId: pegId,
            userName: "Supervisor Kasir",
            UserLogin: email,
            email: email,
            expiredDate: "2027-12-31",
            listRole: roles.Select(r => new UsmanGetUserRoleResponse(r)));

    [Fact]
    public async Task GivenValidOpenShiftWithTransactions_WhenHandle_ThenAggregatesTotalsClosesShiftAndSavesToRepo()
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift(
            kodeShift: "1",
            kasirId: "KASIR-01",
            loket: "Loket 01",
            saldoAwal: 100_000m,
            openTime: OpenTime,
            kasirName: "Petugas Kasir 01");

        _kasirShiftRepoMock
            .Setup(x => x.GetKey(shift.ShiftId))
            .Returns(shift);

        // Transactions:
        // Terima BERHASIL: 100k + 50k = 150k Tunai
        // Terima BERHASIL Non-Tunai: 75k DEBIT (diabaikan dari rekonsiliasi kas tunai)
        // Terima VOID: 30k (ignored)
        // Keluar BERHASIL: 20k = 20k Tunai
        // Keluar BERHASIL Non-Tunai: 25k TRANSFER (diabaikan dari rekonsiliasi kas tunai)
        // Keluar VOID: 10k (ignored)
        var pTunai100 = TrsKasirPaymentType.Create(KasirConst.MetodeBayarTunai, 100_000m, 0m);
        var trsTerima1 = TrsKasirModel.CreateTerimaKas(shift.ShiftId, "KASIR-01", "REG01", "P01", "Pasien A", "ORD01", "Keterangan", 100_000m, new[] { pTunai100 }, OpenTime.AddHours(1));

        var pTunai50 = TrsKasirPaymentType.Create(KasirConst.MetodeBayarTunai, 50_000m, 0m);
        var trsTerima2 = TrsKasirModel.CreateTerimaKas(shift.ShiftId, "KASIR-01", "REG02", "P02", "Pasien B", "ORD02", "Keterangan", 50_000m, new[] { pTunai50 }, OpenTime.AddHours(2));

        var pDebit75 = TrsKasirPaymentType.Create(KasirConst.MetodeBayarDebit, 75_000m, 0m);
        var trsTerimaDebit = TrsKasirModel.CreateTerimaKas(shift.ShiftId, "KASIR-01", "REG04", "P04", "Pasien D", "ORD04", "Non Tunai", 75_000m, new[] { pDebit75 }, OpenTime.AddHours(2));

        var pTunai30 = TrsKasirPaymentType.Create(KasirConst.MetodeBayarTunai, 30_000m, 0m);
        var trsTerimaVoid = TrsKasirModel.CreateTerimaKas(shift.ShiftId, "KASIR-01", "REG03", "P03", "Pasien C", "ORD03", "Keterangan", 30_000m, new[] { pTunai30 }, OpenTime.AddHours(3));
        trsTerimaVoid.Void("KASIR-01", "Batal transaksi", OpenTime.AddHours(3));

        var pTunai20 = TrsKasirPaymentType.Create(KasirConst.MetodeBayarTunai, 20_000m, 0m);
        var trsKeluar1 = TrsKasirModel.CreateKeluarKas(shift.ShiftId, "KASIR-01", "REG01", "P01", "Pasien A", "ORD01", "Refund", 20_000m, new[] { pTunai20 }, OpenTime.AddHours(4));

        var pTransfer25 = TrsKasirPaymentType.Create(KasirConst.MetodeBayarTransfer, 25_000m, 0m);
        var trsKeluarTransfer = TrsKasirModel.CreateKeluarKas(shift.ShiftId, "KASIR-01", "REG05", "P05", "Pasien E", "ORD05", "Refund Non Tunai", 25_000m, new[] { pTransfer25 }, OpenTime.AddHours(4));

        var pTunai10 = TrsKasirPaymentType.Create(KasirConst.MetodeBayarTunai, 10_000m, 0m);
        var trsKeluarVoid = TrsKasirModel.CreateKeluarKas(shift.ShiftId, "KASIR-01", "REG02", "P02", "Pasien B", "ORD02", "Refund Void", 10_000m, new[] { pTunai10 }, OpenTime.AddHours(5));
        trsKeluarVoid.Void("KASIR-01", "Batal refund", OpenTime.AddHours(5));

        _trsKasirRepoMock
            .Setup(x => x.ListByShift(shift.ShiftId))
            .Returns(new[] { trsTerima1, trsTerima2, trsTerimaDebit, trsTerimaVoid, trsKeluar1, trsKeluarTransfer, trsKeluarVoid });

        // SaldoAwal = 100k, Terima = 150k, Keluar = 20k => SaldoSistem = 230k
        var cmd = new CloseKasirShiftCommand(
            ShiftId: shift.ShiftId,
            SaldoAkhirFisik: 230_000m,
            KasirId: "KASIR-01");

        // Act
        var response = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        response.Should().NotBeNull();
        response.ShiftId.Should().Be(shift.ShiftId);
        response.StatusShift.Should().Be(KasirConst.StatusShiftTutup);
        response.TglJamTutup.Should().Be("2026-11-07 15:00:00");
        response.SaldoAwal.Should().Be(100_000m);
        response.TotalTerimaSistem.Should().Be(150_000m);
        response.TotalKeluarSistem.Should().Be(20_000m);
        response.SaldoAkhirSistem.Should().Be(230_000m);
        response.SaldoAkhirFisik.Should().Be(230_000m);
        response.SelisihKas.Should().Be(0m);
        response.NoLapKas.Should().StartWith("LK");
        response.IsLapKasKosong.Should().BeFalse();
        response.RingkasanMetodeBayar.Should().NotBeNull();
        response.RingkasanMetodeBayar!.Should().HaveCount(KasirConst.AllowedMetodeBayar.Length);
        response.NamaKasir.Should().Be("Petugas Kasir 01");
        response.NamaLoket.Should().Be("Loket Kasir 01");
        response.NamaShift.Should().Be("Shift 1 - Pagi");

        _kasirShiftRepoMock.Verify(x => x.Save(It.Is<KasirShiftModel>(s =>
            s.ShiftId == shift.ShiftId
            && s.IsClosed
            && s.TotalTerimaSistem == 150_000m
            && s.TotalKeluarSistem == 20_000m
            && s.SaldoAkhirFisik == 230_000m
            && s.SelisihKas == 0m
            && !string.IsNullOrWhiteSpace(s.NoLapKas)
            && !s.IsLapKasKosong)), Times.Once);
    }

    [Theory]
    [InlineData("ksr-spv")]
    [InlineData("celestial")]
    public async Task GivenDiscrepancyInSaldoFisikWithValidKeteranganAndSupervisor_WhenHandle_ThenCalculatesSelisihKasCorrectly(string role)
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift("1", "KASIR-01", "Loket 01", 100_000m, OpenTime);
        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);

        var pTunai150 = TrsKasirPaymentType.Create(KasirConst.MetodeBayarTunai, 150_000m, 0m);
        var trs = TrsKasirModel.CreateTerimaKas(shift.ShiftId, "KASIR-01", "REG01", "P01", "Pasien A", "ORD01", "Ket", 150_000m, new[] { pTunai150 }, OpenTime);
        _trsKasirRepoMock.Setup(x => x.ListByShift(shift.ShiftId)).Returns(new[] { trs });
        _usmanGetUserServiceMock
            .Setup(x => x.Execute(new UsmanGetUserRequest("spv@email.com", "secret", "Bilreg")))
            .Returns(CreateUsmanUser(" PG-SPV01 ", "spv@email.com", role));

        // SaldoSistem = 100k + 150k - 0 = 250k. Fisik = 240k => Selisih -10k
        var cmd = new CloseKasirShiftCommand(
            shift.ShiftId,
            240_000m,
            "KASIR-01",
            KeteranganSelisih: "Kurang uang kembalian",
            SupervisorId: "spv@email.com",
            SupervisorPassword: "secret");

        // Act
        var response = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        response.SaldoAkhirSistem.Should().Be(250_000m);
        response.SaldoAkhirFisik.Should().Be(240_000m);
        response.SelisihKas.Should().Be(-10_000m);
        response.KeteranganSelisih.Should().Be("Kurang uang kembalian");
        response.SupervisorId.Should().Be("PG-SPV01");
        response.NoLapKas.Should().StartWith("LK");
        _usmanGetUserServiceMock.Verify(x => x.Execute(new UsmanGetUserRequest("spv@email.com", "secret", "Bilreg")), Times.Once);
        _kasirShiftRepoMock.Verify(x => x.Save(It.Is<KasirShiftModel>(s => s.IsClosed && s.SupervisorId == "PG-SPV01")), Times.Once);
    }

    [Fact]
    public async Task GivenUsmanUserWithEmptyPegId_WhenHandle_ThenFallbacksToTrimmedSupervisorId()
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift("1", "KASIR-01", "Loket 01", 100_000m, OpenTime);
        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);
        _trsKasirRepoMock.Setup(x => x.ListByShift(shift.ShiftId)).Returns(Array.Empty<TrsKasirModel>());
        _usmanGetUserServiceMock
            .Setup(x => x.Execute(new UsmanGetUserRequest("SPV-01", "secret", "Bilreg")))
            .Returns(CreateUsmanUser("", "SPV-01", "ksr-spv"));

        var cmd = new CloseKasirShiftCommand(
            shift.ShiftId,
            90_000m,
            "KASIR-01",
            KeteranganSelisih: "Selisih 10rb",
            SupervisorId: " SPV-01 ",
            SupervisorPassword: "secret");

        // Act
        var response = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        response.SupervisorId.Should().Be("SPV-01");
        _kasirShiftRepoMock.Verify(x => x.Save(It.Is<KasirShiftModel>(s => s.SupervisorId == "SPV-01")), Times.Once);
    }

    [Fact]
    public async Task GivenShiftNotFound_WhenHandle_ThenThrowsKeyNotFoundException()
    {
        // Arrange
        _kasirShiftRepoMock.Setup(x => x.GetKey("SH_NOT_FOUND")).Returns((KasirShiftModel?)null);

        var cmd = new CloseKasirShiftCommand("SH_NOT_FOUND", 100_000m, "KASIR-01");

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("*tidak ditemukan*");
    }

    [Fact]
    public async Task GivenShiftAlreadyClosed_WhenHandle_ThenThrowsBusinessValidationException()
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift("1", "KASIR-01", "Loket 01", 100_000m, OpenTime);
        shift.CloseShift(100_000m, 0m, 0m, OpenTime.AddHours(8));

        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);

        var cmd = new CloseKasirShiftCommand(shift.ShiftId, 100_000m, "KASIR-01");

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<BusinessValidationException>()
            .WithMessage("*sudah berstatus TUTUP*");
    }

    [Fact]
    public async Task GivenKasirIdMismatch_WhenHandle_ThenThrowsBusinessValidationException()
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift("1", "KASIR-01", "Loket 01", 100_000m, OpenTime);
        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);

        var cmd = new CloseKasirShiftCommand(shift.ShiftId, 100_000m, "KASIR-02");

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<BusinessValidationException>()
            .WithMessage("*bukan milik kasir*");
    }

    [Fact]
    public async Task GivenNegativeSaldoAkhirFisik_WhenHandle_ThenThrowsArgumentException()
    {
        // Arrange
        var cmd = new CloseKasirShiftCommand("SH00000001", -10_000m, "KASIR-01");

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Theory]
    [InlineData("", "KASIR-01")]
    [InlineData("   ", "KASIR-01")]
    [InlineData("SH00000001", "")]
    [InlineData("SH00000001", "   ")]
    public async Task GivenEmptyShiftIdOrKasirId_WhenHandle_ThenThrowsArgumentException(string shiftId, string kasirId)
    {
        // Arrange
        var cmd = new CloseKasirShiftCommand(shiftId, 100_000m, kasirId);

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public void Validator_WhenValidCommand_ShouldPassValidation()
    {
        var cmd = new CloseKasirShiftCommand("SH00000001", 100_000m, "KASIR-01");
        var result = _validator.Validate(cmd);
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validator_WhenEmptyShiftId_ShouldFailValidation()
    {
        var cmd = new CloseKasirShiftCommand("", 100_000m, "KASIR-01");
        var result = _validator.Validate(cmd);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CloseKasirShiftCommand.ShiftId));
    }

    [Fact]
    public void Validator_WhenEmptyKasirId_ShouldFailValidation()
    {
        var cmd = new CloseKasirShiftCommand("SH00000001", 100_000m, "");
        var result = _validator.Validate(cmd);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CloseKasirShiftCommand.KasirId));
    }

    [Fact]
    public void Validator_WhenNegativeSaldoAkhirFisik_ShouldFailValidation()
    {
        var cmd = new CloseKasirShiftCommand("SH00000001", -500m, "KASIR-01");
        var result = _validator.Validate(cmd);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CloseKasirShiftCommand.SaldoAkhirFisik));
    }

    [Fact]
    public void Validator_WhenSupervisorIdProvidedWithoutPassword_ShouldFailValidation()
    {
        var cmd = new CloseKasirShiftCommand("SH00000001", 100_000m, "KASIR-01", SupervisorId: "SPV-01");
        var result = _validator.Validate(cmd);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CloseKasirShiftCommand.SupervisorPassword));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GivenDiscrepancyWithoutKeterangan_WhenHandle_ThenThrowsBusinessValidationException(string? keterangan)
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift("1", "KASIR-01", "Loket 01", 100_000m, OpenTime);
        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);
        _trsKasirRepoMock.Setup(x => x.ListByShift(shift.ShiftId)).Returns(Array.Empty<TrsKasirModel>());

        var cmd = new CloseKasirShiftCommand(
            shift.ShiftId,
            90_000m,
            "KASIR-01",
            KeteranganSelisih: keterangan,
            SupervisorId: "SPV-01",
            SupervisorPassword: "secret");

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<BusinessValidationException>()
            .WithMessage("*Keterangan selisih wajib diisi*");
        _kasirShiftRepoMock.Verify(x => x.Save(It.IsAny<KasirShiftModel>()), Times.Never);
    }

    [Fact]
    public async Task GivenDiscrepancyWithoutSupervisorAuth_WhenHandle_ThenThrowsBusinessValidationException()
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift("1", "KASIR-01", "Loket 01", 100_000m, OpenTime);
        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);
        _trsKasirRepoMock.Setup(x => x.ListByShift(shift.ShiftId)).Returns(Array.Empty<TrsKasirModel>());

        var cmd = new CloseKasirShiftCommand(
            shift.ShiftId,
            95_000m,
            "KASIR-01",
            KeteranganSelisih: "Selisih 5rb");

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<BusinessValidationException>()
            .WithMessage("*otorisasi supervisor*");
        _kasirShiftRepoMock.Verify(x => x.Save(It.IsAny<KasirShiftModel>()), Times.Never);
    }

    [Fact]
    public async Task GivenDiscrepancyWithInvalidSupervisorCredentials_WhenHandle_ThenThrowsBusinessValidationException()
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift("1", "KASIR-01", "Loket 01", 100_000m, OpenTime);
        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);
        _trsKasirRepoMock.Setup(x => x.ListByShift(shift.ShiftId)).Returns(Array.Empty<TrsKasirModel>());
        _usmanGetUserServiceMock
            .Setup(x => x.Execute(new UsmanGetUserRequest("SPV-01", "wrong", "Bilreg")))
            .Returns((UsmanGetUserResponse?)null!);

        var cmd = new CloseKasirShiftCommand(
            shift.ShiftId,
            95_000m,
            "KASIR-01",
            KeteranganSelisih: "Selisih 5rb",
            SupervisorId: "SPV-01",
            SupervisorPassword: "wrong");

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<BusinessValidationException>()
            .WithMessage("*Kredensial supervisor tidak valid*");
        _kasirShiftRepoMock.Verify(x => x.Save(It.IsAny<KasirShiftModel>()), Times.Never);
    }

    [Fact]
    public async Task GivenDiscrepancyWithUnauthorizedSupervisorRole_WhenHandle_ThenThrowsBusinessValidationException()
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift("1", "KASIR-01", "Loket 01", 100_000m, OpenTime);
        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);
        _trsKasirRepoMock.Setup(x => x.ListByShift(shift.ShiftId)).Returns(Array.Empty<TrsKasirModel>());
        _usmanGetUserServiceMock
            .Setup(x => x.Execute(new UsmanGetUserRequest("kasir@email.com", "pass123", "Bilreg")))
            .Returns(CreateUsmanUser("PG-KSR", "kasir@email.com", "ksr-user"));

        var cmd = new CloseKasirShiftCommand(
            shift.ShiftId,
            95_000m,
            "KASIR-01",
            KeteranganSelisih: "Selisih 5rb",
            SupervisorId: "kasir@email.com",
            SupervisorPassword: "pass123");

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<BusinessValidationException>()
            .WithMessage("*Kredensial supervisor tidak valid*");
        _kasirShiftRepoMock.Verify(x => x.Save(It.IsAny<KasirShiftModel>()), Times.Never);
    }

    [Fact]
    public async Task GivenUsmanServiceThrowsException_WhenHandle_ThenThrowsBusinessValidationException()
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift("1", "KASIR-01", "Loket 01", 100_000m, OpenTime);
        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);
        _trsKasirRepoMock.Setup(x => x.ListByShift(shift.ShiftId)).Returns(Array.Empty<TrsKasirModel>());
        _usmanGetUserServiceMock
            .Setup(x => x.Execute(new UsmanGetUserRequest("SPV-01", "pass123", "Bilreg")))
            .Throws(new InvalidOperationException("Usman service unavailable"));

        var cmd = new CloseKasirShiftCommand(
            shift.ShiftId,
            95_000m,
            "KASIR-01",
            KeteranganSelisih: "Selisih 5rb",
            SupervisorId: "SPV-01",
            SupervisorPassword: "pass123");

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<BusinessValidationException>()
            .WithMessage("*Kredensial supervisor tidak valid*");
        _kasirShiftRepoMock.Verify(x => x.Save(It.IsAny<KasirShiftModel>()), Times.Never);
    }

    [Fact]
    public async Task GivenClosingBySupervisorForOtherKasir_WhenValidSupervisor_ThenClosesShiftSuccessfully()
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift("1", "KASIR-01", "Loket 01", 100_000m, OpenTime);
        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);
        _trsKasirRepoMock.Setup(x => x.ListByShift(shift.ShiftId)).Returns(Array.Empty<TrsKasirModel>());
        _usmanGetUserServiceMock
            .Setup(x => x.Execute(new UsmanGetUserRequest("SPV-01", "validpass", "Bilreg")))
            .Returns(CreateUsmanUser("PG-SPV02", "SPV-01", "celestial"));

        var cmd = new CloseKasirShiftCommand(
            shift.ShiftId,
            100_000m,
            "SPV-01",
            SupervisorId: "SPV-01",
            SupervisorPassword: "validpass");

        // Act
        var response = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        response.StatusShift.Should().Be(KasirConst.StatusShiftTutup);
        response.SupervisorId.Should().Be("PG-SPV02");
        response.NoLapKas.Should().StartWith("LK");
        _usmanGetUserServiceMock.Verify(x => x.Execute(new UsmanGetUserRequest("SPV-01", "validpass", "Bilreg")), Times.Once);
        _kasirShiftRepoMock.Verify(x => x.Save(It.Is<KasirShiftModel>(s => s.IsClosed && s.SupervisorId == "PG-SPV02")), Times.Once);
    }

    [Fact]
    public async Task GivenNonFinalTransactionInShift_WhenHandle_ThenThrowsBusinessValidationException()
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift("1", "KASIR-01", "Loket 01", 100_000m, OpenTime);
        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);

        var pTunai = TrsKasirPaymentType.Create(KasirConst.MetodeBayarTunai, 50_000m, 0m);
        var nonFinalTrs = TrsKasirModel.CreateTerimaKas(
            shift.ShiftId, "KASIR-01", "REG01", "P01", "Pasien A", "ORD01", "Ket", 50_000m, new[] { pTunai }, OpenTime);
        typeof(TrsKasirModel).GetProperty(nameof(TrsKasirModel.StatusTrs))!.SetValue(nonFinalTrs, "PENDING");

        _trsKasirRepoMock.Setup(x => x.ListByShift(shift.ShiftId)).Returns(new[] { nonFinalTrs });

        var cmd = new CloseKasirShiftCommand(shift.ShiftId, 100_000m, "KASIR-01");

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<BusinessValidationException>()
            .WithMessage($"*non-final*{nonFinalTrs.TrsKasirId}*");
        _kasirShiftRepoMock.Verify(x => x.Save(It.IsAny<KasirShiftModel>()), Times.Never);
    }

    [Fact]
    public async Task GivenEmptyShiftWithZeroSaldoAwal_WhenHandle_ThenClosesWithIsLapKasKosongTrue()
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift("1", "KASIR-01", "Loket 01", 0m, OpenTime);
        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);
        _trsKasirRepoMock.Setup(x => x.ListByShift(shift.ShiftId)).Returns(Array.Empty<TrsKasirModel>());

        var cmd = new CloseKasirShiftCommand(shift.ShiftId, 0m, "KASIR-01");

        // Act
        var response = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        response.StatusShift.Should().Be(KasirConst.StatusShiftTutup);
        response.IsLapKasKosong.Should().BeTrue();
        response.NoLapKas.Should().StartWith("LK");
        response.SelisihKas.Should().Be(0m);
        _kasirShiftRepoMock.Verify(x => x.Save(It.Is<KasirShiftModel>(s => s.IsLapKasKosong && !string.IsNullOrWhiteSpace(s.NoLapKas))), Times.Once);
    }

    [Fact]
    public async Task GivenEmptyShiftWithNonZeroSaldoAwal_WhenHandle_ThenClosesWithIsLapKasKosongFalse()
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift("1", "KASIR-01", "Loket 01", 250_000m, OpenTime);
        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);
        _trsKasirRepoMock.Setup(x => x.ListByShift(shift.ShiftId)).Returns(Array.Empty<TrsKasirModel>());

        var cmd = new CloseKasirShiftCommand(shift.ShiftId, 250_000m, "KASIR-01");

        // Act
        var response = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        response.IsLapKasKosong.Should().BeFalse();
        response.NoLapKas.Should().StartWith("LK");
    }

    [Fact]
    public async Task GivenAllPaymentMethods_WhenHandle_ThenReturnsAccurateRingkasanMetodeBayar()
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift("1", "KASIR-01", "Loket 01", 100_000m, OpenTime);
        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);

        var trsTunai = TrsKasirModel.CreateTerimaKas(shift.ShiftId, "KASIR-01", "REG01", "P01", "A", "O1", "Ket", 100_000m,
            new[] { TrsKasirPaymentType.Create(KasirConst.MetodeBayarTunai, 120_000m, 20_000m) }, OpenTime);
        var trsDebit = TrsKasirModel.CreateTerimaKas(shift.ShiftId, "KASIR-01", "REG02", "P02", "B", "O2", "Ket", 200_000m,
            new[] { TrsKasirPaymentType.Create(KasirConst.MetodeBayarDebit, 200_000m, 0m) }, OpenTime);
        var trsKredit = TrsKasirModel.CreateTerimaKas(shift.ShiftId, "KASIR-01", "REG03", "P03", "C", "O3", "Ket", 300_000m,
            new[] { TrsKasirPaymentType.Create(KasirConst.MetodeBayarKredit, 300_000m, 0m) }, OpenTime);
        var trsTransfer = TrsKasirModel.CreateTerimaKas(shift.ShiftId, "KASIR-01", "REG04", "P04", "D", "O4", "Ket", 400_000m,
            new[] { TrsKasirPaymentType.Create(KasirConst.MetodeBayarTransfer, 400_000m, 0m) }, OpenTime);
        var trsQris = TrsKasirModel.CreateTerimaKas(shift.ShiftId, "KASIR-01", "REG05", "P05", "E", "O5", "Ket", 50_000m,
            new[] { TrsKasirPaymentType.Create(KasirConst.MetodeBayarQris, 50_000m, 0m) }, OpenTime);
        var trsKeluarTunai = TrsKasirModel.CreateKeluarKas(shift.ShiftId, "KASIR-01", "REG06", "P06", "F", "O6", "Refund", 30_000m,
            new[] { TrsKasirPaymentType.Create(KasirConst.MetodeBayarTunai, 30_000m, 0m) }, OpenTime);
        var trsVoidQris = TrsKasirModel.CreateTerimaKas(shift.ShiftId, "KASIR-01", "REG07", "P07", "G", "O7", "Void", 99_000m,
            new[] { TrsKasirPaymentType.Create(KasirConst.MetodeBayarQris, 99_000m, 0m) }, OpenTime);
        trsVoidQris.Void("KASIR-01", "Batal", OpenTime.AddMinutes(5));

        _trsKasirRepoMock.Setup(x => x.ListByShift(shift.ShiftId))
            .Returns(new[] { trsTunai, trsDebit, trsKredit, trsTransfer, trsQris, trsKeluarTunai, trsVoidQris });

        // Tunai: SaldoAwal 100k + Terima 100k - Keluar 30k = 170k
        var cmd = new CloseKasirShiftCommand(shift.ShiftId, 170_000m, "KASIR-01");

        // Act
        var response = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        var ringkasan = response.RingkasanMetodeBayar!;
        ringkasan.Should().HaveCount(5);

        ringkasan.Single(x => x.MetodeBayar == KasirConst.MetodeBayarTunai)
            .Should().Be(new KasirPaymentMethodSummaryDto(KasirConst.MetodeBayarTunai, 100_000m, 1, 30_000m, 1));
        ringkasan.Single(x => x.MetodeBayar == KasirConst.MetodeBayarDebit)
            .Should().Be(new KasirPaymentMethodSummaryDto(KasirConst.MetodeBayarDebit, 200_000m, 1, 0m, 0));
        ringkasan.Single(x => x.MetodeBayar == KasirConst.MetodeBayarKredit)
            .Should().Be(new KasirPaymentMethodSummaryDto(KasirConst.MetodeBayarKredit, 300_000m, 1, 0m, 0));
        ringkasan.Single(x => x.MetodeBayar == KasirConst.MetodeBayarTransfer)
            .Should().Be(new KasirPaymentMethodSummaryDto(KasirConst.MetodeBayarTransfer, 400_000m, 1, 0m, 0));
        ringkasan.Single(x => x.MetodeBayar == KasirConst.MetodeBayarQris)
            .Should().Be(new KasirPaymentMethodSummaryDto(KasirConst.MetodeBayarQris, 50_000m, 1, 0m, 0));
    }

    [Fact]
    public async Task GivenZeroDiscrepancyAndOwner_WhenInvalidSupervisorCredentialsSent_ThenThrowsBusinessValidationException()
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift("1", "KASIR-01", "Loket 01", 100_000m, OpenTime);
        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);
        _trsKasirRepoMock.Setup(x => x.ListByShift(shift.ShiftId)).Returns(Array.Empty<TrsKasirModel>());
        _usmanGetUserServiceMock
            .Setup(x => x.Execute(new UsmanGetUserRequest("SPV-01", "wrong-pass", "Bilreg")))
            .Returns((UsmanGetUserResponse?)null!);

        var cmd = new CloseKasirShiftCommand(
            shift.ShiftId,
            100_000m,
            "KASIR-01",
            SupervisorId: "SPV-01",
            SupervisorPassword: "wrong-pass");

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<BusinessValidationException>()
            .WithMessage("*Kredensial supervisor tidak valid*");
        _usmanGetUserServiceMock.Verify(x => x.Execute(new UsmanGetUserRequest("SPV-01", "wrong-pass", "Bilreg")), Times.Once);
        _kasirShiftRepoMock.Verify(x => x.Save(It.IsAny<KasirShiftModel>()), Times.Never);
    }

    [Theory]
    [InlineData("SPV-01", null)]
    [InlineData("SPV-01", "   ")]
    [InlineData(null, "secret")]
    [InlineData("   ", "secret")]
    public async Task GivenZeroDiscrepancyAndOwner_WhenPartialSupervisorCredentialsSent_ThenThrowsBusinessValidationException(
        string? supervisorId,
        string? supervisorPassword)
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift("1", "KASIR-01", "Loket 01", 100_000m, OpenTime);
        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);
        _trsKasirRepoMock.Setup(x => x.ListByShift(shift.ShiftId)).Returns(Array.Empty<TrsKasirModel>());

        var cmd = new CloseKasirShiftCommand(
            shift.ShiftId,
            100_000m,
            "KASIR-01",
            SupervisorId: supervisorId,
            SupervisorPassword: supervisorPassword);

        // Act
        var act = () => _sut.Handle(cmd, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<BusinessValidationException>()
            .WithMessage("*otorisasi supervisor*");
        _kasirShiftRepoMock.Verify(x => x.Save(It.IsAny<KasirShiftModel>()), Times.Never);
    }

    [Fact]
    public async Task GivenZeroDiscrepancyAndOwner_WhenValidSupervisorCredentialsSent_ThenValidatesAndSavesResolvedSupervisorId()
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift("1", "KASIR-01", "Loket 01", 100_000m, OpenTime);
        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);
        _trsKasirRepoMock.Setup(x => x.ListByShift(shift.ShiftId)).Returns(Array.Empty<TrsKasirModel>());
        _usmanGetUserServiceMock
            .Setup(x => x.Execute(new UsmanGetUserRequest("spv@email.com", "secret", "Bilreg")))
            .Returns(CreateUsmanUser("PG-SPV01", "spv@email.com", "ksr-spv"));

        var cmd = new CloseKasirShiftCommand(
            shift.ShiftId,
            100_000m,
            "KASIR-01",
            SupervisorId: "spv@email.com",
            SupervisorPassword: "secret");

        // Act
        var response = await _sut.Handle(cmd, CancellationToken.None);

        // Assert
        response.StatusShift.Should().Be(KasirConst.StatusShiftTutup);
        response.SupervisorId.Should().Be("PG-SPV01");
        _usmanGetUserServiceMock.Verify(x => x.Execute(new UsmanGetUserRequest("spv@email.com", "secret", "Bilreg")), Times.Once);
        _kasirShiftRepoMock.Verify(x => x.Save(It.Is<KasirShiftModel>(s => s.IsClosed && s.SupervisorId == "PG-SPV01")), Times.Once);
    }
}
