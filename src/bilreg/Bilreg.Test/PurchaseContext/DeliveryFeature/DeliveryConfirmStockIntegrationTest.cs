using System.Data.SqlClient;
using Bilreg.Application.InventoryContext.StockLedgerFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Application.InventoryContext.StockLedgerFeature.UseCases;
using Bilreg.Application.PurchaseContext.DeliveryFeature;
using Bilreg.Application.PurchaseContext.DeliveryFeature.UseCases;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.PurchaseContext.DeliveryFeature;
using Bilreg.Domain.PurchaseContext.PurchaseOrderFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Infrastructure.InventoryContext.StockLedgerFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Bilreg.Test.InventoryContext.StockLedgerFeature;
using Dapper;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MediatR;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Test.PurchaseContext.DeliveryFeature;

[Collection(StockLedgerSqlCollection.Name)]
public class DeliveryConfirmStockIntegrationTest
{
    private const string SupplierId = "SUP001";
    private const string SupplierName = "PT Kimia Farma";
    private const string LayananId = "GDFAR";
    private const string LayananName = "Gudang Farmasi Utama";
    private const string UserId = "USR01";

    private readonly IOptions<DatabaseOptions> _db = ConnStringHelper.GetTestEnv();
    private readonly LegacyStockReadPort _legacyRead;
    private readonly IMediator _mediator;
    private readonly DateTime _now = new(2026, 10, 15, 10, 0, 0);

    public DeliveryConfirmStockIntegrationTest()
    {
        _legacyRead = new LegacyStockReadPort(_db);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(_db);
        services.AddSingleton<ILegacyStockReadPort, LegacyStockReadPort>();
        services.AddSingleton<ILegacyStockWriterPort, LegacyStockWriterPort>();
        services.AddSingleton<IStockConsequenceUnitOfWork, StockConsequenceUnitOfWork>();
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssemblyContaining<PostGoodsReceiptConsequenceHandler>());

        var provider = services.BuildServiceProvider();
        _mediator = provider.GetRequiredService<IMediator>();
    }

    [Fact]
    public async Task DeliveryConfirm_MultiBatchSameTglEdAndQty_WritesAllRowsToLegacyAndZeroToStokV2()
    {
        StockLedgerV2SchemaFixture.EnsureSchema();
        using var trans = TransHelper.NewScope();

        var v2Before = GetStokV2TableCounts();
        const string doId = "DMINTG0001";
        const string brgId = "BRGINTG00001";
        var tglEd = new DateTime(2028, 6, 30);

        var draft = CreateDraftModel(
            doId,
            "SJ-INTG-001",
            CreateItem(1, brgId, "TAB", 1, 12000m, "BATCH-A", tglEd, 5m, isBonus: false),
            CreateItem(2, brgId, "TAB", 1, 12000m, "BATCH-B", tglEd, 5m, isBonus: false));

        var sut = CreateConfirmHandler(doId, draft);
        var response = await sut.Handle(new DeliveryConfirmCommand(doId, UserId), CancellationToken.None);

        response.Status.Should().Be("Confirmed");

        var journals = _legacyRead.ListJournals(brgId, doId);
        journals.Should().HaveCount(2);
        journals.Sum(x => x.QtyIn).Should().Be(10m);
        journals.Select(x => x.NoBatch.Trim()).Should().BeEquivalentTo(["BATCH-A", "BATCH-B"]);
        journals.Should().OnlyContain(x => x.TglEd == tglEd.Date && x.Hpp == 12000m);

        var balances = _legacyRead.ListBalances(brgId, doId);
        balances.Should().HaveCount(2);
        balances.Sum(x => x.QtySisa).Should().Be(10m);
        balances.Select(x => x.NoBatch.Trim()).Should().BeEquivalentTo(["BATCH-A", "BATCH-B"]);

        GetStokV2TableCounts().Should().BeEquivalentTo(v2Before);
    }

    [Fact]
    public async Task DeliveryDirectConfirm_MultiBatchSameTglEdAndQty_WritesAllRowsToLegacyAndZeroToStokV2()
    {
        StockLedgerV2SchemaFixture.EnsureSchema();
        using var trans = TransHelper.NewScope();

        var v2Before = GetStokV2TableCounts();
        const string brgId = "BRGINTG00002";
        var tglEd = new DateTime(2028, 7, 15);

        var items = new List<DeliveryDirectConfirmItemCommand>
        {
            new(brgId, "TAB", 1, 15000m, 0m, 0m, "BATCH-X1", tglEd, 7m, 7m, 0m, "", "Obat Uji", "TAB", IsBonus: false),
            new(brgId, "TAB", 1, 15000m, 0m, 0m, "BATCH-X2", tglEd, 7m, 7m, 0m, "", "Obat Uji", "TAB", IsBonus: false)
        };

        var sut = CreateDirectConfirmHandler();
        var response = await sut.Handle(
            new DeliveryDirectConfirmCommand("SJ-INTG-002", string.Empty, SupplierId, LayananId, "Direct Multi Batch", UserId, items),
            CancellationToken.None);

        response.Status.Should().Be("Confirmed");

        var journals = _legacyRead.ListJournals(brgId, response.DeliveryOrderId);
        journals.Should().HaveCount(2);
        journals.Sum(x => x.QtyIn).Should().Be(14m);
        journals.Select(x => x.NoBatch.Trim()).Should().BeEquivalentTo(["BATCH-X1", "BATCH-X2"]);

        var balances = _legacyRead.ListBalances(brgId, response.DeliveryOrderId);
        balances.Should().HaveCount(2);
        balances.Sum(x => x.QtySisa).Should().Be(14m);
        balances.Select(x => x.NoBatch.Trim()).Should().BeEquivalentTo(["BATCH-X1", "BATCH-X2"]);

        GetStokV2TableCounts().Should().BeEquivalentTo(v2Before);
    }

    [Fact]
    public async Task DeliveryConfirm_RegularAndBonus_SameAndDifferentBatchOrEd_WritesAllRowsWithRespectiveHppAndZeroToStokV2()
    {
        StockLedgerV2SchemaFixture.EnsureSchema();
        using var trans = TransHelper.NewScope();

        var v2Before = GetStokV2TableCounts();
        const string doId = "DMINTG0003";
        const string brgId = "BRGINTG00003";
        var edSame = new DateTime(2028, 8, 1);
        var edDiff = new DateTime(2029, 1, 15);

        var draft = CreateDraftModel(
            doId,
            "SJ-INTG-003",
            // Regular + Bonus sharing same NoBatch & TglEd
            CreateItem(1, brgId, "BOX", 10, 50000m, "BATCH-SAME", edSame, 4m, isBonus: false),
            CreateItem(2, brgId, "BOX", 10, 50000m, "BATCH-SAME", edSame, 1m, isBonus: true),
            // Bonus with different NoBatch & TglEd
            CreateItem(3, brgId, "BOX", 10, 50000m, "BATCH-BON2", edDiff, 2m, isBonus: true));

        var sut = CreateConfirmHandler(doId, draft);
        var response = await sut.Handle(new DeliveryConfirmCommand(doId, UserId), CancellationToken.None);

        response.Status.Should().Be("Confirmed");

        var journals = _legacyRead.ListJournals(brgId, doId);
        journals.Should().HaveCount(3);
        journals.Should().ContainSingle(x => x.NoBatch.Trim() == "BATCH-SAME" && x.Hpp == 5000m && x.QtyIn == 40m);
        journals.Should().ContainSingle(x => x.NoBatch.Trim() == "BATCH-SAME" && x.Hpp == 0m && x.QtyIn == 10m);
        journals.Should().ContainSingle(x => x.NoBatch.Trim() == "BATCH-BON2" && x.Hpp == 0m && x.QtyIn == 20m && x.TglEd == edDiff.Date);

        var balances = _legacyRead.ListBalances(brgId, doId);
        balances.Should().HaveCount(3);
        balances.Should().ContainSingle(x => x.NoBatch.Trim() == "BATCH-SAME" && x.Hpp == 5000m && x.QtySisa == 40m);
        balances.Should().ContainSingle(x => x.NoBatch.Trim() == "BATCH-SAME" && x.Hpp == 0m && x.QtySisa == 10m);
        balances.Should().ContainSingle(x => x.NoBatch.Trim() == "BATCH-BON2" && x.Hpp == 0m && x.QtySisa == 20m);

        GetStokV2TableCounts().Should().BeEquivalentTo(v2Before);
    }

    [Fact]
    public async Task DeliveryDirectConfirm_RegularAndBonus_IncludingZeroHppAdditiveKey_WritesAllRowsAndZeroToStokV2()
    {
        StockLedgerV2SchemaFixture.EnsureSchema();
        using var trans = TransHelper.NewScope();

        var v2Before = GetStokV2TableCounts();
        const string brgId = "BRGINTG00004";
        var edSame = new DateTime(2028, 9, 10);
        var edDiff = new DateTime(2029, 3, 20);

        var items = new List<DeliveryDirectConfirmItemCommand>
        {
            // Regular (Harga 0 -> Hpp 0) + Bonus (Hpp 0) with identical BrgId, TglEd, NoBatch -> AllowAdditiveLine = true
            new(brgId, "TAB", 1, 0m, 0m, 0m, "BATCH-ZERO", edSame, 5m, 5m, 0m, "", "Obat Uji", "TAB", IsBonus: false),
            new(brgId, "TAB", 1, 1000m, 0m, 0m, "batch-zero", edSame, 2m, 2m, 0m, "", "Obat Uji", "TAB", IsBonus: true),
            // Regular with positive HPP & different batch/ED
            new(brgId, "TAB", 1, 8000m, 0m, 0m, "BATCH-REG2", edDiff, 3m, 3m, 0m, "", "Obat Uji", "TAB", IsBonus: false)
        };

        var sut = CreateDirectConfirmHandler();
        var response = await sut.Handle(
            new DeliveryDirectConfirmCommand("SJ-INTG-004", string.Empty, SupplierId, LayananId, "Direct Reg+Bonus", UserId, items),
            CancellationToken.None);

        response.Status.Should().Be("Confirmed");

        var journals = _legacyRead.ListJournals(brgId, response.DeliveryOrderId);
        journals.Should().HaveCount(3);
        journals.Where(x => x.Hpp == 0m).Sum(x => x.QtyIn).Should().Be(7m);
        journals.Should().ContainSingle(x => x.NoBatch.Trim() == "BATCH-REG2" && x.Hpp == 8000m && x.QtyIn == 3m);

        var balances = _legacyRead.ListBalances(brgId, response.DeliveryOrderId);
        balances.Should().HaveCount(3);
        balances.Where(x => x.Hpp == 0m).Sum(x => x.QtySisa).Should().Be(7m);
        balances.Should().ContainSingle(x => x.NoBatch.Trim() == "BATCH-REG2" && x.Hpp == 8000m && x.QtySisa == 3m);

        GetStokV2TableCounts().Should().BeEquivalentTo(v2Before);
    }

    private DeliveryConfirmHandler CreateConfirmHandler(string doId, DeliveryOrderModel draft)
    {
        var repoMock = new Mock<IDeliveryOrderRepo>();
        repoMock.Setup(r => r.LoadEntity(It.Is<IDeliveryOrderKey>(k => k.DeliveryOrderId == doId)))
            .Returns(MayBe<DeliveryOrderModel>.Some(draft));

        var validationMock = new Mock<IDeliveryValidationDal>();
        validationMock.Setup(v => v.IsSuratJalanUnique(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>()))
            .Returns(true);

        var poTrackingMock = new Mock<IPoDeliveryTrackingDal>();
        var clockMock = new Mock<ITglJamProvider>();
        clockMock.Setup(c => c.Now).Returns(_now);

        return new DeliveryConfirmHandler(
            repoMock.Object,
            validationMock.Object,
            poTrackingMock.Object,
            _mediator,
            clockMock.Object);
    }

    private DeliveryDirectConfirmHandler CreateDirectConfirmHandler()
    {
        var repoMock = new Mock<IDeliveryOrderRepo>();
        var validationMock = new Mock<IDeliveryValidationDal>();
        validationMock.Setup(v => v.IsSuratJalanUnique(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>()))
            .Returns(true);

        var poTrackingMock = new Mock<IPoDeliveryTrackingDal>();
        var clockMock = new Mock<ITglJamProvider>();
        clockMock.Setup(c => c.Now).Returns(_now);

        return new DeliveryDirectConfirmHandler(
            repoMock.Object,
            validationMock.Object,
            poTrackingMock.Object,
            _mediator,
            clockMock.Object);
    }

    private DeliveryOrderModel CreateDraftModel(string doId, string suratJalanNo, params DeliveryOrderItemType[] items)
    {
        return new DeliveryOrderModel(
            doId,
            suratJalanNo,
            string.Empty,
            _now,
            new PartnerReff(SupplierId, SupplierName),
            new LayananReff(LayananId, LayananName),
            "Integration Test DO",
            DeliveryOrderStatusEnum.Draft,
            0m, 0m, 0m, 0m, 0m, 0m, 0m,
            AuditInfoType.Default,
            AuditTrailType.Create(UserId, _now),
            items);
    }

    private static DeliveryOrderItemType CreateItem(
        int noUrut,
        string brgId,
        string satuanId,
        int konversi,
        decimal harga,
        string noBatch,
        DateTime tglEd,
        decimal qtyDiterima,
        bool isBonus)
    {
        return DeliveryOrderItemType.Create(
            noUrut,
            new BrgReff(brgId, "Obat Uji"),
            new SatuanType(satuanId, satuanId),
            konversi,
            harga,
            diskon: 0m,
            taxPercentage: 0m,
            noBatch,
            tglEd,
            DeliveryInspectionType.Create(qtyDiterima, qtyDiterima, 0m, string.Empty, isBonus, string.Empty, 0),
            referenceDate: new DateTime(2026, 10, 15, 10, 0, 0));
    }

    private Dictionary<string, int> GetStokV2TableCounts()
    {
        string[] tables =
        [
            "BILRG_StokBatch",
            "BILRG_StokLokasi",
            "BILRG_StokMutasi",
            "BILRG_StokLegacyScope",
            "BILRG_StokLegacyBinding"
        ];

        using var conn = new SqlConnection(ConnStringHelper.Get(_db.Value));
        conn.Open();
        return tables.ToDictionary(
            t => t,
            t => conn.ExecuteScalar<int>($"SELECT COUNT(*) FROM {t}"));
    }
}
