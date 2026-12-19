using Bilreg.Application.InventoryContext.LogistikMedisFeature;
using Bilreg.Application.InventoryContext.LogistikMedisFeature.UseCases;
using FluentAssertions;
using Moq;
using Xunit;

namespace Bilreg.Test.InventoryContext.LogistikMedisFeature;

public class LogistikMedisStokKanvasQueryTest
{
    private readonly Mock<ILogistikMedisBffDal> _bffDalMock = new();

    private LogistikMedisStokKanvasHandler CreateSut() => new(_bffDalMock.Object);

    [Fact]
    public async Task Handle_MergesBatchesFefoBufferStokPendingAndIncoming()
    {
        // ARRANGE
        _bffDalMock.Setup(x => x.ListStokBatch("LY01")).Returns(
        [
            new LogistikMedisStokBatchRowDto("BRG01", "Paracetamol 500mg", "TAB", "Tablet", "OBT", "B-2028", "2028-03-01", 250m, 40m),
            new LogistikMedisStokBatchRowDto("BRG01", "Paracetamol 500mg", "TAB", "Tablet", "OBT", "B-2026", "2026-12-15", 200m, 15m),
        ]);
        _bffDalMock.Setup(x => x.ListBarangLayanan("LY01")).Returns(
        [
            new LogistikMedisBarangLayananRowDto("BRG01", "Paracetamol 500mg", "TAB", "Tablet", "OBT", 30m, 100m, "R1", "Rak A"),
        ]);
        _bffDalMock.Setup(x => x.ListPendingOrderQty("LY01")).Returns(
        [
            new LogistikMedisAggQtyRowDto("BRG01", "Paracetamol 500mg", "TAB", "Tablet", "OBT", 50m),
        ]);
        _bffDalMock.Setup(x => x.ListIncomingMutasiQty("LY01")).Returns(
        [
            new LogistikMedisAggQtyRowDto("BRG01", "Paracetamol 500mg", "TAB", "Tablet", "OBT", 25m),
        ]);

        var sut = CreateSut();

        // ACT
        var result = (await sut.Handle(new LogistikMedisStokKanvasQuery("LY01"), CancellationToken.None)).ToList();

        // ASSERT
        result.Should().HaveCount(1);
        var item = result[0];
        item.BrgId.Should().Be("BRG01");
        item.BrgName.Should().Be("Paracetamol 500mg");
        item.TotalStok.Should().Be(55m);
        item.SatuanId.Should().Be("TAB");
        item.SatuanName.Should().Be("Tablet");
        item.GroupRekDkId.Should().Be("OBT");
        item.HppDefault.Should().Be(200m);
        item.MinStok.Should().Be(30m);
        item.MaxStok.Should().Be(100m);
        item.NearestTglEd.Should().Be("2026-12-15");
        item.PendingRequestQty.Should().Be(50m);
        item.IncomingMutasiQty.Should().Be(25m);

        item.Batches.Should().HaveCount(2);
        item.Batches[0].NoBatch.Should().Be("B-2026");
        item.Batches[0].TglEd.Should().Be("2026-12-15");
        item.Batches[1].NoBatch.Should().Be("B-2028");
        item.Batches[1].TglEd.Should().Be("2028-03-01");
    }

    [Fact]
    public async Task Handle_IncludesZeroStockItemsFromBarangLayananPendingAndIncoming()
    {
        // ARRANGE
        _bffDalMock.Setup(x => x.ListStokBatch("LY01")).Returns([]);
        _bffDalMock.Setup(x => x.ListBarangLayanan("LY01")).Returns(
        [
            new LogistikMedisBarangLayananRowDto("BRG02", "Spuit 3cc", "PCS", "Pieces", "BHP", 20m, 80m, "", ""),
        ]);
        _bffDalMock.Setup(x => x.ListPendingOrderQty("LY01")).Returns(
        [
            new LogistikMedisAggQtyRowDto("BRG03", "Kassa Steril", "BOX", "Box", "BHP", 10m),
        ]);
        _bffDalMock.Setup(x => x.ListIncomingMutasiQty("LY01")).Returns(
        [
            new LogistikMedisAggQtyRowDto("BRG04", "Alkohol 70%", "BTL", "Botol", "BHP", 5m),
        ]);

        var sut = CreateSut();

        // ACT
        var result = (await sut.Handle(new LogistikMedisStokKanvasQuery("LY01"), CancellationToken.None)).ToList();

        // ASSERT
        result.Should().HaveCount(3);

        var spuit = result.Single(x => x.BrgId == "BRG02");
        spuit.TotalStok.Should().Be(0m);
        spuit.MinStok.Should().Be(20m);
        spuit.MaxStok.Should().Be(80m);
        spuit.NearestTglEd.Should().BeEmpty();
        spuit.Batches.Should().BeEmpty();

        var kassa = result.Single(x => x.BrgId == "BRG03");
        kassa.TotalStok.Should().Be(0m);
        kassa.PendingRequestQty.Should().Be(10m);
        kassa.MinStok.Should().Be(0m);
        kassa.MaxStok.Should().Be(0m);

        var alkohol = result.Single(x => x.BrgId == "BRG04");
        alkohol.TotalStok.Should().Be(0m);
        alkohol.IncomingMutasiQty.Should().Be(5m);
    }

    [Fact]
    public async Task Handle_StockWithoutBarangLayananDefaultsMinAndMaxToZero_AndNormalizesSentinelEd()
    {
        // ARRANGE
        _bffDalMock.Setup(x => x.ListStokBatch("LY01")).Returns(
        [
            new LogistikMedisStokBatchRowDto("BRG05", "Kertas Thermal", "ROL", "Roll", "ATK", "", "3000-01-01", 12000m, 8m),
        ]);
        _bffDalMock.Setup(x => x.ListBarangLayanan("LY01")).Returns([]);
        _bffDalMock.Setup(x => x.ListPendingOrderQty("LY01")).Returns([]);
        _bffDalMock.Setup(x => x.ListIncomingMutasiQty("LY01")).Returns([]);

        var sut = CreateSut();

        // ACT
        var result = (await sut.Handle(new LogistikMedisStokKanvasQuery("LY01"), CancellationToken.None)).ToList();

        // ASSERT
        result.Should().HaveCount(1);
        var item = result[0];
        item.MinStok.Should().Be(0m);
        item.MaxStok.Should().Be(0m);
        item.NearestTglEd.Should().BeEmpty();
        item.Batches[0].TglEd.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_FiltersByKeywordCaseInsensitivelyOnBrgNameOrBrgId()
    {
        // ARRANGE
        _bffDalMock.Setup(x => x.ListStokBatch("LY01")).Returns(
        [
            new LogistikMedisStokBatchRowDto("OBT-001", "Amoxicillin 500mg", "TAB", "Tablet", "OBT", "B1", "2027-01-01", 500m, 10m),
            new LogistikMedisStokBatchRowDto("BHP-002", "Handscoon M", "PCS", "Pieces", "BHP", "B2", "2027-02-01", 1000m, 20m),
        ]);
        _bffDalMock.Setup(x => x.ListBarangLayanan("LY01")).Returns([]);
        _bffDalMock.Setup(x => x.ListPendingOrderQty("LY01")).Returns([]);
        _bffDalMock.Setup(x => x.ListIncomingMutasiQty("LY01")).Returns([]);

        var sut = CreateSut();

        // ACT
        var byName = (await sut.Handle(new LogistikMedisStokKanvasQuery("LY01", "amoxi"), CancellationToken.None)).ToList();
        var byCode = (await sut.Handle(new LogistikMedisStokKanvasQuery("LY01", "bhp-002"), CancellationToken.None)).ToList();

        // ASSERT
        byName.Should().ContainSingle(x => x.BrgId == "OBT-001");
        byCode.Should().ContainSingle(x => x.BrgId == "BHP-002");
    }

    [Fact]
    public async Task Handle_IncludesZeroQtyStokBatchItems_WithEmptyBatchesAndPendingRequestQty()
    {
        // ARRANGE
        _bffDalMock.Setup(x => x.ListStokBatch("LY01")).Returns(
        [
            new LogistikMedisStokBatchRowDto("BRG-ZERO", "Betadine 60ml", "BTL", "Botol", "OBT", "B-EMPTY", "2027-05-01", 15000m, 0m),
            new LogistikMedisStokBatchRowDto("BRG-MIX", "NaCl 0.9%", "BTL", "Botol", "OBT", "B-0", "2026-06-01", 8000m, 0m),
            new LogistikMedisStokBatchRowDto("BRG-MIX", "NaCl 0.9%", "BTL", "Botol", "OBT", "B-1", "2027-08-01", 8500m, 12m),
        ]);
        _bffDalMock.Setup(x => x.ListBarangLayanan("LY01")).Returns([]);
        _bffDalMock.Setup(x => x.ListPendingOrderQty("LY01")).Returns(
        [
            new LogistikMedisAggQtyRowDto("BRG-ZERO", "Betadine 60ml", "BTL", "Botol", "OBT", 6m),
        ]);
        _bffDalMock.Setup(x => x.ListIncomingMutasiQty("LY01")).Returns([]);

        var sut = CreateSut();

        // ACT
        var result = (await sut.Handle(new LogistikMedisStokKanvasQuery("LY01"), CancellationToken.None)).ToList();

        // ASSERT
        result.Should().HaveCount(2);

        var zeroItem = result.Single(x => x.BrgId == "BRG-ZERO");
        zeroItem.TotalStok.Should().Be(0m);
        zeroItem.Batches.Should().BeEmpty();
        zeroItem.NearestTglEd.Should().BeEmpty();
        zeroItem.PendingRequestQty.Should().Be(6m);

        var mixItem = result.Single(x => x.BrgId == "BRG-MIX");
        mixItem.TotalStok.Should().Be(12m);
        mixItem.Batches.Should().ContainSingle(b => b.NoBatch == "B-1" && b.QtySisa == 12m);
    }

    [Fact]
    public async Task Handle_FiltersByGroupRekDkCaseInsensitively_AndReturnsAllWhenOmittedOrBlank()
    {
        // ARRANGE
        _bffDalMock.Setup(x => x.ListStokBatch("LY01")).Returns(
        [
            new LogistikMedisStokBatchRowDto("OBT-001", "Paracetamol 500mg", "TAB", "Tablet", "OBT", "B1", "2027-01-01", 500m, 10m),
            new LogistikMedisStokBatchRowDto("BHP-001", "Handscoon M", "PCS", "Pieces", "BHP", "B2", "2027-02-01", 1000m, 20m),
            new LogistikMedisStokBatchRowDto("ATK-001", "Kertas Thermal", "ROL", "Roll", "ATK", "", "3000-01-01", 12000m, 5m),
        ]);
        _bffDalMock.Setup(x => x.ListBarangLayanan("LY01")).Returns(
        [
            new LogistikMedisBarangLayananRowDto("BHP-002", "Spuit 3cc", "PCS", "Pieces", "BHP", 10m, 50m, "", ""),
        ]);
        _bffDalMock.Setup(x => x.ListPendingOrderQty("LY01")).Returns([]);
        _bffDalMock.Setup(x => x.ListIncomingMutasiQty("LY01")).Returns([]);

        var sut = CreateSut();

        // ACT
        var bhpExact = (await sut.Handle(new LogistikMedisStokKanvasQuery("LY01", GroupRekDk: "BHP"), CancellationToken.None)).ToList();
        var bhpLowerTrimmed = (await sut.Handle(new LogistikMedisStokKanvasQuery("LY01", GroupRekDk: " bhp "), CancellationToken.None)).ToList();
        var omitted = (await sut.Handle(new LogistikMedisStokKanvasQuery("LY01"), CancellationToken.None)).ToList();
        var empty = (await sut.Handle(new LogistikMedisStokKanvasQuery("LY01", GroupRekDk: ""), CancellationToken.None)).ToList();
        var whitespace = (await sut.Handle(new LogistikMedisStokKanvasQuery("LY01", GroupRekDk: "   "), CancellationToken.None)).ToList();

        // ASSERT
        bhpExact.Select(x => x.BrgId).Should().BeEquivalentTo(["BHP-001", "BHP-002"]);
        bhpExact.Should().OnlyContain(x => x.GroupRekDkId == "BHP");

        bhpLowerTrimmed.Select(x => x.BrgId).Should().BeEquivalentTo(["BHP-001", "BHP-002"]);

        omitted.Select(x => x.BrgId).Should().BeEquivalentTo(["OBT-001", "BHP-001", "BHP-002", "ATK-001"]);
        empty.Select(x => x.BrgId).Should().BeEquivalentTo(["OBT-001", "BHP-001", "BHP-002", "ATK-001"]);
        whitespace.Select(x => x.BrgId).Should().BeEquivalentTo(["OBT-001", "BHP-001", "BHP-002", "ATK-001"]);
    }

    [Fact]
    public async Task Handle_FiltersByKeywordAndGroupRekDkTogether()
    {
        // ARRANGE
        _bffDalMock.Setup(x => x.ListStokBatch("LY01")).Returns(
        [
            new LogistikMedisStokBatchRowDto("OBT-001", "Amoxicillin 500mg", "TAB", "Tablet", "OBT", "B1", "2027-01-01", 500m, 10m),
            new LogistikMedisStokBatchRowDto("BHP-001", "Handscoon M", "PCS", "Pieces", "BHP", "B2", "2027-02-01", 1000m, 20m),
            new LogistikMedisStokBatchRowDto("BHP-002", "Spuit 3cc", "PCS", "Pieces", "BHP", "B3", "2027-03-01", 1500m, 30m),
            new LogistikMedisStokBatchRowDto("ATK-001", "Label Spuit", "ROL", "Roll", "ATK", "", "3000-01-01", 5000m, 4m),
        ]);
        _bffDalMock.Setup(x => x.ListBarangLayanan("LY01")).Returns([]);
        _bffDalMock.Setup(x => x.ListPendingOrderQty("LY01")).Returns([]);
        _bffDalMock.Setup(x => x.ListIncomingMutasiQty("LY01")).Returns([]);

        var sut = CreateSut();

        // ACT
        var matchingBhp = (await sut.Handle(new LogistikMedisStokKanvasQuery("LY01", "spuit", "BHP"), CancellationToken.None)).ToList();
        var nonBhpKeyword = (await sut.Handle(new LogistikMedisStokKanvasQuery("LY01", "amoxi", "BHP"), CancellationToken.None)).ToList();

        // ASSERT
        matchingBhp.Should().ContainSingle(x => x.BrgId == "BHP-002");
        nonBhpKeyword.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_GivenBlankLayananId_ThrowsArgumentException()
    {
        var sut = CreateSut();

        var act = async () => await sut.Handle(new LogistikMedisStokKanvasQuery("  "), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }
}
