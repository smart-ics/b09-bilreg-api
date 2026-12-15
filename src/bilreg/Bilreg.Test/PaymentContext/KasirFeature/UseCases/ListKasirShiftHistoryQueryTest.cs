using Bilreg.Application.PaymentContext.KasirFeature;
using Bilreg.Domain.PaymentContext.KasirFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Moq;
using Xunit;

namespace Bilreg.Test.PaymentContext.KasirFeature.UseCases;

public class ListKasirShiftHistoryQueryTest
{
    private readonly Mock<IKasirShiftRepo> _kasirShiftRepoMock;
    private readonly Mock<IKasirReceiptContextDal> _receiptContextDalMock;
    private readonly ListKasirShiftHistoryHandler _sut;
    private readonly ListKasirShiftHistoryValidator _validator;

    public ListKasirShiftHistoryQueryTest()
    {
        _kasirShiftRepoMock = new Mock<IKasirShiftRepo>();
        _receiptContextDalMock = new Mock<IKasirReceiptContextDal>();
        _sut = new ListKasirShiftHistoryHandler(_kasirShiftRepoMock.Object, _receiptContextDalMock.Object);
        _validator = new ListKasirShiftHistoryValidator();
    }

    private static KasirShiftModel CreateShift(
        string shiftId,
        string tglShift,
        string tglJamBuka,
        string kasirId,
        string statusShift,
        string noLapKas = "",
        string kodeShift = "1",
        string loket = "LOKET-1",
        string kasirName = "")
    {
        var audit = new AuditTrailType(
            new AuditInfoType(kasirId, tglShift, "07:00:00"),
            new AuditInfoType(kasirId, tglShift, "07:00:00"),
            new AuditInfoType(string.Empty, "3000-01-01", "00:00:00"));

        return new KasirShiftModel(
            shiftId: shiftId,
            tglShift: tglShift,
            kodeShift: kodeShift,
            kasirId: kasirId,
            loket: loket,
            tglJamBuka: tglJamBuka,
            saldoAwal: 100_000m,
            tglJamTutup: statusShift == KasirConst.StatusShiftTutup ? $"{tglShift} 14:00:00" : "3000-01-01 00:00:00",
            saldoAkhirFisik: statusShift == KasirConst.StatusShiftTutup ? 100_000m : 0m,
            totalTerimaSistem: 0m,
            totalKeluarSistem: 0m,
            statusShift: statusShift,
            audit: audit,
            noLapKas: noLapKas,
            kasirName: kasirName);
    }

    [Fact]
    public async Task GivenMultipleShifts_WhenHandleWithoutFilter_ThenReturnsSortedDescendingByTglJamBukaAndShiftId()
    {
        // Arrange
        var shiftOlder = CreateShift("SH00000001", "2026-11-06", "2026-11-06 07:00:00", "KASIR-01", KasirConst.StatusShiftTutup, "LK26110001");
        var shiftNewerA = CreateShift("SH00000002", "2026-11-07", "2026-11-07 07:00:00", "KASIR-01", KasirConst.StatusShiftTutup, "LK26110002");
        var shiftNewerB = CreateShift("SH00000003", "2026-11-07", "2026-11-07 07:00:00", "KASIR-02", KasirConst.StatusShiftBuka);

        _kasirShiftRepoMock
            .Setup(x => x.ListHistory(null, null, null, null))
            .Returns(new[] { shiftOlder, shiftNewerA, shiftNewerB });

        // Act
        var result = await _sut.Handle(new ListKasirShiftHistoryQuery(), CancellationToken.None);

        // Assert
        result.Should().HaveCount(3);
        result[0].ShiftId.Should().Be("SH00000003");
        result[1].ShiftId.Should().Be("SH00000002");
        result[1].NoLapKas.Should().Be("LK26110002");
        result[2].ShiftId.Should().Be("SH00000001");
    }

    [Fact]
    public async Task GivenFilters_WhenHandle_ThenNormalizesAndPassesFiltersToRepo()
    {
        // Arrange
        var shift = CreateShift("SH00000005", "2026-11-07", "2026-11-07 07:00:00", "KASIR-01", KasirConst.StatusShiftTutup, "LK26110005");
        _kasirShiftRepoMock
            .Setup(x => x.ListHistory("2026-11-01", "2026-11-30", "KASIR-01", KasirConst.StatusShiftTutup))
            .Returns(new[] { shift });

        var query = new ListKasirShiftHistoryQuery(" 2026-11-01 ", " 2026-11-30 ", " KASIR-01 ", " tutup ");

        // Act
        var result = await _sut.Handle(query, CancellationToken.None);

        // Assert
        result.Should().HaveCount(1);
        result[0].ShiftId.Should().Be("SH00000005");
        result[0].StatusShift.Should().Be(KasirConst.StatusShiftTutup);
        _kasirShiftRepoMock.Verify(
            x => x.ListHistory("2026-11-01", "2026-11-30", "KASIR-01", KasirConst.StatusShiftTutup),
            Times.Once);
    }

    [Fact]
    public async Task GivenShiftsWithRepeatedLoketAndShiftCodes_WhenHandle_ThenPopulatesMetadataWithFallbackAndCachesDalLookups()
    {
        // Arrange
        var shift1 = CreateShift(
            shiftId: "SH00000011",
            tglShift: "2026-11-07",
            tglJamBuka: "2026-11-07 07:00:00",
            kasirId: "KASIR-01",
            statusShift: KasirConst.StatusShiftTutup,
            noLapKas: "LK26110011",
            kodeShift: "1",
            loket: "LOKET-1",
            kasirName: "Budi Kasir");

        var shift2 = CreateShift(
            shiftId: "SH00000012",
            tglShift: "2026-11-07",
            tglJamBuka: "2026-11-07 08:00:00",
            kasirId: "KASIR-02",
            statusShift: KasirConst.StatusShiftTutup,
            noLapKas: "LK26110012",
            kodeShift: "1",
            loket: "LOKET-1",
            kasirName: "");

        var shift3 = CreateShift(
            shiftId: "SH00000013",
            tglShift: "2026-11-07",
            tglJamBuka: "2026-11-07 15:00:00",
            kasirId: "KASIR-03",
            statusShift: KasirConst.StatusShiftBuka,
            kodeShift: "2",
            loket: "LOKET-2",
            kasirName: "   ");

        _kasirShiftRepoMock
            .Setup(x => x.ListHistory(null, null, null, null))
            .Returns(new[] { shift1, shift2, shift3 });
        _receiptContextDalMock.Setup(x => x.GetNamaLoket("LOKET-1")).Returns("Loket Rajal");
        _receiptContextDalMock.Setup(x => x.GetNamaLoket("LOKET-2")).Returns("Loket IGD");
        _receiptContextDalMock.Setup(x => x.GetNamaShift("1")).Returns("Shift Pagi");
        _receiptContextDalMock.Setup(x => x.GetNamaShift("2")).Returns("Shift Siang");

        // Act
        var result = await _sut.Handle(new ListKasirShiftHistoryQuery(), CancellationToken.None);

        // Assert
        result.Should().HaveCount(3);

        result[0].ShiftId.Should().Be("SH00000013");
        result[0].NamaKasir.Should().Be("KASIR-03");
        result[0].NamaLoket.Should().Be("Loket IGD");
        result[0].NamaShift.Should().Be("Shift Siang");

        result[1].ShiftId.Should().Be("SH00000012");
        result[1].NamaKasir.Should().Be("KASIR-02");
        result[1].NamaLoket.Should().Be("Loket Rajal");
        result[1].NamaShift.Should().Be("Shift Pagi");

        result[2].ShiftId.Should().Be("SH00000011");
        result[2].NamaKasir.Should().Be("Budi Kasir");
        result[2].NamaLoket.Should().Be("Loket Rajal");
        result[2].NamaShift.Should().Be("Shift Pagi");

        _receiptContextDalMock.Verify(x => x.GetNamaLoket("LOKET-1"), Times.Once);
        _receiptContextDalMock.Verify(x => x.GetNamaLoket("LOKET-2"), Times.Once);
        _receiptContextDalMock.Verify(x => x.GetNamaShift("1"), Times.Once);
        _receiptContextDalMock.Verify(x => x.GetNamaShift("2"), Times.Once);
    }

    [Fact]
    public async Task GivenNullReceiptContextDal_WhenHandle_ThenReturnsFallbackNamaKasirAndEmptyLoketAndShiftNames()
    {
        // Arrange
        var shift = CreateShift(
            shiftId: "SH00000020",
            tglShift: "2026-11-07",
            tglJamBuka: "2026-11-07 07:00:00",
            kasirId: "KASIR-20",
            statusShift: KasirConst.StatusShiftTutup,
            noLapKas: "LK26110020",
            kasirName: "");

        _kasirShiftRepoMock
            .Setup(x => x.ListHistory(null, null, null, null))
            .Returns(new[] { shift });

        var sutWithoutDal = new ListKasirShiftHistoryHandler(_kasirShiftRepoMock.Object);

        // Act
        var result = await sutWithoutDal.Handle(new ListKasirShiftHistoryQuery(), CancellationToken.None);

        // Assert
        result.Should().ContainSingle();
        result[0].NamaKasir.Should().Be("KASIR-20");
        result[0].NamaLoket.Should().BeEmpty();
        result[0].NamaShift.Should().BeEmpty();
    }

    [Fact]
    public void Validator_WhenNoFiltersOrValidFilters_ShouldPassValidation()
    {
        _validator.Validate(new ListKasirShiftHistoryQuery()).IsValid.Should().BeTrue();
        _validator.Validate(new ListKasirShiftHistoryQuery("2026-11-01", "2026-11-30", "KASIR-01", "BUKA")).IsValid.Should().BeTrue();
        _validator.Validate(new ListKasirShiftHistoryQuery("2026-11-07", "2026-11-07", null, "tutup")).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("07-11-2026", null, null, nameof(ListKasirShiftHistoryQuery.TglDari))]
    [InlineData(null, "2026/11/30", null, nameof(ListKasirShiftHistoryQuery.TglSampai))]
    [InlineData(null, null, "INVALID", nameof(ListKasirShiftHistoryQuery.StatusShift))]
    public void Validator_WhenInvalidDateOrStatus_ShouldFailValidation(
        string? tglDari,
        string? tglSampai,
        string? statusShift,
        string expectedProperty)
    {
        var result = _validator.Validate(new ListKasirShiftHistoryQuery(tglDari, tglSampai, null, statusShift));
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == expectedProperty);
    }

    [Fact]
    public void Validator_WhenTglDariGreaterThanTglSampai_ShouldFailValidation()
    {
        var result = _validator.Validate(new ListKasirShiftHistoryQuery("2026-11-10", "2026-11-01"));
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("TglDari tidak boleh lebih besar dari TglSampai"));
    }
}
