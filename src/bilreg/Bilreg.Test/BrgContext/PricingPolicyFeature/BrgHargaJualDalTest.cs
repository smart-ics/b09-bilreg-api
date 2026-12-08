using Bilreg.Application.ApotekContext.PenjualanFeature;
using Bilreg.Infrastructure.ApotekContext.PenjualanFeature;
using Bilreg.Infrastructure.BrgContext.BrgFeature;
using Bilreg.Infrastructure.BrgContext.PricingPolicyFeature;
using Bilreg.Infrastructure.ChargeContext.PricingBarangFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using FluentAssertions;
using Microsoft.Extensions.Options;

namespace Bilreg.Test.BrgContext.PricingPolicyFeature;

/// <summary>
/// Integration tests untuk <see cref="BrgHargaJualDal"/> dan resolusi harga jual end-to-end
/// terhadap basis data legacy `HOSPITAL_PKL` (`ta_tipe_jaminan`, `ta_jaminan`, `tb_tipe_barang`,
/// `tb_barang_tipe`, `tb_trs_hna2`).
/// </summary>
[Collection("PricingBarangDatabaseTests")]
public class BrgHargaJualDalTest
{
    private readonly IOptions<DatabaseOptions> _dbOptions;
    private readonly BrgHargaJualDal _sut;

    public BrgHargaJualDalTest()
    {
        _dbOptions = Options.Create(new DatabaseOptions
        {
            ServerName = "dev.smart-ics.com",
            DbName = "HOSPITAL_PKL"
        });
        _sut = new BrgHargaJualDal(_dbOptions);
    }

    [Theory]
    [InlineData("00000", false, "RJ")]
    [InlineData("00000", true, "RI")]
    [InlineData("JKN00", false, "J1")]
    [InlineData("JKN00", true, "J2")]
    public void ResolveTipeBrg_MapsLegacyGuaranteeToExpectedPriceType(
        string tipeJaminanId,
        bool isRanap,
        string expectedTipeBrgId)
    {
        var actual = _sut.ResolveTipeBrg(tipeJaminanId, isRanap);

        actual.TipeBrg.TipeBrgId.Should().Be(expectedTipeBrgId);
    }

    [Fact]
    public async Task TrkTarifPricingAdapter_Paracetamol_20240606_ResolvesHistoricalHnaAndMarginTo22950()
    {
        var pricingBarangRepo = new PricingBarangRepo(
            new PricingBarangDal(_dbOptions),
            new PricingBarangItemDal(_dbOptions));
        var tipeHargaRepo = new TipeHargaRepo(new TipeHargaDal(_dbOptions));
        var hnaItemDal = new HnaBatchItemDal(_dbOptions);
        var hnaBatchRepo = new HnaBatchRepo(
            new HnaBatchDal(_dbOptions, hnaItemDal),
            hnaItemDal);
        var brgSatuanDal = new BrgSatuanDal(_dbOptions);

        var calculator = new ItemPricingCalculator(
            pricingBarangRepo,
            tipeHargaRepo,
            hnaBatchRepo,
            brgSatuanDal);
        var adapter = new TrkTarifPricingAdapter(calculator, _sut, tipeHargaRepo);

        var result = await adapter.CalculateItemPriceAsync(new TrkTarifItemPricingRequest(
            BrgId: "1.PARA.0",
            TipeJaminanId: "00000",
            TransactionDate: new DateTime(2024, 6, 6),
            Qty: 1m,
            SatuanId: "",
            IsRanap: false));

        result.HnaApplied.Should().Be(170.00m);
        result.MarginPersenApplied.Should().Be(35m);
        result.HargaSatuan.Should().Be(229.50m);
    }
}
