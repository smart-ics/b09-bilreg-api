using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.ChargeContext.TindakanFeature.UseCases;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using FluentAssertions;
using Moq;
using Xunit;

namespace Bilreg.Test.ChargeContext.TindakanFeature;

public class TdkListTindakanJualHandlerTest
{
    private readonly Mock<ITindakanRepo> _tdkRepoMock = new();
    private readonly TdkListTindakanJualHandler _sut;

    public TdkListTindakanJualHandlerTest()
    {
        _sut = new TdkListTindakanJualHandler(_tdkRepoMock.Object);
    }

    private static TindakanJualView CreateTestJualView(string transaksiId = "TRX-001", int qty = 1)
        => new(
            transaksiId,
            new DateTime(2026, 10, 16, 8, 30, 0),
            "ORD-001",
            new RegReff("REG-01", "MED-01", "Pasien A"),
            new LayananReff("LYN-01", "Poli Umum"),
            "TDK-01",
            "Pemeriksaan Dokter",
            qty,
            150000m * qty,
            "Tindakan");

    [Fact]
    public async Task Handle_WhenJualViewHasQty_MapsQtyIntoResponse()
    {
        // Arrange
        var query = new TdkListTindakanJualQuery("REG-01");
        var jualView = CreateTestJualView(qty: 3);

        _tdkRepoMock.Setup(x => x.ListDataTdkJual(It.IsAny<IRegKey>()))
            .Returns([jualView]);

        // Act
        var result = await _sut.Handle(query, CancellationToken.None);

        // Assert
        var response = result.Should().ContainSingle().Subject;
        response.TransaksiId.Should().Be("TRX-001");
        response.Qty.Should().Be(3);
        response.Qty.Should().NotBe(0);
        response.OrderTdkId.Should().Be("ORD-001");
    }

    [Fact]
    public async Task Handle_WhenJualViewHasQtyGreaterThanTinyIntRange_DoesNotTruncateQty()
    {
        // Arrange
        var query = new TdkListTindakanJualQuery("REG-01");
        var jualView = CreateTestJualView(qty: 300);

        _tdkRepoMock.Setup(x => x.ListDataTdkJual(It.IsAny<IRegKey>()))
            .Returns([jualView]);

        // Act
        var result = await _sut.Handle(query, CancellationToken.None);

        // Assert
        var response = result.Should().ContainSingle().Subject;
        response.Qty.Should().Be(300);
    }

    [Fact]
    public async Task Handle_WhenJualViewHasDefaultQty_ResponseQtyIsAtLeastOne()
    {
        // Arrange
        var query = new TdkListTindakanJualQuery("REG-01");
        var jualView = CreateTestJualView(qty: 1);

        _tdkRepoMock.Setup(x => x.ListDataTdkJual(It.IsAny<IRegKey>()))
            .Returns([jualView]);

        // Act
        var result = await _sut.Handle(query, CancellationToken.None);

        // Assert
        var response = result.Should().ContainSingle().Subject;
        response.Qty.Should().Be(1);
    }

    [Fact]
    public async Task Handle_WhenJualViewHasPastDateAndPakaiBedId_MapsTimestampPakaiBedIdAndLayananId()
    {
        // Arrange
        var query = new TdkListTindakanJualQuery("REG-01");
        var pastDate = new DateTime(2026, 10, 10, 11, 45, 30);
        var jualView = new TindakanJualView(
            "TRX-PAST-01",
            pastDate,
            "ORD-001",
            new RegReff("REG-01", "MED-01", "Pasien A"),
            new LayananReff("RI001", "Bangsal Melati"),
            "TDK-01",
            "Visite Dokter",
            1,
            150000m,
            "TINDAKAN",
            "PKB-001");

        _tdkRepoMock.Setup(x => x.ListDataTdkJual(It.IsAny<IRegKey>()))
            .Returns([jualView]);

        // Act
        var result = await _sut.Handle(query, CancellationToken.None);

        // Assert
        var response = result.Should().ContainSingle().Subject;
        response.TransaksiId.Should().Be("TRX-PAST-01");
        response.TransaksiDate.Should().Be("2026-10-10 11:45:30");
        response.PakaiBedId.Should().Be("PKB-001");
        response.Layanan.LayananId.Should().Be("RI001");
    }

    [Fact]
    public async Task Handle_WhenJualViewHasPastDateAndHistoricalEmptyPakaiBedId_ReturnsPastItemWithTimestamp()
    {
        // Arrange
        var query = new TdkListTindakanJualQuery("REG-01");
        var pastDateWithBed = new DateTime(2026, 10, 10, 11, 45, 30);
        var pastDateHistorical = new DateTime(2026, 10, 11, 8, 15, 0);

        var itemWithBed = new TindakanJualView(
            "TRX-PAST-01",
            pastDateWithBed,
            "ORD-001",
            new RegReff("REG-01", "MED-01", "Pasien A"),
            new LayananReff("RI001", "Bangsal Melati"),
            "TDK-01",
            "Visite Dokter",
            1,
            150000m,
            "TINDAKAN",
            "PKB-001");

        var historicalItem = new TindakanJualView(
            "TRX-HIST-02",
            pastDateHistorical,
            "ORD-002",
            new RegReff("REG-01", "MED-01", "Pasien A"),
            new LayananReff("RI001", "Bangsal Melati"),
            "TDK-02",
            "Injeksi Antibiotik",
            1,
            75000m,
            "TINDAKAN",
            "");

        _tdkRepoMock.Setup(x => x.ListDataTdkJual(It.IsAny<IRegKey>()))
            .Returns([itemWithBed, historicalItem]);

        // Act
        var result = await _sut.Handle(query, CancellationToken.None);

        // Assert
        var items = result.ToList();
        items.Should().HaveCount(2);
        items[0].TransaksiId.Should().Be("TRX-PAST-01");
        items[0].TransaksiDate.Should().Be("2026-10-10 11:45:30");
        items[0].PakaiBedId.Should().Be("PKB-001");
        items[1].TransaksiId.Should().Be("TRX-HIST-02");
        items[1].TransaksiDate.Should().Be("2026-10-11 08:15:00");
        items[1].PakaiBedId.Should().BeEmpty();
        items[1].Layanan.LayananId.Should().Be("RI001");
    }
}
