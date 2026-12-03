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
    private readonly ListKasirShiftHistoryHandler _sut;
    private readonly ListKasirShiftHistoryValidator _validator;

    public ListKasirShiftHistoryQueryTest()
    {
        _kasirShiftRepoMock = new Mock<IKasirShiftRepo>();
        _sut = new ListKasirShiftHistoryHandler(_kasirShiftRepoMock.Object);
        _validator = new ListKasirShiftHistoryValidator();
    }

    private static KasirShiftModel CreateShift(
        string shiftId,
        string tglShift,
        string tglJamBuka,
        string kasirId,
        string statusShift,
        string noLapKas = "")
    {
        var audit = new AuditTrailType(
            new AuditInfoType(kasirId, tglShift, "07:00:00"),
            new AuditInfoType(kasirId, tglShift, "07:00:00"),
            new AuditInfoType(string.Empty, "3000-01-01", "00:00:00"));

        return new KasirShiftModel(
            shiftId: shiftId,
            tglShift: tglShift,
            kodeShift: "1",
            kasirId: kasirId,
            loket: "LOKET-1",
            tglJamBuka: tglJamBuka,
            saldoAwal: 100_000m,
            tglJamTutup: statusShift == KasirConst.StatusShiftTutup ? $"{tglShift} 14:00:00" : "3000-01-01 00:00:00",
            saldoAkhirFisik: statusShift == KasirConst.StatusShiftTutup ? 100_000m : 0m,
            totalTerimaSistem: 0m,
            totalKeluarSistem: 0m,
            statusShift: statusShift,
            audit: audit,
            noLapKas: noLapKas);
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
