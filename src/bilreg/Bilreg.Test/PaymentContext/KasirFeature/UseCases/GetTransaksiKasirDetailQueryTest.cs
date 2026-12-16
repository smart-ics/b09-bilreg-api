using Bilreg.Application.PaymentContext.KasirFeature;
using Bilreg.Domain.PaymentContext.KasirFeature;
using FluentAssertions;
using Moq;
using Xunit;

namespace Bilreg.Test.PaymentContext.KasirFeature.UseCases;

public class GetTransaksiKasirDetailQueryTest
{
    private readonly Mock<ITrsKasirRepo> _trsKasirRepoMock;
    private readonly Mock<ITrsKasirItemDal> _trsKasirItemDalMock;
    private readonly Mock<IKasirShiftRepo> _kasirShiftRepoMock;
    private readonly Mock<IKasirReceiptContextDal> _receiptContextDalMock;
    private readonly GetTransaksiKasirDetailHandler _sut;
    private readonly GetTransaksiKasirDetailValidator _validator;

    private static readonly DateTime FixedNow = new(2026, 11, 7, 9, 30, 0);

    public GetTransaksiKasirDetailQueryTest()
    {
        _trsKasirRepoMock = new Mock<ITrsKasirRepo>();
        _trsKasirItemDalMock = new Mock<ITrsKasirItemDal>();
        _kasirShiftRepoMock = new Mock<IKasirShiftRepo>();
        _receiptContextDalMock = new Mock<IKasirReceiptContextDal>();
        _receiptContextDalMock.Setup(x => x.GetNamaLoket(It.IsAny<string>())).Returns("Loket Kasir 01");
        _receiptContextDalMock.Setup(x => x.GetNamaShift(It.IsAny<string>())).Returns("Shift 1 - Pagi");
        _receiptContextDalMock.Setup(x => x.GetPenjaminName(It.IsAny<string>())).Returns("BPJS KESEHATAN");

        _sut = new GetTransaksiKasirDetailHandler(
            _trsKasirRepoMock.Object,
            _trsKasirItemDalMock.Object,
            _kasirShiftRepoMock.Object,
            _receiptContextDalMock.Object);
        _validator = new GetTransaksiKasirDetailValidator();
    }

    [Fact]
    public async Task GivenExistingTrsKasirId_WhenHandle_ThenReturnsCompleteDetailResponse()
    {
        // Arrange
        var pTunai = TrsKasirPaymentType.Create(KasirConst.MetodeBayarTunai, 150_000m, 50_000m);
        var pDebit = TrsKasirPaymentType.Create(KasirConst.MetodeBayarDebit, 200_000m, 0m, "12345678", "APPR001", "BCA");
        var model = TrsKasirModel.CreateTerimaKas(
            shiftId: "SH26000001",
            kasirId: "KASIR-01",
            regId: "RG26000001",
            pasienId: "RM0001",
            pasienName: "Budi Santoso",
            orderRef: "BL26000001",
            keterangan: "Pembayaran rawat jalan",
            totalNilai: 300_000m,
            payments: new[] { pTunai, pDebit },
            trsTime: FixedNow,
            kasirName: "Petugas Kasir 01");

        var expectedItems = new List<TrsKasirItemDto>
        {
            new("KI001", model.TrsKasirId, 1, "BL26000001", "RG26000001", "LAY01", "Konsultasi Dokter", 150_000m, 150_000m),
            new("KI002", model.TrsKasirId, 2, "BL26000002", "RG26000001", "LAY02", "Pemeriksaan Lab", 150_000m, 150_000m)
        };

        var shift = KasirShiftModel.OpenShift(
            kodeShift: "1",
            kasirId: "KASIR-01",
            loket: "LOKET-01",
            saldoAwal: 100_000m,
            openTime: FixedNow.AddHours(-1));

        _trsKasirRepoMock
            .Setup(x => x.GetKey(model.TrsKasirId))
            .Returns(model);

        _kasirShiftRepoMock
            .Setup(x => x.GetKey(model.ShiftId))
            .Returns(shift);

        _trsKasirItemDalMock
            .Setup(x => x.ListDataByTrsKasir(model.TrsKasirId))
            .Returns(expectedItems);

        var query = new GetTransaksiKasirDetailQuery(model.TrsKasirId);

        // Act
        var result = await _sut.Handle(query, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result!.TrsKasirId.Should().Be(model.TrsKasirId);
        result.TglTrs.Should().Be("2026-11-07");
        result.JamTrs.Should().Be("09:30:00");
        result.JenisTrs.Should().Be(KasirConst.JenisTrsTerima);
        result.ShiftId.Should().Be("SH26000001");
        result.KasirId.Should().Be("KASIR-01");
        result.RegId.Should().Be("RG26000001");
        result.PasienId.Should().Be("RM0001");
        result.PasienName.Should().Be("Budi Santoso");
        result.OrderRef.Should().Be("BL26000001");
        result.TotalNilai.Should().Be(300_000m);
        result.StatusTrs.Should().Be(KasirConst.StatusTrsBerhasil);
        result.IsVoid.Should().BeFalse();
        result.KodeShift.Should().Be("1");
        result.NamaShift.Should().Be("Shift 1 - Pagi");
        result.Loket.Should().Be("LOKET-01");
        result.NamaLoket.Should().Be("Loket Kasir 01");
        result.NamaKasir.Should().Be("Petugas Kasir 01");
        result.PenjaminName.Should().Be("BPJS KESEHATAN");

        result.Payments.Should().HaveCount(2);
        var pList = result.Payments.ToList();
        pList[0].MetodeBayar.Should().Be(KasirConst.MetodeBayarTunai);
        pList[0].NilaiBayar.Should().Be(150_000m);
        pList[0].NilaiKembalian.Should().Be(50_000m);
        pList[0].NilaiNetto.Should().Be(100_000m);

        pList[1].MetodeBayar.Should().Be(KasirConst.MetodeBayarDebit);
        pList[1].NilaiBayar.Should().Be(200_000m);
        pList[1].NomorKartu.Should().Be("12345678");
        pList[1].NomorReferensi.Should().Be("APPR001");
        pList[1].NamaBank.Should().Be("BCA");

        result.Items.Should().HaveCount(2);
        var itemList = result.Items.ToList();
        itemList[0].BillId.Should().Be("BL26000001");
        itemList[0].Keterangan.Should().Be("Konsultasi Dokter");
        itemList[0].NilaiBill.Should().Be(150_000m);
        itemList[0].NilaiBayar.Should().Be(150_000m);

        itemList[1].BillId.Should().Be("BL26000002");
        itemList[1].Keterangan.Should().Be("Pemeriksaan Lab");
        itemList[1].NilaiBill.Should().Be(150_000m);
        itemList[1].NilaiBayar.Should().Be(150_000m);

        _trsKasirItemDalMock.Verify(x => x.ListDataByTrsKasir(model.TrsKasirId), Times.Once);
    }

    [Fact]
    public async Task GivenExistingTrsKasirIdWithNullItems_WhenHandle_ThenReturnsEmptyItems()
    {
        // Arrange
        var pTunai = TrsKasirPaymentType.Create(KasirConst.MetodeBayarTunai, 100_000m, 0m);
        var model = TrsKasirModel.CreateTerimaKas(
            shiftId: "SH26000001",
            kasirId: "KASIR-01",
            regId: "RG26000001",
            pasienId: "RM0001",
            pasienName: "Budi Santoso",
            orderRef: "BL26000001",
            keterangan: "Pembayaran rawat jalan",
            totalNilai: 100_000m,
            payments: new[] { pTunai },
            trsTime: FixedNow);

        _trsKasirRepoMock
            .Setup(x => x.GetKey(model.TrsKasirId))
            .Returns(model);

        _trsKasirItemDalMock
            .Setup(x => x.ListDataByTrsKasir(model.TrsKasirId))
            .Returns((IEnumerable<TrsKasirItemDto>?)null!);

        var query = new GetTransaksiKasirDetailQuery(model.TrsKasirId);

        // Act
        var result = await _sut.Handle(query, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result!.Items.Should().NotBeNull().And.BeEmpty();
        _trsKasirItemDalMock.Verify(x => x.ListDataByTrsKasir(model.TrsKasirId), Times.Once);
    }

    [Fact]
    public async Task GivenNonExistentTrsKasirId_WhenHandle_ThenReturnsNull()
    {
        // Arrange
        _trsKasirRepoMock
            .Setup(x => x.GetKey("DX99999999"))
            .Returns((TrsKasirModel?)null);

        var query = new GetTransaksiKasirDetailQuery("DX99999999");

        // Act
        var result = await _sut.Handle(query, CancellationToken.None);

        // Assert
        result.Should().BeNull();
        _trsKasirItemDalMock.Verify(x => x.ListDataByTrsKasir(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void GivenValidQuery_WhenValidate_ThenPasses()
    {
        var query = new GetTransaksiKasirDetailQuery("DX26000001");
        var result = _validator.Validate(query);
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void GivenEmptyTrsKasirId_WhenValidate_ThenFails(string? id)
    {
        var query = new GetTransaksiKasirDetailQuery(id!);
        var result = _validator.Validate(query);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "TrsKasirId");
    }
}
