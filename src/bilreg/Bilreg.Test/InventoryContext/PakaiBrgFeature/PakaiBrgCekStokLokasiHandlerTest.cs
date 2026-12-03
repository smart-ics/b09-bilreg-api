using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.InventoryContext.PakaiBrgFeature.UseCases;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.BrgContext.KlasifikasiFeature;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.InventoryContext.PakaiBrgFeature;

public class PakaiBrgCekStokLokasiHandlerTest
{
    private readonly Mock<ILegacyStockReadPort> _legacyStockReadPortMock = new();
    private readonly Mock<IBrgRepo> _brgRepoMock = new();
    private readonly PakaiBrgCekStokLokasiHandler _sut;

    public PakaiBrgCekStokLokasiHandlerTest()
    {
        _sut = new PakaiBrgCekStokLokasiHandler(
            _legacyStockReadPortMock.Object,
            _brgRepoMock.Object);
    }

    private static IBrg CreateSampleBrg(string brgId, string satuanKecilId, string satuanKecilName)
    {
        return BarangModel.Create(
            brgId,
            $"Barang {brgId}",
            true,
            string.Empty,
            GroupRekType.Default.ToReff(),
            GroupRekDkType.Default,
            PabrikType.Default.ToReff(),
            new SatuanType(satuanKecilId, satuanKecilName),
            new SatuanType(satuanKecilId, satuanKecilName),
            1);
    }

    private static LegacyStockBalanceReadModel CreateBalance(string brgId, string layananId, decimal qtySisa, string batch)
    {
        return new LegacyStockBalanceReadModel(
            $"STK-{batch}",
            brgId,
            $"BM-{batch}",
            layananId,
            new DateTime(2027, 12, 31),
            batch,
            qtySisa,
            1000m,
            new DateTime(2026, 1, 1));
    }

    [Fact]
    public async Task Handle_WhenMultiBatchStockExists_SumsPositiveQtySisaAndReturnsSatuanKecil()
    {
        // Arrange
        const string layananId = "LYN-01";
        const string brgId = "BRG-01";
        var query = new PakaiBrgCekStokLokasiQuery(layananId, [brgId]);

        _legacyStockReadPortMock
            .Setup(x => x.ListBalancesAtLocation(brgId, layananId))
            .Returns([
                CreateBalance(brgId, layananId, 3m, "B1"),
                CreateBalance(brgId, layananId, 4.5m, "B2"),
                CreateBalance(brgId, layananId, 0m, "B3")
            ]);

        _brgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == brgId)))
            .Returns(MayBe.From(CreateSampleBrg(brgId, "PCS", "Pcs")));

        // Act
        var result = await _sut.Handle(query, CancellationToken.None);

        // Assert
        result.Should().HaveCount(1);
        var item = result[0];
        item.BrgId.Should().Be(brgId);
        item.TotalStok.Should().Be(7.5m);
        item.SatuanKecilId.Should().Be("PCS");
        item.SatuanKecilName.Should().Be("Pcs");
    }

    [Fact]
    public async Task Handle_WhenNoStockRowsAtLocation_ReturnsZeroTotalStok()
    {
        // Arrange
        const string layananId = "LYN-01";
        const string brgId = "BRG-EMPTY";
        var query = new PakaiBrgCekStokLokasiQuery(layananId, [brgId]);

        _legacyStockReadPortMock
            .Setup(x => x.ListBalancesAtLocation(brgId, layananId))
            .Returns([]);

        _brgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == brgId)))
            .Returns(MayBe.From(CreateSampleBrg(brgId, "BTL", "Botol")));

        // Act
        var result = await _sut.Handle(query, CancellationToken.None);

        // Assert
        result.Should().HaveCount(1);
        var item = result[0];
        item.BrgId.Should().Be(brgId);
        item.TotalStok.Should().Be(0m);
        item.SatuanKecilId.Should().Be("BTL");
        item.SatuanKecilName.Should().Be("Botol");
    }

    [Fact]
    public async Task Handle_WhenDuplicateBrgIdsProvided_DeduplicatesCaseInsensitively()
    {
        // Arrange
        const string layananId = "LYN-01";
        var query = new PakaiBrgCekStokLokasiQuery(layananId, ["BRG-01", " brg-01 ", "BRG-02", "BRG-01"]);

        _legacyStockReadPortMock
            .Setup(x => x.ListBalancesAtLocation("BRG-01", layananId))
            .Returns([CreateBalance("BRG-01", layananId, 5m, "B1")]);
        _legacyStockReadPortMock
            .Setup(x => x.ListBalancesAtLocation("BRG-02", layananId))
            .Returns([]);

        _brgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "BRG-01")))
            .Returns(MayBe.From(CreateSampleBrg("BRG-01", "PCS", "Pcs")));
        _brgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "BRG-02")))
            .Returns(MayBe<IBrg>.None);

        // Act
        var result = await _sut.Handle(query, CancellationToken.None);

        // Assert
        result.Should().HaveCount(2);
        result[0].BrgId.Should().Be("BRG-01");
        result[0].TotalStok.Should().Be(5m);
        result[1].BrgId.Should().Be("BRG-02");
        result[1].TotalStok.Should().Be(0m);
        result[1].SatuanKecilId.Should().BeEmpty();
        result[1].SatuanKecilName.Should().BeEmpty();

        _legacyStockReadPortMock.Verify(x => x.ListBalancesAtLocation("BRG-01", layananId), Times.Once);
        _brgRepoMock.Verify(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "BRG-01")), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenBrgIdsEmpty_ReturnsEmptyList()
    {
        // Arrange
        var query = new PakaiBrgCekStokLokasiQuery("LYN-01", []);

        // Act
        var result = await _sut.Handle(query, CancellationToken.None);

        // Assert
        result.Should().BeEmpty();
        _legacyStockReadPortMock.Verify(
            x => x.ListBalancesAtLocation(It.IsAny<string>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_WhenLayananIdEmpty_ThrowsArgumentException()
    {
        // Arrange
        var query = new PakaiBrgCekStokLokasiQuery("", ["BRG-01"]);

        // Act
        var act = () => _sut.Handle(query, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>();
    }
}
