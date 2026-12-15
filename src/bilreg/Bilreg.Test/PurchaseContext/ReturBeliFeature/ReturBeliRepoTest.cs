using Bilreg.Application.PurchaseContext.ReturBeliFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.PurchaseContext.PurchaseOrderFeature;
using Bilreg.Domain.PurchaseContext.ReturBeliFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Infrastructure.PurchaseContext.ReturBeliFeature;
using FluentAssertions;
using Moq;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.PurchaseContext.ReturBeliFeature;

public class ReturBeliRepoTest
{
    private const string ReturBeliId = "RB2610001A";
    private const string DoReffId = "DM0114280A";
    private const string SupplierId = "SUP001";
    private const string SupplierName = "PT Kimia Farma";
    private const string GudangId = "GDFAR";
    private const string GudangName = "Gudang Farmasi Utama";
    private const string UserId = "USR01";

    private readonly Mock<IReturBeliDal> _dalMock;
    private readonly Mock<IReturBeliItemDal> _itemDalMock;
    private readonly ReturBeliRepo _sut;

    public ReturBeliRepoTest()
    {
        _dalMock = new Mock<IReturBeliDal>();
        _itemDalMock = new Mock<IReturBeliItemDal>();
        _sut = new ReturBeliRepo(_dalMock.Object, _itemDalMock.Object);
    }

    private static ReturBeliModel BuildDraftModel(decimal pembulatan = 0m)
    {
        var refDate = new DateTime(2026, 10, 15, 10, 0, 0);
        var model = ReturBeliModel.Create(
            new PartnerReff(SupplierId, SupplierName),
            new LayananReff(GudangId, GudangName),
            DoReffId,
            "Barang mendekati kedaluwarsa",
            KompensasiReturEnum.PotongHutang,
            0m,
            UserId,
            refDate);

        model.AddItem(
            new BrgReff("BRG001", "Paracetamol 500mg"),
            new SatuanType("BOX", "Box"),
            10,
            2m,
            "BATCH-01",
            new DateTime(2027, 12, 31),
            50000m,
            11m);

        if (pembulatan != 0m)
            model.SetPembulatan(pembulatan);

        return model;
    }

    [Fact]
    public void SaveChanges_NewDraftModel_InsertsHeaderAndItems()
    {
        var model = BuildDraftModel(-100m);
        _dalMock.Setup(x => x.GetData(It.IsAny<IReturBeliKey>())).Returns((ReturBeliDto)null!);

        ReturBeliDto? capturedHeader = null;
        List<ReturBeliItemDto>? capturedItems = null;
        _dalMock.Setup(x => x.Insert(It.IsAny<ReturBeliDto>()))
            .Callback<ReturBeliDto>(dto => capturedHeader = dto);
        _itemDalMock.Setup(x => x.Insert(It.IsAny<IEnumerable<ReturBeliItemDto>>()))
            .Callback<IEnumerable<ReturBeliItemDto>>(items => capturedItems = items.ToList());

        _sut.SaveChanges(model);

        _dalMock.Verify(x => x.Insert(It.IsAny<ReturBeliDto>()), Times.Once);
        _dalMock.Verify(x => x.Update(It.IsAny<ReturBeliDto>()), Times.Never);
        _itemDalMock.Verify(x => x.Delete(model), Times.Once);
        _itemDalMock.Verify(x => x.Insert(It.IsAny<IEnumerable<ReturBeliItemDto>>()), Times.Once);

        capturedHeader.Should().NotBeNull();
        capturedHeader!.ReturBeliId.Should().Be(model.ReturBeliId);
        capturedHeader.SupplierId.Should().Be(SupplierId);
        capturedHeader.GudangId.Should().Be(GudangId);
        capturedHeader.DoReffId.Should().Be(DoReffId);
        capturedHeader.AlasanRetur.Should().Be("Barang mendekati kedaluwarsa");
        capturedHeader.Kompensasi.Should().Be("PotongHutang");
        capturedHeader.Status.Should().Be("Draft");
        capturedHeader.SubTotal.Should().Be(100000m);
        capturedHeader.TaxTotal.Should().Be(11000m);
        capturedHeader.Pembulatan.Should().Be(-100m);
        capturedHeader.GrandTotal.Should().Be(110900m);
        capturedHeader.CreatedBy.Should().Be(UserId);
        capturedHeader.ConfirmedAt.Should().BeNull();
        capturedHeader.VoidedAt.Should().BeNull();

        capturedItems.Should().HaveCount(1);
        var itemDto = capturedItems![0];
        itemDto.ReturBeliId.Should().Be(model.ReturBeliId);
        itemDto.NoUrut.Should().Be(1);
        itemDto.BrgId.Should().Be("BRG001");
        itemDto.SatuanId.Should().Be("BOX");
        itemDto.Konversi.Should().Be(10);
        itemDto.Qty.Should().Be(2m);
        itemDto.QtyDasar.Should().Be(20m);
        itemDto.NoBatch.Should().Be("BATCH-01");
        itemDto.TglEd.Should().Be(new DateTime(2027, 12, 31));
        itemDto.HargaRetur.Should().Be(50000m);
        itemDto.SubTotal.Should().Be(100000m);
        itemDto.TaxPercentage.Should().Be(11m);
        itemDto.Tax.Should().Be(11000m);
        itemDto.Total.Should().Be(111000m);
    }

    [Fact]
    public void SaveChanges_ExistingConfirmedModel_UpdatesHeaderAndReplacesItems()
    {
        var model = BuildDraftModel();
        var confirmTime = new DateTime(2026, 10, 15, 11, 30, 0);
        model.Confirm("SPV01", confirmTime);

        _dalMock.Setup(x => x.GetData(It.IsAny<IReturBeliKey>()))
            .Returns(new ReturBeliDto { ReturBeliId = model.ReturBeliId });
        _itemDalMock.Setup(x => x.ListData(It.IsAny<IReturBeliKey>())).Returns([]);

        ReturBeliDto? capturedHeader = null;
        _dalMock.Setup(x => x.Update(It.IsAny<ReturBeliDto>()))
            .Callback<ReturBeliDto>(dto => capturedHeader = dto);

        _sut.SaveChanges(model);

        _dalMock.Verify(x => x.Update(It.IsAny<ReturBeliDto>()), Times.Once);
        _dalMock.Verify(x => x.Insert(It.IsAny<ReturBeliDto>()), Times.Never);
        _itemDalMock.Verify(x => x.Delete(model), Times.Once);
        _itemDalMock.Verify(x => x.Insert(It.IsAny<IEnumerable<ReturBeliItemDto>>()), Times.Once);

        capturedHeader.Should().NotBeNull();
        capturedHeader!.Status.Should().Be("Confirmed");
        capturedHeader.ConfirmedBy.Should().Be("SPV01");
        capturedHeader.ConfirmedAt.Should().Be(confirmTime);
        capturedHeader.ModifiedBy.Should().Be("SPV01");
        capturedHeader.ModifiedAt.Should().Be(confirmTime);
        capturedHeader.VoidedAt.Should().BeNull();
    }

    [Fact]
    public void SaveChanges_ExistingVoidedModel_MapsVoidedAuditAndVoidReason()
    {
        var model = BuildDraftModel();
        model.Confirm("SPV01", new DateTime(2026, 10, 15, 11, 0, 0));
        var voidTime = new DateTime(2026, 10, 15, 14, 0, 0);
        model.VoidConfirmed("SPV02", voidTime, "Salah input qty retur");

        _dalMock.Setup(x => x.GetData(It.IsAny<IReturBeliKey>()))
            .Returns(new ReturBeliDto { ReturBeliId = model.ReturBeliId });
        _itemDalMock.Setup(x => x.ListData(It.IsAny<IReturBeliKey>())).Returns([]);

        ReturBeliDto? capturedHeader = null;
        _dalMock.Setup(x => x.Update(It.IsAny<ReturBeliDto>()))
            .Callback<ReturBeliDto>(dto => capturedHeader = dto);

        _sut.SaveChanges(model);

        capturedHeader.Should().NotBeNull();
        capturedHeader!.Status.Should().Be("Voided");
        capturedHeader.VoidedBy.Should().Be("SPV02");
        capturedHeader.VoidedAt.Should().Be(voidTime);
        capturedHeader.VoidReason.Should().Be("Salah input qty retur");
    }

    [Fact]
    public void LoadEntity_WhenNotFound_ReturnsNone()
    {
        _dalMock.Setup(x => x.GetData(It.IsAny<IReturBeliKey>())).Returns((ReturBeliDto)null!);

        var result = _sut.LoadEntity(ReturBeliModel.Key(ReturBeliId));

        result.HasValue.Should().BeFalse();
    }

    [Fact]
    public void LoadEntity_WhenFoundConfirmed_MapsAllAggregateFieldsAndUserNames()
    {
        var createdAt = new DateTime(2026, 10, 15, 9, 0, 0);
        var modifiedAt = new DateTime(2026, 10, 15, 10, 0, 0);
        var confirmedAt = new DateTime(2026, 10, 15, 11, 0, 0);

        _dalMock.Setup(x => x.GetData(It.IsAny<IReturBeliKey>())).Returns(new ReturBeliDto
        {
            ReturBeliId = ReturBeliId,
            ReturBeliDate = createdAt,
            SupplierId = SupplierId,
            SupplierName = SupplierName,
            GudangId = GudangId,
            GudangName = GudangName,
            DoReffId = DoReffId,
            AlasanRetur = "Kemasan rusak",
            Kompensasi = "TukarBarang",
            Status = "Confirmed",
            SubTotal = 100000m,
            TaxTotal = 11000m,
            Pembulatan = -50m,
            GrandTotal = 110950m,
            CreatedBy = UserId,
            CreatedAt = createdAt,
            CreatedUserName = "Petugas Gudang",
            ModifiedBy = "SPV01",
            ModifiedAt = modifiedAt,
            ModifiedUserName = "Supervisor Farmasi",
            ConfirmedBy = "SPV01",
            ConfirmedAt = confirmedAt,
            ConfirmedUserName = "Supervisor Farmasi"
        });

        _itemDalMock.Setup(x => x.ListData(It.IsAny<IReturBeliKey>())).Returns(
        [
            new ReturBeliItemDto
            {
                ReturBeliId = ReturBeliId,
                NoUrut = 1,
                BrgId = "BRG001",
                BrgName = "Paracetamol 500mg",
                SatuanId = "BOX",
                SatuanName = "Box",
                Konversi = 10,
                Qty = 2m,
                QtyDasar = 20m,
                NoBatch = "B-001",
                TglEd = new DateTime(2027, 12, 31),
                HargaRetur = 50000m,
                SubTotal = 100000m,
                TaxPercentage = 11m,
                Tax = 11000m,
                Total = 111000m
            }
        ]);

        var result = _sut.LoadEntity(ReturBeliModel.Key(ReturBeliId));

        result.HasValue.Should().BeTrue();
        var model = result.Value;
        model.ReturBeliId.Should().Be(ReturBeliId);
        model.Supplier.Should().Be(new PartnerReff(SupplierId, SupplierName));
        model.Gudang.Should().Be(new LayananReff(GudangId, GudangName));
        model.DoReffId.Should().Be(DoReffId);
        model.AlasanRetur.Should().Be("Kemasan rusak");
        model.Kompensasi.Should().Be(KompensasiReturEnum.TukarBarang);
        model.Status.Should().Be(ReturBeliStatusEnum.Confirmed);
        model.Pembulatan.Should().Be(-50m);
        model.GrandTotal.Should().Be(110950m);
        model.AuditTrail.Created.UserId.Should().Be(UserId);
        model.AuditTrail.Modified.UserId.Should().Be("SPV01");
        model.Confirmed.UserId.Should().Be("SPV01");
        model.Confirmed.Timestamp.Should().Be(confirmedAt);
        model.CreatedUserName.Should().Be("Petugas Gudang");
        model.ModifiedUserName.Should().Be("Supervisor Farmasi");
        model.ConfirmedUserName.Should().Be("Supervisor Farmasi");
        model.ListItem.Should().HaveCount(1);
    }

    [Fact]
    public void LoadEntity_WhenFoundVoided_MapsVoidedAuditAndVoidReason()
    {
        var createdAt = new DateTime(2026, 10, 15, 9, 0, 0);
        var voidedAt = new DateTime(2026, 10, 15, 13, 0, 0);

        _dalMock.Setup(x => x.GetData(It.IsAny<IReturBeliKey>())).Returns(new ReturBeliDto
        {
            ReturBeliId = ReturBeliId,
            ReturBeliDate = createdAt,
            SupplierId = SupplierId,
            SupplierName = SupplierName,
            GudangId = GudangId,
            GudangName = GudangName,
            AlasanRetur = "Rusak",
            Kompensasi = "PengembalianTunai",
            Status = "Voided",
            CreatedBy = UserId,
            CreatedAt = createdAt,
            VoidedBy = "SPV02",
            VoidedAt = voidedAt,
            VoidedUserName = "Kepala Gudang",
            VoidReason = "Dibatalkan karena revisi"
        });
        _itemDalMock.Setup(x => x.ListData(It.IsAny<IReturBeliKey>())).Returns([]);

        var result = _sut.LoadEntity(ReturBeliModel.Key(ReturBeliId));

        result.HasValue.Should().BeTrue();
        var model = result.Value;
        model.Status.Should().Be(ReturBeliStatusEnum.Voided);
        model.Kompensasi.Should().Be(KompensasiReturEnum.PengembalianTunai);
        model.AuditTrail.Voided.UserId.Should().Be("SPV02");
        model.AuditTrail.Voided.Timestamp.Should().Be(voidedAt);
        model.VoidedUserName.Should().Be("Kepala Gudang");
        model.VoidReason.Should().Be("Dibatalkan karena revisi");
    }

    [Fact]
    public void ListData_MapsDtosToReturBeliView()
    {
        var periode = new Periode(new DateTime(2026, 10, 1), new DateTime(2026, 10, 31));
        _dalMock.Setup(x => x.ListData(periode)).Returns(
        [
            new ReturBeliDto
            {
                ReturBeliId = ReturBeliId,
                ReturBeliDate = new DateTime(2026, 10, 15),
                SupplierId = SupplierId,
                SupplierName = SupplierName,
                GudangId = GudangId,
                GudangName = GudangName,
                DoReffId = DoReffId,
                AlasanRetur = "Expired",
                Kompensasi = "PotongHutang",
                Status = "Confirmed",
                SubTotal = 100000m,
                TaxTotal = 11000m,
                Pembulatan = 0m,
                GrandTotal = 111000m
            }
        ]);

        var result = _sut.ListData(periode);

        result.HasValue.Should().BeTrue();
        var list = result.Value.ToList();
        list.Should().HaveCount(1);
        list[0].ReturBeliId.Should().Be(ReturBeliId);
        list[0].Status.Should().Be(ReturBeliStatusEnum.Confirmed);
        list[0].Kompensasi.Should().Be(KompensasiReturEnum.PotongHutang);
        list[0].GrandTotal.Should().Be(111000m);
    }
}
