using Bilreg.Application.ApotekContext.PenjualanFeature;
using Bilreg.Application.ApotekContext.PenjualanFeature.UseCases;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.ChargeContext.PricingBarangFeature;
using Bilreg.Application.InventoryContext.PakaiBrgFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.ChargeContext.PricingBarangFeature;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Test.ApotekContext.PenjualanFeature;

public class PenjualanSearchObatHandlerTest
{
    private readonly Mock<IBrgRepo> _brgRepo = new();
    private readonly Mock<IPakaiBrgRepo> _pakaiBrgRepo = new();
    private readonly Mock<ITrkTarifPricingPort> _pricingPort = new();
    private readonly Mock<ITglJamProvider> _tglJamProvider = new();
    private readonly Mock<ILogger<PenjualanSearchObatHandler>> _logger = new();
    private readonly PenjualanSearchObatHandler _sut;

    public PenjualanSearchObatHandlerTest()
    {
        _tglJamProvider.Setup(x => x.Now).Returns(new DateTime(2026, 12, 4, 10, 0, 0));
        _sut = new PenjualanSearchObatHandler(
            _brgRepo.Object,
            _pakaiBrgRepo.Object,
            _pricingPort.Object,
            _tglJamProvider.Object,
            _logger.Object);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("a")]
    [InlineData(" p ")]
    public async Task Handle_when_keyword_shorter_than_2_chars_returns_empty_without_querying_repos(string keyword)
    {
        var result = await _sut.Handle(new PenjualanSearchObatQry(keyword, "FAR01"), default);

        result.Should().BeEmpty();
        _brgRepo.Verify(x => x.ListData(It.IsAny<string>()), Times.Never);
        _pakaiBrgRepo.Verify(x => x.ListStokLokasi(It.IsAny<ILayananKey>()), Times.Never);
    }

    [Fact]
    public async Task Handle_filters_inactive_items_and_bounds_by_limit_before_detail_and_pricing_calls()
    {
        _brgRepo.Setup(x => x.ListData("para")).Returns(
        [
            new BrgView("B01", "Paracetamol 500mg", "", "GR1", IsAktif: true),
            new BrgView("B02", "Paracetamol Inactive", "", "GR1", IsAktif: false),
            new BrgView("B03", "Paracetamol Sirup", "", "GR1", IsAktif: true),
            new BrgView("B04", "Paracetamol Forte", "", "GR1", IsAktif: true)
        ]);

        SetupBrgEntity("B01", "Paracetamol 500mg", "TAB", "Tablet");
        SetupBrgEntity("B03", "Paracetamol Sirup", "BTL", "Botol");
        SetupBrgEntity("B04", "Paracetamol Forte", "TAB", "Tablet");

        _pakaiBrgRepo.Setup(x => x.ListStokLokasi(It.Is<ILayananKey>(l => l.LayananId == "FAR01")))
            .Returns([new PakaiBrgStokLokasiView("B01", "Paracetamol 500mg", 25m, "TAB", "Tablet", "GR1", 1000m, [])]);

        _pricingPort.Setup(x => x.CalculateItemPrice(It.IsAny<TrkTarifItemPricingRequest>()))
            .Returns((TrkTarifItemPricingRequest req) => new TrkTarifItemPricingResult(
                req.BrgId, req.TipeJaminanId, req.BrgId == "B01" ? 1500m : 12000m, 0m, 0m, 0m, 0m, 0m, false, false, 0m));

        var result = await _sut.Handle(new PenjualanSearchObatQry("  para  ", "FAR01", "UMUM", Limit: 2), default);

        result.Should().HaveCount(2);
        result.Select(x => x.BrgId).Should().Equal("B01", "B03");
        _brgRepo.Verify(x => x.LoadEntity(It.IsAny<IBrgKey>()), Times.Exactly(2));
        _pricingPort.Verify(x => x.CalculateItemPrice(It.IsAny<TrkTarifItemPricingRequest>()), Times.Exactly(2));
        _pakaiBrgRepo.Verify(x => x.ListStokLokasi(It.IsAny<ILayananKey>()), Times.Once);
    }

    [Fact]
    public async Task Handle_includes_items_with_zero_or_missing_depo_stock()
    {
        _brgRepo.Setup(x => x.ListData("amox")).Returns(
        [
            new BrgView("B10", "Amoxicillin 500mg", "", "GR1", IsAktif: true),
            new BrgView("B11", "Amoxicillin Sirup", "", "GR1", IsAktif: true)
        ]);

        SetupBrgEntity("B10", "Amoxicillin 500mg", "KAP", "Kapsul");
        SetupBrgEntity("B11", "Amoxicillin Sirup", "BTL", "Botol");

        _pakaiBrgRepo.Setup(x => x.ListStokLokasi(It.Is<ILayananKey>(l => l.LayananId == "FAR02")))
            .Returns([new PakaiBrgStokLokasiView("B10", "Amoxicillin 500mg", 0m, "KAP", "Kapsul", "GR1", 500m, [])]);

        _pricingPort.Setup(x => x.CalculateItemPrice(It.IsAny<TrkTarifItemPricingRequest>()))
            .Returns(new TrkTarifItemPricingResult("B10", "00000", 2000m, 0m, 0m, 0m, 0m, 0m, false, false, 0m));

        var result = await _sut.Handle(new PenjualanSearchObatQry("amox", "FAR02"), default);

        result.Should().HaveCount(2);
        result[0].BrgId.Should().Be("B10");
        result[0].Stok.Should().Be(0m);
        result[0].SatuanId.Should().Be("KAP");
        result[0].SatuanName.Should().Be("Kapsul");

        result[1].BrgId.Should().Be("B11");
        result[1].Stok.Should().Be(0m);
        result[1].SatuanId.Should().Be("BTL");
        result[1].SatuanName.Should().Be("Botol");
    }

    [Theory]
    [InlineData(null, "00000")]
    [InlineData("", "00000")]
    [InlineData("  ", "00000")]
    [InlineData("JKN00", "JKN00")]
    public async Task Handle_resolves_tipeJaminanId_or_defaults_to_00000(string? inputTipeJaminan, string expectedTipeJaminan)
    {
        _brgRepo.Setup(x => x.ListData("cefi")).Returns(
        [
            new BrgView("B20", "Cefixime 100mg", "", "GR1", IsAktif: true)
        ]);
        SetupBrgEntity("B20", "Cefixime 100mg", "KAP", "Kapsul");
        _pakaiBrgRepo.Setup(x => x.ListStokLokasi(It.IsAny<ILayananKey>())).Returns([]);

        TrkTarifItemPricingRequest? capturedRequest = null;
        _pricingPort.Setup(x => x.CalculateItemPrice(It.IsAny<TrkTarifItemPricingRequest>()))
            .Callback<TrkTarifItemPricingRequest>(req => capturedRequest = req)
            .Returns(new TrkTarifItemPricingResult("B20", expectedTipeJaminan, 3500m, 0m, 0m, 0m, 0m, 0m, false, false, 0m));

        var result = await _sut.Handle(new PenjualanSearchObatQry("cefi", "FAR01", inputTipeJaminan), default);

        result.Should().ContainSingle();
        result[0].Harga.Should().Be(3500m);
        capturedRequest.Should().NotBeNull();
        capturedRequest!.TipeJaminanId.Should().Be(expectedTipeJaminan);
        capturedRequest.SatuanId.Should().Be("KAP");
        capturedRequest.Qty.Should().Be(1m);
        capturedRequest.TransactionDate.Should().Be(new DateTime(2026, 12, 4, 10, 0, 0));
    }

    [Fact]
    public async Task Handle_when_HnaNotFoundException_thrown_returns_null_harga_and_logs_warning()
    {
        _brgRepo.Setup(x => x.ListData("obat")).Returns(
        [
            new BrgView("B30", "Obat Tanpa HNA", "", "GR1", IsAktif: true),
            new BrgView("B31", "Obat Dengan Harga", "", "GR1", IsAktif: true)
        ]);
        SetupBrgEntity("B30", "Obat Tanpa HNA", "TAB", "Tablet");
        SetupBrgEntity("B31", "Obat Dengan Harga", "TAB", "Tablet");
        _pakaiBrgRepo.Setup(x => x.ListStokLokasi(It.IsAny<ILayananKey>())).Returns([]);

        _pricingPort.Setup(x => x.CalculateItemPrice(It.Is<TrkTarifItemPricingRequest>(r => r.BrgId == "B30")))
            .Throws(new HnaNotFoundException("B30"));
        _pricingPort.Setup(x => x.CalculateItemPrice(It.Is<TrkTarifItemPricingRequest>(r => r.BrgId == "B31")))
            .Returns(new TrkTarifItemPricingResult("B31", "00000", 4200m, 0m, 0m, 0m, 0m, 0m, false, false, 0m));

        var result = await _sut.Handle(new PenjualanSearchObatQry("obat", "FAR01"), default);

        result.Should().HaveCount(2);
        result[0].BrgId.Should().Be("B30");
        result[0].Harga.Should().BeNull(); // nullable: null indicates unavailable
        result[1].BrgId.Should().Be("B31");
        result[1].Harga.Should().Be(4200m);

        // Verify warning logger called with structured fields
        _logger.Verify(
            x => x.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("harga jual tidak tersedia") &&
                    v.ToString()!.Contains("BrgId=B30") &&
                    v.ToString()!.Contains("TipeJaminanId=00000") &&
                    v.ToString()!.Contains("IsRanap=False")),
                It.IsAny<HnaNotFoundException>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_forwards_isRanap_to_pricing_request()
    {
        _brgRepo.Setup(x => x.ListData("para")).Returns(
        [
            new BrgView("B40", "Paracetamol Test", "", "GR1", IsAktif: true)
        ]);
        SetupBrgEntity("B40", "Paracetamol Test", "TAB", "Tablet");
        _pakaiBrgRepo.Setup(x => x.ListStokLokasi(It.IsAny<ILayananKey>())).Returns([]);

        TrkTarifItemPricingRequest? capturedRequest = null;
        _pricingPort.Setup(x => x.CalculateItemPrice(It.IsAny<TrkTarifItemPricingRequest>()))
            .Callback<TrkTarifItemPricingRequest>(req => capturedRequest = req)
            .Returns(new TrkTarifItemPricingResult("B40", "00000", 1500m, 0m, 0m, 0m, 0m, 0m, false, false, 0m));

        await _sut.Handle(new PenjualanSearchObatQry("para", "FAR01", IsRanap: true), default);

        capturedRequest.Should().NotBeNull();
        capturedRequest!.IsRanap.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_with_regId_evaluates_IsFornas_via_port_and_defaults_true_without_regId()
    {
        _brgRepo.Setup(x => x.ListData("obat")).Returns(
        [
            new BrgView("B50", "Obat Fornas", "", "GR1", IsAktif: true),
            new BrgView("B51", "Obat Non-Fornas", "", "GR1", IsAktif: true)
        ]);
        SetupBrgEntity("B50", "Obat Fornas", "TAB", "Tablet");
        SetupBrgEntity("B51", "Obat Non-Fornas", "TAB", "Tablet");
        _pakaiBrgRepo.Setup(x => x.ListStokLokasi(It.IsAny<ILayananKey>())).Returns([]);
        _pricingPort.Setup(x => x.CalculateItemPrice(It.IsAny<TrkTarifItemPricingRequest>()))
            .Returns((TrkTarifItemPricingRequest r) => new TrkTarifItemPricingResult(r.BrgId, "JKN00", 1000m, 0m, 0m, 0m, 0m, 0m, false, false, 0m));

        var fornasPort = new Mock<IFornasCheckPort>();
        fornasPort.Setup(x => x.IsFornas("REG-JKN", "B50")).Returns(true);
        fornasPort.Setup(x => x.IsFornas("REG-JKN", "B51")).Returns(false);

        var sutWithFornas = new PenjualanSearchObatHandler(
            _brgRepo.Object,
            _pakaiBrgRepo.Object,
            _pricingPort.Object,
            _tglJamProvider.Object,
            _logger.Object,
            fornasPort.Object);

        // With RegId -> evaluates port
        var withReg = await sutWithFornas.Handle(new PenjualanSearchObatQry("obat", "FAR01", "JKN00", RegId: "REG-JKN"), default);
        withReg.Should().HaveCount(2);
        withReg.Single(x => x.BrgId == "B50").IsFornas.Should().BeTrue();
        withReg.Single(x => x.BrgId == "B51").IsFornas.Should().BeFalse();

        // Without RegId -> defaults true without calling port
        var withoutReg = await sutWithFornas.Handle(new PenjualanSearchObatQry("obat", "FAR01", "00000"), default);
        withoutReg.Should().HaveCount(2);
        withoutReg.All(x => x.IsFornas).Should().BeTrue();
        fornasPort.Verify(x => x.IsFornas(It.IsAny<string>(), It.IsAny<string>()), Times.Exactly(2));
    }

    private void SetupBrgEntity(string brgId, string brgName, string satuanId, string satuanName)
    {
        var brg = new Mock<IBrg>();
        brg.Setup(x => x.BrgId).Returns(brgId);
        brg.Setup(x => x.BrgName).Returns(brgName);
        brg.Setup(x => x.SatuanKecil).Returns(new SatuanType(satuanId, satuanName));
        _brgRepo.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == brgId)))
            .Returns(MayBe.From(brg.Object));
    }
}
