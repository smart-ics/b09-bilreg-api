using Bilreg.Application.PaymentContext.KasirFeature;
using Bilreg.Domain.PaymentContext.KasirFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Moq;
using Xunit;

namespace Bilreg.Test.PaymentContext.KasirFeature.UseCases;

public class GetKasirShiftClosingReportQueryTest
{
    private readonly Mock<IKasirShiftRepo> _kasirShiftRepoMock;
    private readonly Mock<ITrsKasirRepo> _trsKasirRepoMock;
    private readonly Mock<IKasirReceiptContextDal> _receiptContextDalMock;
    private readonly GetKasirShiftClosingReportHandler _sut;
    private readonly GetKasirShiftClosingReportValidator _validator;

    private static readonly DateTime OpenTime = new(2026, 11, 7, 7, 0, 0);

    public GetKasirShiftClosingReportQueryTest()
    {
        _kasirShiftRepoMock = new Mock<IKasirShiftRepo>();
        _trsKasirRepoMock = new Mock<ITrsKasirRepo>();
        _receiptContextDalMock = new Mock<IKasirReceiptContextDal>();
        _sut = new GetKasirShiftClosingReportHandler(
            _kasirShiftRepoMock.Object,
            _trsKasirRepoMock.Object,
            _receiptContextDalMock.Object);
        _validator = new GetKasirShiftClosingReportValidator();
    }

    [Fact]
    public async Task GivenClosedShiftWithTransactions_WhenHandle_ThenReturnsCompleteClosingReport()
    {
        // Arrange
        var audit = new AuditTrailType(
            new AuditInfoType("KASIR-01", "2026-11-07", "07:00:00"),
            new AuditInfoType("SPV-01", "2026-11-07", "14:00:00"),
            new AuditInfoType(string.Empty, "3000-01-01", "00:00:00"));

        var shift = new KasirShiftModel(
            shiftId: "SH00000010",
            tglShift: "2026-11-07",
            kodeShift: "1",
            kasirId: "KASIR-01",
            loket: "LOKET-01",
            tglJamBuka: "2026-11-07 07:00:00",
            saldoAwal: 100_000m,
            tglJamTutup: "2026-11-07 14:00:00",
            saldoAkhirFisik: 170_000m,
            totalTerimaSistem: 100_000m,
            totalKeluarSistem: 20_000m,
            statusShift: KasirConst.StatusShiftTutup,
            audit: audit,
            noLapKas: "LK26110010",
            isLapKasKosong: false,
            keteranganSelisih: "Kurang receh 10rb",
            supervisorId: "SPV-01",
            lastVoidedLapKas: "LK26110009",
            tglVoid: "2026-11-07",
            jamVoid: "13:00:00",
            petugasVoid: "SPV-01",
            alasanVoid: "Reopen sebelumnya",
            kasirName: "Budi Kasir");

        var trsTunai = TrsKasirModel.CreateTerimaKas(
            shift.ShiftId, "KASIR-01", "REG01", "P01", "Pasien A", "ORD01", "Bayar Tunai", 100_000m,
            new[] { TrsKasirPaymentType.Create(KasirConst.MetodeBayarTunai, 100_000m, 0m) }, OpenTime.AddHours(1));

        var trsQris = TrsKasirModel.CreateTerimaKas(
            shift.ShiftId, "KASIR-01", "REG02", "P02", "Pasien B", "ORD02", "Bayar QRIS", 75_000m,
            new[] { TrsKasirPaymentType.Create(KasirConst.MetodeBayarQris, 75_000m, 0m) }, OpenTime.AddHours(3));

        var trsKeluarTunai = TrsKasirModel.CreateKeluarKas(
            shift.ShiftId, "KASIR-01", "REG03", "P03", "Pasien C", "ORD03", "Refund", 20_000m,
            new[] { TrsKasirPaymentType.Create(KasirConst.MetodeBayarTunai, 20_000m, 0m) }, OpenTime.AddHours(2));

        var trsVoid = TrsKasirModel.CreateTerimaKas(
            shift.ShiftId, "KASIR-01", "REG04", "P04", "Pasien D", "ORD04", "Voided", 50_000m,
            new[] { TrsKasirPaymentType.Create(KasirConst.MetodeBayarDebit, 50_000m, 0m) }, OpenTime.AddHours(4));
        trsVoid.Void("KASIR-01", "Batal", OpenTime.AddHours(4).AddMinutes(5));

        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);
        _trsKasirRepoMock.Setup(x => x.ListByShift(shift.ShiftId)).Returns(new[] { trsTunai, trsKeluarTunai, trsQris, trsVoid });
        _receiptContextDalMock.Setup(x => x.GetNamaLoket("LOKET-01")).Returns("Loket Rawat Jalan");
        _receiptContextDalMock.Setup(x => x.GetNamaShift("1")).Returns("Shift Pagi");
        _receiptContextDalMock.Setup(x => x.GetRegContexts(It.IsAny<IEnumerable<string>>()))
            .Returns(new Dictionary<string, KasirRegContextDto>(StringComparer.OrdinalIgnoreCase)
            {
                ["REG01"] = new("REG01", "Poli Umum", "UMUM/MANDIRI"),
                ["REG02"] = new("REG02", "Poli Gigi", "BPJS KESEHATAN"),
                ["REG03"] = new("REG03", "IGD", "ASURANSI"),
                ["REG04"] = new("REG04", "Poli Anak", "UMUM/MANDIRI"),
            });

        // Act
        var response = await _sut.Handle(new GetKasirShiftClosingReportQuery(shift.ShiftId), CancellationToken.None);

        // Assert
        response.ShiftId.Should().Be("SH00000010");
        response.StatusShift.Should().Be(KasirConst.StatusShiftTutup);
        response.NoLapKas.Should().Be("LK26110010");
        response.IsLapKasKosong.Should().BeFalse();
        response.KeteranganSelisih.Should().Be("Kurang receh 10rb");
        response.SupervisorId.Should().Be("SPV-01");
        response.LastVoidedLapKas.Should().Be("LK26110009");
        response.TglVoid.Should().Be("2026-11-07");
        response.JamVoid.Should().Be("13:00:00");
        response.PetugasVoid.Should().Be("SPV-01");
        response.AlasanVoid.Should().Be("Reopen sebelumnya");
        response.NamaKasir.Should().Be("Budi Kasir");
        response.NamaLoket.Should().Be("Loket Rawat Jalan");
        response.NamaShift.Should().Be("Shift Pagi");

        response.SaldoAwal.Should().Be(100_000m);
        response.TotalTerimaSistem.Should().Be(100_000m);
        response.TotalKeluarSistem.Should().Be(20_000m);
        response.SaldoAkhirSistem.Should().Be(180_000m);
        response.SaldoAkhirFisik.Should().Be(170_000m);
        response.SelisihKas.Should().Be(-10_000m);

        response.RingkasanMetodeBayar.Should().HaveCount(KasirConst.AllowedMetodeBayar.Length);
        response.RingkasanMetodeBayar.Single(x => x.MetodeBayar == KasirConst.MetodeBayarTunai)
            .Should().Be(new KasirPaymentMethodSummaryDto(KasirConst.MetodeBayarTunai, 100_000m, 1, 20_000m, 1));
        response.RingkasanMetodeBayar.Single(x => x.MetodeBayar == KasirConst.MetodeBayarQris)
            .Should().Be(new KasirPaymentMethodSummaryDto(KasirConst.MetodeBayarQris, 75_000m, 1, 0m, 0));
        response.RingkasanMetodeBayar.Single(x => x.MetodeBayar == KasirConst.MetodeBayarDebit)
            .Should().Be(new KasirPaymentMethodSummaryDto(KasirConst.MetodeBayarDebit, 0m, 0, 0m, 0));

        response.DaftarTransaksi.Should().HaveCount(4);
        response.DaftarTransaksi[0].TrsKasirId.Should().Be(trsTunai.TrsKasirId);
        response.DaftarTransaksi[0].LayananName.Should().Be("Poli Umum");
        response.DaftarTransaksi[0].TipeJaminanName.Should().Be("UMUM/MANDIRI");
        response.DaftarTransaksi[1].TrsKasirId.Should().Be(trsKeluarTunai.TrsKasirId);
        response.DaftarTransaksi[1].LayananName.Should().Be("IGD");
        response.DaftarTransaksi[1].TipeJaminanName.Should().Be("ASURANSI");
        response.DaftarTransaksi[2].TrsKasirId.Should().Be(trsQris.TrsKasirId);
        response.DaftarTransaksi[2].LayananName.Should().Be("Poli Gigi");
        response.DaftarTransaksi[2].TipeJaminanName.Should().Be("BPJS KESEHATAN");
        response.DaftarTransaksi[3].TrsKasirId.Should().Be(trsVoid.TrsKasirId);
        response.DaftarTransaksi[3].LayananName.Should().Be("Poli Anak");
        response.DaftarTransaksi[3].TipeJaminanName.Should().Be("UMUM/MANDIRI");

        _receiptContextDalMock.Verify(x => x.GetRegContexts(It.IsAny<IEnumerable<string>>()), Times.Once);
    }

    [Fact]
    public async Task GivenOpenShift_WhenHandle_ThenComputesTunaiTotalsDynamicallyFromTransactions()
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift("1", "KASIR-01", "LOKET-01", 200_000m, OpenTime);
        var trsTunai = TrsKasirModel.CreateTerimaKas(
            shift.ShiftId, "KASIR-01", "REG01", "P01", "Pasien A", "ORD01", "Bayar Tunai", 125_000m,
            new[] { TrsKasirPaymentType.Create(KasirConst.MetodeBayarTunai, 125_000m, 0m) }, OpenTime.AddHours(1));

        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);
        _trsKasirRepoMock.Setup(x => x.ListByShift(shift.ShiftId)).Returns(new[] { trsTunai });

        // Act
        var response = await _sut.Handle(new GetKasirShiftClosingReportQuery(shift.ShiftId), CancellationToken.None);

        // Assert
        response.StatusShift.Should().Be(KasirConst.StatusShiftBuka);
        response.TotalTerimaSistem.Should().Be(125_000m);
        response.TotalKeluarSistem.Should().Be(0m);
        response.SaldoAkhirSistem.Should().Be(325_000m);
        response.NamaKasir.Should().Be("KASIR-01");
    }

    [Fact]
    public async Task GivenEmptyKasirNameAndNullReceiptContextDal_WhenHandle_ThenFallsBackToKasirIdAndEmptyNames()
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift("2", "KASIR-99", "LOKET-IGD", 150_000m, OpenTime, kasirName: "   ");
        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);
        _trsKasirRepoMock.Setup(x => x.ListByShift(shift.ShiftId)).Returns(Array.Empty<TrsKasirModel>());

        var sutWithoutDal = new GetKasirShiftClosingReportHandler(
            _kasirShiftRepoMock.Object,
            _trsKasirRepoMock.Object);

        // Act
        var response = await sutWithoutDal.Handle(new GetKasirShiftClosingReportQuery(shift.ShiftId), CancellationToken.None);

        // Assert
        response.NamaKasir.Should().Be("KASIR-99");
        response.NamaLoket.Should().BeEmpty();
        response.NamaShift.Should().BeEmpty();
    }

    [Fact]
    public async Task GivenTransactionsWithRegContexts_WhenHandle_ThenEnrichesInSingleBatchWithFallbacks()
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift("1", "KASIR-01", "LOKET-01", 100_000m, OpenTime);
        var trs1 = TrsKasirModel.CreateTerimaKas(
            shift.ShiftId, "KASIR-01", "REG01", "P01", "Pasien A", "ORD01", "Bayar 1", 50_000m,
            new[] { TrsKasirPaymentType.Create(KasirConst.MetodeBayarTunai, 50_000m, 0m) }, OpenTime.AddMinutes(10));
        var trs2 = TrsKasirModel.CreateTerimaKas(
            shift.ShiftId, "KASIR-01", "REG01", "P01", "Pasien A", "ORD02", "Bayar 2", 25_000m,
            new[] { TrsKasirPaymentType.Create(KasirConst.MetodeBayarTunai, 25_000m, 0m) }, OpenTime.AddMinutes(20));
        var trsMissingReg = TrsKasirModel.CreateTerimaKas(
            shift.ShiftId, "KASIR-01", "REG_NOT_FOUND", "P02", "Pasien B", "ORD03", "Bayar 3", 30_000m,
            new[] { TrsKasirPaymentType.Create(KasirConst.MetodeBayarTunai, 30_000m, 0m) }, OpenTime.AddMinutes(30));
        var trsEmptyReg = TrsKasirModel.CreateTerimaKas(
            shift.ShiftId, "KASIR-01", "   ", "P03", "Pasien C", "ORD04", "Bayar 4", 15_000m,
            new[] { TrsKasirPaymentType.Create(KasirConst.MetodeBayarTunai, 15_000m, 0m) }, OpenTime.AddMinutes(40));

        IEnumerable<string>? capturedRegIds = null;
        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);
        _trsKasirRepoMock.Setup(x => x.ListByShift(shift.ShiftId))
            .Returns(new[] { trsEmptyReg, trs2, trsMissingReg, trs1 });
        _receiptContextDalMock
            .Setup(x => x.GetRegContexts(It.IsAny<IEnumerable<string>>()))
            .Callback<IEnumerable<string>>(ids => capturedRegIds = ids.ToList())
            .Returns(new Dictionary<string, KasirRegContextDto>(StringComparer.OrdinalIgnoreCase)
            {
                ["REG01"] = new("REG01", "Poli Penyakit Dalam", "BPJS KESEHATAN")
            });

        // Act
        var response = await _sut.Handle(new GetKasirShiftClosingReportQuery(shift.ShiftId), CancellationToken.None);

        // Assert
        capturedRegIds.Should().BeEquivalentTo(new[] { "REG01", "REG_NOT_FOUND" });
        _receiptContextDalMock.Verify(x => x.GetRegContexts(It.IsAny<IEnumerable<string>>()), Times.Once);

        response.DaftarTransaksi.Should().HaveCount(4);
        response.DaftarTransaksi[0].TrsKasirId.Should().Be(trs1.TrsKasirId);
        response.DaftarTransaksi[0].LayananName.Should().Be("Poli Penyakit Dalam");
        response.DaftarTransaksi[0].TipeJaminanName.Should().Be("BPJS KESEHATAN");

        response.DaftarTransaksi[1].TrsKasirId.Should().Be(trs2.TrsKasirId);
        response.DaftarTransaksi[1].LayananName.Should().Be("Poli Penyakit Dalam");
        response.DaftarTransaksi[1].TipeJaminanName.Should().Be("BPJS KESEHATAN");

        response.DaftarTransaksi[2].TrsKasirId.Should().Be(trsMissingReg.TrsKasirId);
        response.DaftarTransaksi[2].LayananName.Should().BeEmpty();
        response.DaftarTransaksi[2].TipeJaminanName.Should().BeEmpty();

        response.DaftarTransaksi[3].TrsKasirId.Should().Be(trsEmptyReg.TrsKasirId);
        response.DaftarTransaksi[3].LayananName.Should().BeEmpty();
        response.DaftarTransaksi[3].TipeJaminanName.Should().BeEmpty();
    }

    [Fact]
    public async Task GivenSameTimestampAndNullReceiptContextDal_WhenHandle_ThenOrdersByTrsKasirIdAscWithEmptyContext()
    {
        // Arrange
        var shift = KasirShiftModel.OpenShift("1", "KASIR-01", "LOKET-01", 100_000m, OpenTime);
        var sameTime = OpenTime.AddHours(1);
        var trsA = TrsKasirModel.CreateTerimaKas(
            shift.ShiftId, "KASIR-01", "REG01", "P01", "Pasien A", "ORD01", "Bayar A", 10_000m,
            new[] { TrsKasirPaymentType.Create(KasirConst.MetodeBayarTunai, 10_000m, 0m) }, sameTime);
        var trsB = TrsKasirModel.CreateTerimaKas(
            shift.ShiftId, "KASIR-01", "REG02", "P02", "Pasien B", "ORD02", "Bayar B", 20_000m,
            new[] { TrsKasirPaymentType.Create(KasirConst.MetodeBayarTunai, 20_000m, 0m) }, sameTime);

        var expectedFirstId = string.CompareOrdinal(trsA.TrsKasirId, trsB.TrsKasirId) <= 0 ? trsA.TrsKasirId : trsB.TrsKasirId;
        var expectedSecondId = expectedFirstId == trsA.TrsKasirId ? trsB.TrsKasirId : trsA.TrsKasirId;

        _kasirShiftRepoMock.Setup(x => x.GetKey(shift.ShiftId)).Returns(shift);
        _trsKasirRepoMock.Setup(x => x.ListByShift(shift.ShiftId)).Returns(new[] { trsB, trsA });

        var sutWithoutDal = new GetKasirShiftClosingReportHandler(
            _kasirShiftRepoMock.Object,
            _trsKasirRepoMock.Object);

        // Act
        var response = await sutWithoutDal.Handle(new GetKasirShiftClosingReportQuery(shift.ShiftId), CancellationToken.None);

        // Assert
        response.DaftarTransaksi.Should().HaveCount(2);
        response.DaftarTransaksi[0].TrsKasirId.Should().Be(expectedFirstId);
        response.DaftarTransaksi[1].TrsKasirId.Should().Be(expectedSecondId);
        response.DaftarTransaksi.Should().OnlyContain(x => x.LayananName == "" && x.TipeJaminanName == "");
    }

    [Fact]
    public async Task GivenShiftNotFound_WhenHandle_ThenThrowsKeyNotFoundException()
    {
        // Arrange
        _kasirShiftRepoMock.Setup(x => x.GetKey("SH_MISSING")).Returns((KasirShiftModel?)null);

        // Act
        var act = () => _sut.Handle(new GetKasirShiftClosingReportQuery("SH_MISSING"), CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("*tidak ditemukan*");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GivenEmptyShiftId_WhenHandle_ThenThrowsArgumentException(string shiftId)
    {
        // Act
        var act = () => _sut.Handle(new GetKasirShiftClosingReportQuery(shiftId), CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public void Validator_WhenValidShiftId_ShouldPassValidation()
    {
        var result = _validator.Validate(new GetKasirShiftClosingReportQuery("SH00000001"));
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validator_WhenEmptyShiftId_ShouldFailValidation(string shiftId)
    {
        var result = _validator.Validate(new GetKasirShiftClosingReportQuery(shiftId));
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetKasirShiftClosingReportQuery.ShiftId));
    }
}
