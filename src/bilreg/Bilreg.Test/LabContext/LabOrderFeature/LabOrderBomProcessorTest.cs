using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.ChargeContext.TarifFeature;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.InventoryContext.PakaiBrgFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.LabContext.LabOrderFeature;

public class LabOrderBomProcessorTest
{
    private readonly Mock<ITarifBarangRepo> _tarifBarangRepo = new();
    private readonly Mock<IBrgRepo> _brgRepo = new();
    private readonly Mock<ILegacyStockReadPort> _legacyStockReadPort = new();
    private readonly Mock<IPakaiBrgInternalService> _pakaiBrgInternalService = new();
    private readonly Mock<ITindakanBarangRepo> _tindakanBarangRepo = new();

    private readonly LabOrderBomProcessor _sut;

    public LabOrderBomProcessorTest()
    {
        _sut = new LabOrderBomProcessor(
            _tarifBarangRepo.Object,
            _brgRepo.Object,
            _legacyStockReadPort.Object,
            _pakaiBrgInternalService.Object,
            _tindakanBarangRepo.Object);
    }

    [Fact]
    public void PreviewRequirements_WhenStockSufficient_ReturnsSufficientTrue()
    {
        // Arrange
        var order = CreateLabOrder("TRF-01");
        _tarifBarangRepo.Setup(x => x.ListData(It.Is<ITarifKey>(k => k.TarifId == "TRF-01")))
            .Returns([new TarifBarangType("TRF-01", 1, "BRG-01", "Reagen A", "PCS", "Pcs", 2m)]);

        _brgRepo.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "BRG-01")))
            .Returns(MayBe.From<IBrg>(CreateBrg("BRG-01", "Reagen A", "PCS")));

        _legacyStockReadPort.Setup(x => x.ListBalancesAtLocation("BRG-01", "LAB-01"))
            .Returns([CreateBalance("BRG-01", "LAB-01", 5m)]);

        // Act
        var result = _sut.PreviewRequirements(order, "LAB-01");

        // Assert
        result.Should().HaveCount(1);
        result[0].BrgId.Should().Be("BRG-01");
        result[0].QtyKecilRequested.Should().Be(2m);
        result[0].QtyAvailable.Should().Be(5m);
        result[0].IsStockSufficient.Should().BeTrue();
    }

    [Fact]
    public void PreviewRequirements_WhenMultiItemSameBrgId_AggregatesQtyAndDetectsInsufficient()
    {
        // Arrange
        var order = CreateLabOrder("TRF-01", "TRF-02");
        _tarifBarangRepo.Setup(x => x.ListData(It.Is<ITarifKey>(k => k.TarifId == "TRF-01")))
            .Returns([new TarifBarangType("TRF-01", 1, "BRG-01", "Tabung EDTA", "PCS", "Pcs", 2m)]);
        _tarifBarangRepo.Setup(x => x.ListData(It.Is<ITarifKey>(k => k.TarifId == "TRF-02")))
            .Returns([new TarifBarangType("TRF-02", 1, "BRG-01", "Tabung EDTA", "PCS", "Pcs", 3m)]);

        _brgRepo.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "BRG-01")))
            .Returns(MayBe.From<IBrg>(CreateBrg("BRG-01", "Tabung EDTA", "PCS")));

        // Available is 4, but total requested across TRF-01 (2) + TRF-02 (3) = 5
        _legacyStockReadPort.Setup(x => x.ListBalancesAtLocation("BRG-01", "LAB-01"))
            .Returns([CreateBalance("BRG-01", "LAB-01", 4m)]);

        // Act
        var result = _sut.PreviewRequirements(order, "LAB-01");

        // Assert
        result.Should().HaveCount(1);
        result[0].QtyKecilRequested.Should().Be(5m);
        result[0].QtyAvailable.Should().Be(4m);
        result[0].IsStockSufficient.Should().BeFalse();
    }

    [Fact]
    public async Task ValidateAndDeductOnCharge_WhenOneItemInsufficient_RejectsAllWithoutDeductionOrDbWrite()
    {
        // Arrange
        var order = CreateLabOrder("TRF-01");
        _tindakanBarangRepo.Setup(x => x.ListByTindakanId(order.OrderId)).Returns([]);

        _tarifBarangRepo.Setup(x => x.ListData(It.Is<ITarifKey>(k => k.TarifId == "TRF-01")))
            .Returns([
                new TarifBarangType("TRF-01", 1, "BRG-01", "Reagen Cukup", "PCS", "Pcs", 2m),
                new TarifBarangType("TRF-01", 2, "BRG-02", "Reagen Kurang", "PCS", "Pcs", 5m)
            ]);

        _brgRepo.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "BRG-01")))
            .Returns(MayBe.From<IBrg>(CreateBrg("BRG-01", "Reagen Cukup", "PCS")));
        _brgRepo.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "BRG-02")))
            .Returns(MayBe.From<IBrg>(CreateBrg("BRG-02", "Reagen Kurang", "PCS")));

        _legacyStockReadPort.Setup(x => x.ListBalancesAtLocation("BRG-01", "LAB-01"))
            .Returns([CreateBalance("BRG-01", "LAB-01", 10m)]);
        _legacyStockReadPort.Setup(x => x.ListBalancesAtLocation("BRG-02", "LAB-01"))
            .Returns([CreateBalance("BRG-02", "LAB-01", 3m)]);

        // Act
        var result = await _sut.ValidateAndDeductOnCharge(order, "LAB-01", "USR-01", CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.PakaiBrgId.Should().BeEmpty();
        result.InsufficientItems.Should().HaveCount(1);
        result.InsufficientItems[0].BrgId.Should().Be("BRG-02");
        result.ShortfallMessage.Should().Contain("Reagen Kurang");

        _pakaiBrgInternalService.Verify(
            x => x.CreateFromTindakan(It.IsAny<PakaiBrgCreateFromTindakanCommand>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _tindakanBarangRepo.Verify(
            x => x.Insert(It.IsAny<IEnumerable<TindakanBarangType>>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task ValidateAndDeductOnCharge_WhenAllSufficient_DeductsAndInsertsTindakanBarangNonBilling()
    {
        // Arrange
        var order = CreateLabOrder("TRF-01");
        _tindakanBarangRepo.Setup(x => x.ListByTindakanId(order.OrderId)).Returns([]);

        _tarifBarangRepo.Setup(x => x.ListData(It.Is<ITarifKey>(k => k.TarifId == "TRF-01")))
            .Returns([new TarifBarangType("TRF-01", 1, "BRG-01", "Reagen A", "BOX", "Box", 1m)]);

        var brg = CreateBrg("BRG-01", "Reagen A", "PCS", ("BOX", 10));
        _brgRepo.Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == "BRG-01")))
            .Returns(MayBe.From<IBrg>(brg));

        _legacyStockReadPort.Setup(x => x.ListBalancesAtLocation("BRG-01", "LAB-01"))
            .Returns([CreateBalance("BRG-01", "LAB-01", 15m)]);

        _pakaiBrgInternalService
            .Setup(x => x.CreateFromTindakan(It.IsAny<PakaiBrgCreateFromTindakanCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PakaiBrgCreateFromTindakanResult("PK-001", DateTime.UtcNow, 1000m, 1, []));

        // Act
        var result = await _sut.ValidateAndDeductOnCharge(order, "LAB-01", "USR-01", CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.PakaiBrgId.Should().Be("PK-001");
        result.InsufficientItems.Should().BeEmpty();

        _pakaiBrgInternalService.Verify(
            x => x.CreateFromTindakan(
                It.Is<PakaiBrgCreateFromTindakanCommand>(c =>
                    c.LayananId == "LAB-01" &&
                    c.UserId == "USR-01" &&
                    c.KeteranganHeader.StartsWith("LAB:") &&
                    c.ListItem.Any(i => i.BrgId == "BRG-01" && i.Qty == 10m)),
                It.IsAny<CancellationToken>()),
            Times.Once);

        _tindakanBarangRepo.Verify(
            x => x.Insert(
                It.Is<IEnumerable<TindakanBarangType>>(rows =>
                    rows.Count() == 1 &&
                    rows.First().TindakanId == order.OrderId &&
                    rows.First().QtyKecilRequested == 10m &&
                    rows.First().QtyKecilDeducted == 10m &&
                    rows.First().QtyKecilPending == 0m &&
                    rows.First().IsChargeBarang == false &&
                    rows.First().TrsBillingId == string.Empty &&
                    rows.First().PakaiBrgId == "PK-001"),
                "USR-01"),
            Times.Once);
    }

    [Fact]
    public async Task ValidateAndDeductOnCharge_WhenNoBom_SkipsDeductionAndReturnsSuccess()
    {
        // Arrange
        var order = CreateLabOrder("TRF-NO-BOM");
        _tindakanBarangRepo.Setup(x => x.ListByTindakanId(order.OrderId)).Returns([]);
        _tarifBarangRepo.Setup(x => x.ListData(It.Is<ITarifKey>(k => k.TarifId == "TRF-NO-BOM")))
            .Returns([]);

        // Act
        var result = await _sut.ValidateAndDeductOnCharge(order, "LAB-01", "USR-01", CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.PakaiBrgId.Should().BeEmpty();
        _pakaiBrgInternalService.Verify(
            x => x.CreateFromTindakan(It.IsAny<PakaiBrgCreateFromTindakanCommand>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _tindakanBarangRepo.Verify(
            x => x.Insert(It.IsAny<IEnumerable<TindakanBarangType>>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task ValidateAndDeductOnCharge_WhenActiveTindakanBarangExists_ReturnsSuccessIdempotently()
    {
        // Arrange
        var order = CreateLabOrder("TRF-01");
        _tindakanBarangRepo.Setup(x => x.ListByTindakanId(order.OrderId))
            .Returns([
                new TindakanBarangType(
                    "TBG-01", order.OrderId, 1, "BRG-01", "PCS", 2m, "PCS", 2m, 2m, 0m,
                    false, 0m, "PK-EXISTING", string.Empty, false)
            ]);

        // Act
        var result = await _sut.ValidateAndDeductOnCharge(order, "LAB-01", "USR-01", CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.PakaiBrgId.Should().Be("PK-EXISTING");
        _pakaiBrgInternalService.Verify(
            x => x.CreateFromTindakan(It.IsAny<PakaiBrgCreateFromTindakanCommand>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ReverseOnCancel_WhenActiveTindakanBarangExists_VoidsPakaiBrgAndMarksVoid()
    {
        // Arrange
        var order = CreateLabOrder("TRF-01");
        _tindakanBarangRepo.Setup(x => x.ListByTindakanId(order.OrderId))
            .Returns([
                new TindakanBarangType(
                    "TBG-01", order.OrderId, 1, "BRG-01", "PCS", 2m, "PCS", 2m, 2m, 0m,
                    false, 0m, "PK-001", string.Empty, false),
                new TindakanBarangType(
                    "TBG-02", order.OrderId, 2, "BRG-02", "PCS", 1m, "PCS", 1m, 1m, 0m,
                    false, 0m, "PK-001", string.Empty, false)
            ]);

        _pakaiBrgInternalService
            .Setup(x => x.VoidFromTindakan(It.IsAny<PakaiBrgVoidFromTindakanCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PakaiBrgVoidFromTindakanResult("PK-001", true, DateTime.UtcNow, "Salah input"));

        // Act
        await _sut.ReverseOnCancel(order, "USR-01", "Salah input", DateTime.UtcNow, CancellationToken.None);

        // Assert
        _pakaiBrgInternalService.Verify(
            x => x.VoidFromTindakan(
                It.Is<PakaiBrgVoidFromTindakanCommand>(c =>
                    c.PakaiBrgId == "PK-001" &&
                    c.UserId == "USR-01" &&
                    c.AlasanVoid == "Salah input"),
                It.IsAny<CancellationToken>()),
            Times.Once);

        _tindakanBarangRepo.Verify(x => x.MarkVoid(order.OrderId, "USR-01"), Times.Once);
    }

    private static LabOrderModel CreateLabOrder(params string[] tarifIds)
    {
        var items = tarifIds
            .Select((t, idx) => LabOrderItemModel.Create(
                testDefinitionId: $"TD-{t}",
                labTestCode: t,
                labTestName: $"Test {t}",
                tarifId: t,
                tarifCode: t,
                tarifName: $"Tarif {t}",
                tubeType: VacutainerTypeEnum.Edta,
                specimenType: "Darah",
                requiredTubeCount: 1) with { ItemNo = idx + 1 })
            .ToList();

        var d = LabOrderModel.Default;
        return LabOrderModel.Load(
            orderId: "LBO-001",
            emrOrderId: "EMR-001",
            orderNo: "LAB-2026-001",
            orderSource: LabOrderSourceEnum.Emr,
            labOrderStatus: LabOrderStatusEnum.Ordered,
            lastBillingReleaseStatus: BillingReleaseValidationStatusEnum.NotChecked,
            owareStatus: OwareStatusEnum.Pending,
            patient: new PatientSnapshotType("REG-001", "PAS-001", "Pasien Test", new DateTime(1990, 1, 1), "L", 36),
            executionRegId: "REG-001",
            deferredInfo: d.DeferredInfo,
            billingTindakanId: string.Empty,
            billingLastError: string.Empty,
            collectionInfo: d.CollectionInfo,
            lastBillingReleaseCheckAt: d.LastBillingReleaseCheckAt,
            lastBillingReleaseCheckUserId: string.Empty,
            lastBillingReleaseMessage: string.Empty,
            releasedDate: d.ReleasedDate,
            releasedUserId: string.Empty,
            releaseNote: string.Empty,
            cancelledReason: string.Empty,
            cancelledDate: d.CancelledDate,
            cancelledUserId: string.Empty,
            terminationReason: string.Empty,
            terminationDate: d.TerminationDate,
            terminationUserId: string.Empty,
            auditTrail: d.AuditTrail,
            items: items,
            itemComponents: []);
    }

    private static IBrg CreateBrg(string brgId, string brgName, string satuanKecilId, params (string SatuanId, int Konversi)[] extraSatuans)
    {
        var mock = new Mock<IBrg>();
        mock.Setup(x => x.BrgId).Returns(brgId);
        mock.Setup(x => x.BrgName).Returns(brgName);
        mock.Setup(x => x.SatuanKecil).Returns(new SatuanType(satuanKecilId, satuanKecilId));
        var listSatuan = extraSatuans
            .Select(s => new BrgSatuanType(new SatuanType(s.SatuanId, s.SatuanId), s.Konversi))
            .ToList();
        mock.Setup(x => x.ListSatuan).Returns(listSatuan);
        return mock.Object;
    }

    private static LegacyStockBalanceReadModel CreateBalance(string brgId, string layananId, decimal qtySisa)
        => new(
            LegacyStokId: "STK-01",
            BrgId: brgId,
            BrgMasukReffId: "BM-01",
            LayananId: layananId,
            TglEd: DateTime.Today.AddMonths(6),
            NoBatch: "BATCH-01",
            QtySisa: qtySisa,
            Hpp: 1000m,
            TglMasuk: DateTime.Today.AddDays(-1));
}
