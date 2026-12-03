using Bilreg.Domain.PaymentContext.KasirFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Infrastructure.PaymentContext.KasirFeature;
using FluentAssertions;
using Moq;
using Xunit;

namespace Bilreg.Test.PaymentContext.KasirFeature.RepoTest;

public class KasirShiftRepoTest
{
    private readonly Mock<IKasirShiftDal> _kasirShiftDalMock;
    private readonly KasirShiftRepo _sut;

    public KasirShiftRepoTest()
    {
        _kasirShiftDalMock = new Mock<IKasirShiftDal>();
        _sut = new KasirShiftRepo(_kasirShiftDalMock.Object);
    }

    private static KasirShiftModel CreateFakeModel(
        string shiftId = "SH12345678",
        string kasirId = "KASIR01",
        string status = KasirConst.StatusShiftBuka,
        decimal saldoAwal = 500_000m)
    {
        var audit = new AuditTrailType(
            new AuditInfoType("USER01", "2026-11-07", "07:00:00"),
            new AuditInfoType("USER01", "2026-11-07", "07:00:00"),
            new AuditInfoType(string.Empty, "3000-01-01", "00:00:00"));

        return new KasirShiftModel(
            shiftId: shiftId,
            tglShift: "2026-11-07",
            kodeShift: "1",
            kasirId: kasirId,
            loket: "LOKET-1",
            tglJamBuka: "2026-11-07 07:00:00",
            saldoAwal: saldoAwal,
            tglJamTutup: status == KasirConst.StatusShiftTutup ? "2026-11-07 14:00:00" : "3000-01-01 00:00:00",
            saldoAkhirFisik: status == KasirConst.StatusShiftTutup ? 800_000m : 0,
            totalTerimaSistem: status == KasirConst.StatusShiftTutup ? 350_000m : 0,
            totalKeluarSistem: status == KasirConst.StatusShiftTutup ? 50_000m : 0,
            statusShift: status,
            audit: audit);
    }

    private static KasirShiftDto CreateFakeDto(
        string shiftId = "SH12345678",
        string kasirId = "KASIR01",
        string status = KasirConst.StatusShiftBuka,
        decimal saldoAwal = 500_000m)
    {
        return new KasirShiftDto(
            ShiftId: shiftId,
            TglShift: "2026-11-07",
            KodeShift: "1",
            KasirId: kasirId,
            Loket: "LOKET-1",
            TglJamBuka: "2026-11-07 07:00:00",
            SaldoAwal: saldoAwal,
            TglJamTutup: status == KasirConst.StatusShiftTutup ? "2026-11-07 14:00:00" : "3000-01-01 00:00:00",
            SaldoAkhirFisik: status == KasirConst.StatusShiftTutup ? 800_000m : 0,
            TotalTerimaSistem: status == KasirConst.StatusShiftTutup ? 350_000m : 0,
            TotalKeluarSistem: status == KasirConst.StatusShiftTutup ? 50_000m : 0,
            StatusShift: status,
            crttgl: "2026-11-07",
            crtjam: "07:00:00",
            crtusr: "USER01",
            updtgl: "2026-11-07",
            updjam: "07:00:00",
            updusr: "USER01");
    }

    [Fact]
    public void GivenNewShift_WhenSaveChanges_ThenCallInsert()
    {
        // Arrange
        var model = CreateFakeModel();
        _kasirShiftDalMock
            .Setup(x => x.GetData(It.Is<IKasirShiftKey>(k => k.ShiftId == model.ShiftId)))
            .Returns((KasirShiftDto)null!);

        // Act
        _sut.SaveChanges(model);

        // Assert
        _kasirShiftDalMock.Verify(x => x.Insert(It.Is<KasirShiftDto>(d => d.ShiftId == model.ShiftId)), Times.Once);
        _kasirShiftDalMock.Verify(x => x.Update(It.IsAny<KasirShiftDto>()), Times.Never);
    }

    [Fact]
    public void GivenExistingShift_WhenSaveChanges_ThenCallUpdate()
    {
        // Arrange
        var model = CreateFakeModel();
        var existingDto = CreateFakeDto();
        _kasirShiftDalMock
            .Setup(x => x.GetData(It.Is<IKasirShiftKey>(k => k.ShiftId == model.ShiftId)))
            .Returns(existingDto);

        // Act
        _sut.SaveChanges(model);

        // Assert
        _kasirShiftDalMock.Verify(x => x.Insert(It.IsAny<KasirShiftDto>()), Times.Never);
        _kasirShiftDalMock.Verify(x => x.Update(It.Is<KasirShiftDto>(d => d.ShiftId == model.ShiftId)), Times.Once);
    }

    [Fact]
    public void GivenModel_WhenSave_ThenCallSaveChanges()
    {
        // Arrange
        var model = CreateFakeModel();
        _kasirShiftDalMock
            .Setup(x => x.GetData(It.IsAny<IKasirShiftKey>()))
            .Returns((KasirShiftDto)null!);

        // Act
        _sut.Save(model);

        // Assert
        _kasirShiftDalMock.Verify(x => x.Insert(It.Is<KasirShiftDto>(d => d.ShiftId == model.ShiftId)), Times.Once);
    }

    [Fact]
    public void GivenExistingKey_WhenLoadEntity_ThenReturnMayBeModel()
    {
        // Arrange
        var key = new KasirShiftKey("SH12345678");
        var dto = CreateFakeDto("SH12345678");

        _kasirShiftDalMock
            .Setup(x => x.GetData(key))
            .Returns(dto);

        // Act
        var result = _sut.LoadEntity(key);

        // Assert
        result.HasValue.Should().BeTrue();
        result.Value.ShiftId.Should().Be("SH12345678");
        result.Value.SaldoAwal.Should().Be(500_000m);
        result.Value.StatusShift.Should().Be(KasirConst.StatusShiftBuka);
    }

    [Fact]
    public void GivenNonExistingKey_WhenLoadEntity_ThenReturnMayBeNone()
    {
        // Arrange
        var key = new KasirShiftKey("SH_NOT_FOUND");
        _kasirShiftDalMock
            .Setup(x => x.GetData(key))
            .Returns((KasirShiftDto)null!);

        // Act
        var result = _sut.LoadEntity(key);

        // Assert
        result.HasValue.Should().BeFalse();
    }

    [Fact]
    public void GivenExistingKey_WhenGetKey_ThenReturnModel()
    {
        // Arrange
        var key = new KasirShiftKey("SH12345678");
        var dto = CreateFakeDto("SH12345678");

        _kasirShiftDalMock
            .Setup(x => x.GetData(key))
            .Returns(dto);

        // Act
        var result = _sut.GetKey(key);

        // Assert
        result.Should().NotBeNull();
        result!.ShiftId.Should().Be("SH12345678");
    }

    [Fact]
    public void GivenNonExistingKey_WhenGetKey_ThenReturnNull()
    {
        // Arrange
        var key = new KasirShiftKey("SH_NOT_FOUND");
        _kasirShiftDalMock
            .Setup(x => x.GetData(key))
            .Returns((KasirShiftDto)null!);

        // Act
        var result = _sut.GetKey(key);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void GivenExistingStringId_WhenGetKey_ThenReturnModel()
    {
        // Arrange
        var shiftId = "SH12345678";
        var dto = CreateFakeDto(shiftId);

        _kasirShiftDalMock
            .Setup(x => x.GetData(It.Is<IKasirShiftKey>(k => k.ShiftId == shiftId)))
            .Returns(dto);

        // Act
        var result = _sut.GetKey(shiftId);

        // Assert
        result.Should().NotBeNull();
        result!.ShiftId.Should().Be(shiftId);
    }

    [Fact]
    public void GivenActiveShiftExists_WhenGetActiveShift_ThenReturnModel()
    {
        // Arrange
        var kasirId = "KASIR01";
        var dto = CreateFakeDto("SH12345678", kasirId: kasirId);

        _kasirShiftDalMock
            .Setup(x => x.GetActiveShift(kasirId))
            .Returns(dto);

        // Act
        var result = _sut.GetActiveShift(kasirId);

        // Assert
        result.Should().NotBeNull();
        result!.KasirId.Should().Be(kasirId);
        result.IsOpen.Should().BeTrue();
    }

    [Fact]
    public void GivenNoActiveShift_WhenGetActiveShift_ThenReturnNull()
    {
        // Arrange
        var kasirId = "KASIR_INACTIVE";
        _kasirShiftDalMock
            .Setup(x => x.GetActiveShift(kasirId))
            .Returns((KasirShiftDto)null!);

        // Act
        var result = _sut.GetActiveShift(kasirId);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void GivenTglShift_WhenListByTgl_ThenReturnMappedModels()
    {
        // Arrange
        var tglShift = "2026-11-07";
        var dto = CreateFakeDto("SH12345678");

        _kasirShiftDalMock
            .Setup(x => x.ListByTgl(tglShift))
            .Returns(new[] { dto });

        // Act
        var result = _sut.ListByTgl(tglShift).ToList();

        // Assert
        result.Should().HaveCount(1);
        result[0].ShiftId.Should().Be("SH12345678");
        result[0].TglShift.Should().Be(tglShift);
    }

    [Fact]
    public void GivenModelWithClosingAndVoidFields_WhenSaveChanges_ThenPersistsAllNewFieldsToDto()
    {
        // Arrange
        var audit = new AuditTrailType(
            new AuditInfoType("KASIR01", "2026-11-07", "07:00:00"),
            new AuditInfoType("SPV01", "2026-11-07", "15:00:00"),
            new AuditInfoType(string.Empty, "3000-01-01", "00:00:00"));

        var model = new KasirShiftModel(
            shiftId: "SH99990001",
            tglShift: "2026-11-07",
            kodeShift: "1",
            kasirId: "KASIR01",
            loket: "LOKET-1",
            tglJamBuka: "2026-11-07 07:00:00",
            saldoAwal: 100_000m,
            tglJamTutup: "2026-11-07 14:00:00",
            saldoAkhirFisik: 95_000m,
            totalTerimaSistem: 0m,
            totalKeluarSistem: 0m,
            statusShift: KasirConst.StatusShiftTutup,
            audit: audit,
            noLapKas: "LK26110001",
            isLapKasKosong: false,
            keteranganSelisih: "Uang receh kurang 5rb",
            supervisorId: "SPV01",
            lastVoidedLapKas: "LK26110000",
            tglVoid: "2026-11-07",
            jamVoid: "13:30:00",
            petugasVoid: "SPV01",
            alasanVoid: "Reopen sebelumnya");

        _kasirShiftDalMock
            .Setup(x => x.GetData(It.Is<IKasirShiftKey>(k => k.ShiftId == model.ShiftId)))
            .Returns((KasirShiftDto)null!);

        KasirShiftDto? capturedDto = null;
        _kasirShiftDalMock
            .Setup(x => x.Insert(It.IsAny<KasirShiftDto>()))
            .Callback<KasirShiftDto>(d => capturedDto = d);

        // Act
        _sut.SaveChanges(model);

        // Assert
        capturedDto.Should().NotBeNull();
        capturedDto!.NoLapKas.Should().Be("LK26110001");
        capturedDto.IsLapKasKosong.Should().BeFalse();
        capturedDto.KeteranganSelisih.Should().Be("Uang receh kurang 5rb");
        capturedDto.SupervisorId.Should().Be("SPV01");
        capturedDto.LastVoidedLapKas.Should().Be("LK26110000");
        capturedDto.TglVoid.Should().Be("2026-11-07");
        capturedDto.JamVoid.Should().Be("13:30:00");
        capturedDto.PetugasVoid.Should().Be("SPV01");
        capturedDto.AlasanVoid.Should().Be("Reopen sebelumnya");
    }

    [Fact]
    public void GivenDtoWithClosingAndVoidFields_WhenLoadEntity_ThenMapsAllNewFieldsToModel()
    {
        // Arrange
        var key = new KasirShiftKey("SH99990002");
        var dto = new KasirShiftDto(
            ShiftId: "SH99990002",
            TglShift: "2026-11-07",
            KodeShift: "2",
            KasirId: "KASIR02",
            Loket: "LOKET-2",
            TglJamBuka: "2026-11-07 14:00:00",
            SaldoAwal: 0m,
            TglJamTutup: "2026-11-07 21:00:00",
            SaldoAkhirFisik: 0m,
            TotalTerimaSistem: 0m,
            TotalKeluarSistem: 0m,
            StatusShift: KasirConst.StatusShiftTutup,
            crttgl: "2026-11-07",
            crtjam: "14:00:00",
            crtusr: "KASIR02",
            updtgl: "2026-11-07",
            updjam: "21:00:00",
            updusr: "SPV02",
            NoLapKas: "LK26110002",
            IsLapKasKosong: true,
            KeteranganSelisih: "Shift kosong",
            SupervisorId: "SPV02",
            LastVoidedLapKas: "LK26110001",
            TglVoid: "2026-11-07",
            JamVoid: "20:00:00",
            PetugasVoid: "SPV02",
            AlasanVoid: "Cek ulang");

        _kasirShiftDalMock.Setup(x => x.GetData(key)).Returns(dto);

        // Act
        var result = _sut.LoadEntity(key);

        // Assert
        result.HasValue.Should().BeTrue();
        result.Value.NoLapKas.Should().Be("LK26110002");
        result.Value.IsLapKasKosong.Should().BeTrue();
        result.Value.KeteranganSelisih.Should().Be("Shift kosong");
        result.Value.SupervisorId.Should().Be("SPV02");
        result.Value.LastVoidedLapKas.Should().Be("LK26110001");
        result.Value.TglVoid.Should().Be("2026-11-07");
        result.Value.JamVoid.Should().Be("20:00:00");
        result.Value.PetugasVoid.Should().Be("SPV02");
        result.Value.AlasanVoid.Should().Be("Cek ulang");
    }

    [Fact]
    public void GivenFilters_WhenListHistory_ThenDelegatesToDalAndMapsAllModels()
    {
        // Arrange
        var dto1 = CreateFakeDto("SH00000002", "KASIR01", KasirConst.StatusShiftTutup) with
        {
            NoLapKas = "LK26110002",
            IsLapKasKosong = true,
            SupervisorId = "SPV01"
        };
        var dto2 = CreateFakeDto("SH00000001", "KASIR01", KasirConst.StatusShiftBuka) with
        {
            LastVoidedLapKas = "LK26110001",
            PetugasVoid = "SPV01",
            AlasanVoid = "Void closing"
        };

        _kasirShiftDalMock
            .Setup(x => x.ListHistory("2026-11-01", "2026-11-30", "KASIR01", KasirConst.StatusShiftTutup))
            .Returns(new[] { dto1, dto2 });

        // Act
        var result = _sut.ListHistory("2026-11-01", "2026-11-30", "KASIR01", KasirConst.StatusShiftTutup).ToList();

        // Assert
        result.Should().HaveCount(2);
        result[0].ShiftId.Should().Be("SH00000002");
        result[0].NoLapKas.Should().Be("LK26110002");
        result[0].IsLapKasKosong.Should().BeTrue();
        result[0].SupervisorId.Should().Be("SPV01");
        result[1].ShiftId.Should().Be("SH00000001");
        result[1].LastVoidedLapKas.Should().Be("LK26110001");
        result[1].PetugasVoid.Should().Be("SPV01");
        result[1].AlasanVoid.Should().Be("Void closing");
        _kasirShiftDalMock.Verify(x => x.ListHistory("2026-11-01", "2026-11-30", "KASIR01", KasirConst.StatusShiftTutup), Times.Once);
    }

    [Fact]
    public void GivenDalReturnsEmpty_WhenListHistory_ThenReturnsEmpty()
    {
        // Arrange
        _kasirShiftDalMock
            .Setup(x => x.ListHistory(null, null, null, null))
            .Returns(Array.Empty<KasirShiftDto>());

        // Act
        var result = _sut.ListHistory(null, null, null, null).ToList();

        // Assert
        result.Should().BeEmpty();
    }
}
