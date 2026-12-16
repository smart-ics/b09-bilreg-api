using Bilreg.Application.PurchaseContext.ReturBeliFeature;
using Bilreg.Application.PurchaseContext.ReturBeliFeature.UseCases;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext.StockLedgerFeature;
using Bilreg.Domain.PurchaseContext.PurchaseOrderFeature;
using Bilreg.Domain.PurchaseContext.ReturBeliFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.PurchaseContext.ReturBeliFeature;

public class ReturBeliQueryTest
{
    private readonly Mock<IReturBeliRepo> _repoMock = new();
    private readonly Mock<IReturBeliQueryDal> _queryDalMock = new();

    private static ReturBeliModel CreateSampleModel()
    {
        var createdAt = new DateTime(2026, 12, 10, 9, 30, 0);
        var modifiedAt = new DateTime(2026, 12, 10, 10, 15, 0);
        var confirmedAt = new DateTime(2026, 12, 10, 11, 0, 0);

        var items = new[]
        {
            ReturBeliItemType.Create(
                noUrut: 1,
                brg: new BrgReff("BRG001", "Paracetamol 500mg"),
                satuan: new SatuanType("BOX", "Box"),
                konversi: 10,
                qty: 2m,
                noBatch: "BCH-01",
                tglEd: new DateTime(2028, 5, 1),
                hargaRetur: 10000m,
                taxPercentage: 11m),
            ReturBeliItemType.Create(
                noUrut: 2,
                brg: new BrgReff("BRG002", "Alkohol 70%"),
                satuan: new SatuanType("BTL", "Botol"),
                konversi: 1,
                qty: 5m,
                noBatch: null,
                tglEd: null,
                hargaRetur: 5000m,
                taxPercentage: 0m)
        };

        var auditTrail = new AuditTrailType(
            new AuditInfoType("USR01", createdAt),
            new AuditInfoType("USR02", modifiedAt),
            AuditInfoType.Default);

        return new ReturBeliModel(
            returBeliId: "RB0000001A",
            returBeliDate: new DateTime(2026, 12, 10, 9, 30, 0),
            supplier: new PartnerReff("SUP001", "PT Kimia Farma"),
            gudang: new LayananReff("GDFAR", "Gudang Farmasi"),
            doReffId: "DM0000001A",
            alasanRetur: "Barang mendekati kadaluarsa",
            kompensasi: KompensasiReturEnum.PotongHutang,
            status: ReturBeliStatusEnum.Confirmed,
            subTotal: 45000m,
            taxTotal: 2200m,
            pembulatan: -200m,
            grandTotal: 47000m,
            confirmed: new AuditInfoType("SPV01", confirmedAt),
            auditTrail: auditTrail,
            voidReason: string.Empty,
            items: items,
            createdUserName: "Staf Gudang",
            modifiedUserName: "Admin Gudang",
            confirmedUserName: "Supervisor Farmasi",
            voidedUserName: string.Empty);
    }

    // ==========================================
    // ReturBeliGetQuery Tests
    // ==========================================

    [Fact]
    public async Task ReturBeliGet_WhenExists_ReturnsFullDetail()
    {
        var model = CreateSampleModel();
        _repoMock.Setup(x => x.LoadEntity(It.Is<IReturBeliKey>(k => k.ReturBeliId == "RB0000001A")))
            .Returns(MayBe.From(model));

        var sut = new ReturBeliGetHandler(_repoMock.Object);
        var result = await sut.Handle(new ReturBeliGetQuery("RB0000001A"), CancellationToken.None);

        result.ReturBeliId.Should().Be("RB0000001A");
        result.ReturBeliDate.Should().Be("2026-12-10 09:30:00");
        result.Supplier.Should().BeEquivalentTo(new PartnerReff("SUP001", "PT Kimia Farma"));
        result.Gudang.Should().BeEquivalentTo(new LayananReff("GDFAR", "Gudang Farmasi"));
        result.DoReffId.Should().Be("DM0000001A");
        result.AlasanRetur.Should().Be("Barang mendekati kadaluarsa");
        result.Kompensasi.Should().Be("PotongHutang");
        result.Status.Should().Be("Confirmed");
        result.SubTotal.Should().Be(45000m);
        result.TaxTotal.Should().Be(2200m);
        result.Pembulatan.Should().Be(-200m);
        result.GrandTotal.Should().Be(47000m);

        result.Created.Should().Be(new ReturBeliGetAuditResponse("USR01", "2026-12-10 09:30:00", "Staf Gudang"));
        result.Modified.Should().Be(new ReturBeliGetAuditResponse("USR02", "2026-12-10 10:15:00", "Admin Gudang"));
        result.Confirmed.Should().Be(new ReturBeliGetAuditResponse("SPV01", "2026-12-10 11:00:00", "Supervisor Farmasi"));
        result.Voided.Should().Be(new ReturBeliGetAuditResponse(string.Empty, string.Empty, string.Empty));
        result.VoidReason.Should().BeEmpty();

        result.ListItem.Should().HaveCount(2);
        result.ListItem[0].NoUrut.Should().Be(1);
        result.ListItem[0].BrgId.Should().Be("BRG001");
        result.ListItem[0].SatuanId.Should().Be("BOX");
        result.ListItem[0].Konversi.Should().Be(10);
        result.ListItem[0].Qty.Should().Be(2m);
        result.ListItem[0].QtyDasar.Should().Be(20m);
        result.ListItem[0].NoBatch.Should().Be("BCH-01");
        result.ListItem[0].TglEd.Should().Be("2028-05-01");
        result.ListItem[0].HargaRetur.Should().Be(10000m);
        result.ListItem[0].SubTotal.Should().Be(20000m);
        result.ListItem[0].TaxPercentage.Should().Be(11m);
        result.ListItem[0].Tax.Should().Be(2200m);
        result.ListItem[0].Total.Should().Be(22200m);

        result.ListItem[1].NoBatch.Should().BeEmpty();
        result.ListItem[1].TglEd.Should().BeEmpty();
    }

    [Fact]
    public async Task ReturBeliGet_WhenNotFound_ThrowsKeyNotFoundException()
    {
        _repoMock.Setup(x => x.LoadEntity(It.IsAny<IReturBeliKey>()))
            .Returns(MayBe<ReturBeliModel>.None);

        var sut = new ReturBeliGetHandler(_repoMock.Object);
        var act = () => sut.Handle(new ReturBeliGetQuery("RB9999999A"), CancellationToken.None);

        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("*RB9999999A*");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task ReturBeliGet_WhenIdInvalid_ThrowsArgumentException(string? invalidId)
    {
        var sut = new ReturBeliGetHandler(_repoMock.Object);
        var act = () => sut.Handle(new ReturBeliGetQuery(invalidId!), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    // ==========================================
    // ReturBeliListByPeriodeQuery Tests
    // ==========================================

    [Fact]
    public async Task ReturBeliListByPeriode_WhenDataExists_ReturnsMappedSummaries()
    {
        var views = new[]
        {
            new ReturBeliView(
                "RB0000001A",
                new DateTime(2026, 12, 10, 9, 30, 0),
                new PartnerReff("SUP001", "PT Kimia Farma"),
                new LayananReff("GDFAR", "Gudang Farmasi"),
                "DM0000001A",
                "Rusak kemasan",
                KompensasiReturEnum.TukarBarang,
                ReturBeliStatusEnum.Draft,
                10000m,
                1100m,
                0m,
                11100m)
        };

        _repoMock.Setup(x => x.ListData(It.Is<Periode>(p =>
                p.Tgl1 == new DateTime(2026, 12, 1) &&
                p.Tgl2.Date == new DateTime(2026, 12, 31))))
            .Returns(MayBe.From<IEnumerable<ReturBeliView>>(views));

        var sut = new ReturBeliListByPeriodeHandler(_repoMock.Object);
        var result = (await sut.Handle(
            new ReturBeliListByPeriodeQuery("2026-12-01", "2026-12-31"),
            CancellationToken.None)).ToList();

        result.Should().HaveCount(1);
        result[0].ReturBeliId.Should().Be("RB0000001A");
        result[0].ReturBeliDate.Should().Be("2026-12-10 09:30:00");
        result[0].SupplierId.Should().Be("SUP001");
        result[0].SupplierName.Should().Be("PT Kimia Farma");
        result[0].GudangId.Should().Be("GDFAR");
        result[0].GudangName.Should().Be("Gudang Farmasi");
        result[0].DoReffId.Should().Be("DM0000001A");
        result[0].AlasanRetur.Should().Be("Rusak kemasan");
        result[0].Kompensasi.Should().Be("TukarBarang");
        result[0].Status.Should().Be("Draft");
        result[0].GrandTotal.Should().Be(11100m);
    }

    [Fact]
    public async Task ReturBeliListByPeriode_WhenEmpty_ReturnsEmptyList()
    {
        _repoMock.Setup(x => x.ListData(It.IsAny<Periode>()))
            .Returns(MayBe<IEnumerable<ReturBeliView>>.None);

        var sut = new ReturBeliListByPeriodeHandler(_repoMock.Object);
        var result = await sut.Handle(
            new ReturBeliListByPeriodeQuery("2026-12-01", "2026-12-31"),
            CancellationToken.None);

        result.Should().BeEmpty();
    }

    [Theory]
    [InlineData("", "2026-12-31")]
    [InlineData("2026-12-01", "")]
    [InlineData(null, "2026-12-31")]
    public async Task ReturBeliListByPeriode_WhenDatesInvalid_ThrowsArgumentException(string? tglAwal, string? tglAkhir)
    {
        var sut = new ReturBeliListByPeriodeHandler(_repoMock.Object);
        var act = () => sut.Handle(new ReturBeliListByPeriodeQuery(tglAwal!, tglAkhir!), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    // ==========================================
    // ReturBeliListStokKandidatQuery Tests
    // ==========================================

    [Fact]
    public async Task ReturBeliListStokKandidat_WhenValid_ReturnsMappedKandidat()
    {
        var dtoList = new[]
        {
            new ReturBeliStokKandidatDto
            {
                BrgId = "BRG001",
                BrgName = "Paracetamol",
                SatuanKecilId = "TAB",
                SatuanKecilName = "Tablet",
                SatuanBesarId = "BOX",
                SatuanBesarName = "Box",
                Konversi = 100,
                DoReffId = "DM0000001A",
                SuratJalanNo = "SJ-001",
                NoBatch = "BCH-01",
                TglEd = new DateTime(2028, 1, 15),
                QtySisa = 500m,
                Hpp = 250m
            },
            new ReturBeliStokKandidatDto
            {
                BrgId = "BRG002",
                BrgName = "Kapas",
                SatuanKecilId = "PCS",
                SatuanKecilName = "Pcs",
                SatuanBesarId = "PCS",
                SatuanBesarName = "Pcs",
                Konversi = 1,
                DoReffId = string.Empty,
                SuratJalanNo = string.Empty,
                NoBatch = string.Empty,
                TglEd = StockLedgerSentinel.EmptyDate,
                QtySisa = 20m,
                Hpp = 1500m
            }
        };

        _queryDalMock.Setup(x => x.ListStokKandidat("GDFAR", "Para", 50))
            .Returns(dtoList);

        var sut = new ReturBeliListStokKandidatHandler(_queryDalMock.Object);
        var result = (await sut.Handle(
            new ReturBeliListStokKandidatQuery(" GDFAR ", "Para", 50),
            CancellationToken.None)).ToList();

        result.Should().HaveCount(2);
        result[0].BrgId.Should().Be("BRG001");
        result[0].TglEd.Should().Be("2028-01-15");
        result[0].QtySisa.Should().Be(500m);
        result[0].Hpp.Should().Be(250m);
        result[1].TglEd.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task ReturBeliListStokKandidat_WhenLayananIdInvalid_ThrowsArgumentException(string? invalidLayananId)
    {
        var sut = new ReturBeliListStokKandidatHandler(_queryDalMock.Object);
        var act = () => sut.Handle(new ReturBeliListStokKandidatQuery(invalidLayananId!), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    // ==========================================
    // ReturBeliListConfirmedDoQuery Tests
    // ==========================================

    [Fact]
    public async Task ReturBeliListConfirmedDo_WhenRowsExist_GroupsByDoAndMapsItems()
    {
        var doDate = new DateTime(2026, 12, 1, 8, 0, 0);
        var rows = new[]
        {
            new ReturBeliConfirmedDoItemDto
            {
                DoId = "DM0000001A",
                DoDate = doDate,
                SuratJalanNo = "SJ-001",
                PoId = "PO001",
                SupplierId = "SUP001",
                SupplierName = "PT Kimia Farma",
                LayananId = "GDFAR",
                LayananName = "Gudang Farmasi",
                Keterangan = "Pengiriman 1",
                NoUrut = 1,
                BrgId = "BRG001",
                BrgName = "Paracetamol",
                SatuanId = "BOX",
                SatuanName = "Box",
                SatuanKecilId = "TAB",
                SatuanBesarId = "BOX",
                Konversi = 100,
                QtyDiterima = 10m,
                NoBatch = "BCH-01",
                TglEd = new DateTime(2028, 6, 30),
                Harga = 50000m,
                Diskon = 2000m,
                HargaNetto = 48000m,
                TaxPercentage = 11m
            },
            new ReturBeliConfirmedDoItemDto
            {
                DoId = "DM0000001A",
                DoDate = doDate,
                SuratJalanNo = "SJ-001",
                PoId = "PO001",
                SupplierId = "SUP001",
                SupplierName = "PT Kimia Farma",
                LayananId = "GDFAR",
                LayananName = "Gudang Farmasi",
                Keterangan = "Pengiriman 1",
                NoUrut = 2,
                BrgId = "BRG002",
                BrgName = "Kapas",
                SatuanId = "PCS",
                SatuanName = "Pcs",
                SatuanKecilId = "PCS",
                SatuanBesarId = "PCS",
                Konversi = 1,
                QtyDiterima = 5m,
                NoBatch = string.Empty,
                TglEd = StockLedgerSentinel.EmptyDate,
                Harga = 3000m,
                Diskon = 0m,
                HargaNetto = 3000m,
                TaxPercentage = 0m
            }
        };

        _queryDalMock.Setup(x => x.ListConfirmedDo("SUP001", "GDFAR", "SJ", "2026-12-01", "2026-12-10", 25))
            .Returns(rows);

        var sut = new ReturBeliListConfirmedDoHandler(_queryDalMock.Object);
        var result = (await sut.Handle(
            new ReturBeliListConfirmedDoQuery("SUP001", "GDFAR", "SJ", "2026-12-01", "2026-12-10", 25),
            CancellationToken.None)).ToList();

        result.Should().HaveCount(1);
        result[0].DoId.Should().Be("DM0000001A");
        result[0].DoDate.Should().Be("2026-12-01 08:00:00");
        result[0].SuratJalanNo.Should().Be("SJ-001");
        result[0].Items.Should().HaveCount(2);
        result[0].Items[0].TglEd.Should().Be("2028-06-30");
        result[0].Items[0].HargaNetto.Should().Be(48000m);
        result[0].Items[1].TglEd.Should().BeEmpty();
    }

    [Fact]
    public async Task ReturBeliListConfirmedDo_WhenNoRows_ReturnsEmpty()
    {
        _queryDalMock.Setup(x => x.ListConfirmedDo(null, null, null, null, null, 50))
            .Returns([]);

        var sut = new ReturBeliListConfirmedDoHandler(_queryDalMock.Object);
        var result = await sut.Handle(new ReturBeliListConfirmedDoQuery(), CancellationToken.None);

        result.Should().BeEmpty();
    }
}
