using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature.UseCases;
using Bilreg.Application.PurchaseContext.PurchaseOrderFeature;
using Bilreg.Application.PurchaseContext.ReturBeliFeature;
using Bilreg.Application.PurchaseContext.ReturBeliFeature.UseCases;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.BrgContext.KlasifikasiFeature;
using Bilreg.Domain.PurchaseContext.PurchaseOrderFeature;
using Bilreg.Domain.PurchaseContext.ReturBeliFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using MediatR;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.PurchaseContext.ReturBeliFeature;

public class ReturBeliCommandTest
{
    private const string SupplierId = "SUP001";
    private const string GudangId = "GDFAR";
    private const string BrgId = "BRG001";
    private const string UserId = "USR01";

    private readonly Mock<IReturBeliRepo> _repoMock = new();
    private readonly Mock<IPartnerRepo> _partnerRepoMock = new();
    private readonly Mock<ILayananRepo> _layananRepoMock = new();
    private readonly Mock<IBrgRepo> _brgRepoMock = new();
    private readonly Mock<IReturBeliQueryDal> _queryDalMock = new();
    private readonly Mock<IMediator> _mediatorMock = new();
    private readonly Mock<ITglJamProvider> _clockMock = new();
    private readonly DateTime _now = new(2026, 12, 11, 9, 30, 0);

    public ReturBeliCommandTest()
    {
        _clockMock.Setup(x => x.Now).Returns(_now);

        _partnerRepoMock
            .Setup(x => x.LoadEntity(It.IsAny<IPartnerKey>()))
            .Returns(MayBe<PartnerType>.Some(new PartnerType(SupplierId, "PT Farmasi Jaya")));

        _layananRepoMock
            .Setup(x => x.LoadEntity(It.IsAny<ILayananKey>()))
            .Returns(MayBe<LayananType>.Some(LayananType.Default with
            {
                LayananId = GudangId,
                LayananName = "Gudang Farmasi"
            }));

        _brgRepoMock
            .Setup(x => x.LoadEntity(It.IsAny<IBrgKey>()))
            .Returns(MayBe<IBrg>.Some(CreateActiveBarang()));

        _queryDalMock
            .Setup(x => x.GetConfirmedDoReference(It.IsAny<string>()))
            .Returns((string doId) => new ReturBeliConfirmedDoReferenceDto
            {
                DoId = doId,
                SupplierId = SupplierId
            });
    }

    private static BarangModel CreateActiveBarang(bool isAktif = true) => BarangModel.Create(
        brgId: BrgId,
        brgName: "Paracetamol 500mg",
        isAktif: isAktif,
        ketBarang: "Obat",
        groupRek: GroupRekType.Default.ToReff(),
        groupRekDk: GroupRekDkType.Default,
        pabrik: new PabrikReff("PAB01", "Pabrik A"),
        satuanKecil: new SatuanType("TAB", "Tablet"),
        satuanBesar: new SatuanType("BOX", "Box"),
        konversi: 10);

    private static ReturBeliModel CreateDraftModel(
        string id = "RB0000001A",
        bool withItem = true,
        string doReffId = "DM0000001A")
    {
        var model = new ReturBeliModel(
            returBeliId: id,
            returBeliDate: new DateTime(2026, 12, 10),
            supplier: new PartnerReff(SupplierId, "PT Farmasi Jaya"),
            gudang: new LayananReff(GudangId, "Gudang Farmasi"),
            doReffId: doReffId,
            alasanRetur: "Mendekati ED",
            kompensasi: KompensasiReturEnum.PotongHutang,
            status: ReturBeliStatusEnum.Draft,
            subTotal: 0m,
            taxTotal: 0m,
            pembulatan: 0m,
            grandTotal: 0m,
            confirmed: AuditInfoType.Default,
            auditTrail: AuditTrailType.Create(UserId, new DateTime(2026, 12, 10)),
            voidReason: string.Empty,
            items: []);

        if (withItem)
        {
            model.AddItem(
                new BrgReff(BrgId, "Paracetamol 500mg"),
                new SatuanType("BOX", "Box"),
                10,
                2m,
                "BATCH-01",
                new DateTime(2027, 1, 31),
                50000m,
                11m);
        }

        return model;
    }

    [Fact]
    public async Task CreateDraft_ValidRequest_SavesDraftAndCalculatesTotals()
    {
        ReturBeliModel? saved = null;
        _repoMock.Setup(x => x.SaveChanges(It.IsAny<ReturBeliModel>()))
            .Callback<ReturBeliModel>(m => saved = m);

        var handler = new ReturBeliCreateDraftHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _clockMock.Object);

        var cmd = new ReturBeliCreateDraftCommand(
            SupplierId: SupplierId,
            GudangId: GudangId,
            AlasanRetur: "Barang rusak kemasan",
            Kompensasi: KompensasiReturEnum.PotongHutang,
            UserId: UserId,
            Items:
            [
                new ReturBeliItemCommand(BrgId, "BOX", 2m, 50000m, 11m, "B01", new DateTime(2027, 6, 1))
            ],
            DoReffId: "DM0000001A",
            Pembulatan: -1000m);

        var res = await handler.Handle(cmd, CancellationToken.None);

        res.ReturBeliId.Should().StartWith("RB").And.EndWith("A");
        saved.Should().NotBeNull();
        saved!.Status.Should().Be(ReturBeliStatusEnum.Draft);
        saved.ListItem.Should().HaveCount(1);
        var item = saved.ListItem.First();
        item.Konversi.Should().Be(10);
        item.QtyDasar.Should().Be(20m);
        saved.SubTotal.Should().Be(100000m);
        saved.TaxTotal.Should().Be(11000m);
        saved.Pembulatan.Should().Be(-1000m);
        saved.GrandTotal.Should().Be(110000m);
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Once);
    }

    [Fact]
    public async Task CreateDraft_InactiveSupplier_ThrowsAndDoesNotSave()
    {
        _partnerRepoMock
            .Setup(x => x.LoadEntity(It.IsAny<IPartnerKey>()))
            .Returns(MayBe<PartnerType>.None);

        var handler = new ReturBeliCreateDraftHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _clockMock.Object);

        var cmd = new ReturBeliCreateDraftCommand(
            SupplierId, GudangId, "Rusak", KompensasiReturEnum.PotongHutang, UserId,
            [new ReturBeliItemCommand(BrgId, "TAB", 1m, 5000m)]);

        var act = async () => await handler.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Pemasok*");
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }

    [Fact]
    public async Task CreateDraft_InactiveItem_ThrowsAndDoesNotSave()
    {
        _brgRepoMock
            .Setup(x => x.LoadEntity(It.IsAny<IBrgKey>()))
            .Returns(MayBe<IBrg>.Some(CreateActiveBarang(isAktif: false)));

        var handler = new ReturBeliCreateDraftHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _clockMock.Object);

        var cmd = new ReturBeliCreateDraftCommand(
            SupplierId, GudangId, "Rusak", KompensasiReturEnum.PotongHutang, UserId,
            [new ReturBeliItemCommand(BrgId, "TAB", 1m, 5000m)],
            DoReffId: "DM0000001A");

        var act = async () => await handler.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*non-aktif*");
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }

    [Fact]
    public async Task CreateDraft_InvalidSatuanOrKonversi_ThrowsAndDoesNotSave()
    {
        var handler = new ReturBeliCreateDraftHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _clockMock.Object);

        var cmdWrongSatuan = new ReturBeliCreateDraftCommand(
            SupplierId, GudangId, "Rusak", KompensasiReturEnum.PotongHutang, UserId,
            [new ReturBeliItemCommand(BrgId, "PCS", 1m, 5000m)],
            DoReffId: "DM0000001A");

        var actWrongSatuan = async () => await handler.Handle(cmdWrongSatuan, CancellationToken.None);
        await actWrongSatuan.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Satuan*");

        var cmdWrongKonversi = new ReturBeliCreateDraftCommand(
            SupplierId, GudangId, "Rusak", KompensasiReturEnum.PotongHutang, UserId,
            [new ReturBeliItemCommand(BrgId, "BOX", 1m, 5000m, Konversi: 5)],
            DoReffId: "DM0000001A");

        var actWrongKonversi = async () => await handler.Handle(cmdWrongKonversi, CancellationToken.None);
        await actWrongKonversi.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*konversi*");

        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }

    [Fact]
    public async Task CreateDraft_EmptyDoReffId_ThrowsArgumentExceptionAndDoesNotSave()
    {
        var handler = new ReturBeliCreateDraftHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _clockMock.Object);

        var cmd = new ReturBeliCreateDraftCommand(
            SupplierId, GudangId, "Rusak", KompensasiReturEnum.PotongHutang, UserId,
            [new ReturBeliItemCommand(BrgId, "TAB", 1m, 5000m)],
            DoReffId: "   ");

        var act = async () => await handler.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*Referensi DO wajib*");
        _queryDalMock.Verify(x => x.GetConfirmedDoReference(It.IsAny<string>()), Times.Never);
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }

    [Fact]
    public async Task CreateDraft_DoReffIdExceeds10Chars_ThrowsArgumentExceptionAndDoesNotSave()
    {
        var handler = new ReturBeliCreateDraftHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _clockMock.Object);

        var cmd = new ReturBeliCreateDraftCommand(
            SupplierId, GudangId, "Rusak", KompensasiReturEnum.PotongHutang, UserId,
            [new ReturBeliItemCommand(BrgId, "TAB", 1m, 5000m)],
            DoReffId: "DM000000001A");

        var act = async () => await handler.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*maksimal 10 karakter*");
        _queryDalMock.Verify(x => x.GetConfirmedDoReference(It.IsAny<string>()), Times.Never);
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }

    [Fact]
    public async Task CreateDraft_DoNotFoundOrNotConfirmedOrVoid_ThrowsInvalidOperationAndDoesNotSave()
    {
        _queryDalMock
            .Setup(x => x.GetConfirmedDoReference("DM9999999A"))
            .Returns((ReturBeliConfirmedDoReferenceDto?)null);

        var handler = new ReturBeliCreateDraftHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _clockMock.Object);

        var cmd = new ReturBeliCreateDraftCommand(
            SupplierId, GudangId, "Rusak", KompensasiReturEnum.PotongHutang, UserId,
            [new ReturBeliItemCommand(BrgId, "TAB", 1m, 5000m)],
            DoReffId: "DM9999999A");

        var act = async () => await handler.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*DM9999999A*Confirmed*");
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }

    [Fact]
    public async Task CreateDraft_DoDifferentSupplier_ThrowsInvalidOperationAndDoesNotSave()
    {
        _queryDalMock
            .Setup(x => x.GetConfirmedDoReference("DM0000009A"))
            .Returns(new ReturBeliConfirmedDoReferenceDto
            {
                DoId = "DM0000009A",
                SupplierId = "SUP999"
            });

        var handler = new ReturBeliCreateDraftHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _clockMock.Object);

        var cmd = new ReturBeliCreateDraftCommand(
            SupplierId, GudangId, "Rusak", KompensasiReturEnum.PotongHutang, UserId,
            [new ReturBeliItemCommand(BrgId, "TAB", 1m, 5000m)],
            DoReffId: "DM0000009A");

        var act = async () => await handler.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*SUP999*");
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }

    [Fact]
    public async Task CreateDraft_ValidDoRegardlessOfDoGudang_SucceedsAndSaves()
    {
        const string otherGudangId = "GDIGD";
        _layananRepoMock
            .Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == otherGudangId)))
            .Returns(MayBe<LayananType>.Some(LayananType.Default with
            {
                LayananId = otherGudangId,
                LayananName = "Gudang IGD"
            }));

        ReturBeliModel? saved = null;
        _repoMock.Setup(x => x.SaveChanges(It.IsAny<ReturBeliModel>()))
            .Callback<ReturBeliModel>(m => saved = m);

        var handler = new ReturBeliCreateDraftHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _clockMock.Object);

        var cmd = new ReturBeliCreateDraftCommand(
            SupplierId, otherGudangId, "Retur dari gudang berbeda dengan DO", KompensasiReturEnum.PotongHutang, UserId,
            [new ReturBeliItemCommand(BrgId, "TAB", 1m, 5000m)],
            DoReffId: "DM0000001A");

        var res = await handler.Handle(cmd, CancellationToken.None);

        res.ReturBeliId.Should().StartWith("RB").And.EndWith("A");
        saved.Should().NotBeNull();
        saved!.Status.Should().Be(ReturBeliStatusEnum.Draft);
        saved.Gudang.LayananId.Should().Be(otherGudangId);
        saved.DoReffId.Should().Be("DM0000001A");
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Once);
    }

    [Fact]
    public async Task UpdateDraft_ValidDraft_UpdatesHeaderAndItems()
    {
        var existing = CreateDraftModel();
        _repoMock.Setup(x => x.LoadEntity(It.IsAny<IReturBeliKey>()))
            .Returns(MayBe<ReturBeliModel>.Some(existing));

        ReturBeliModel? saved = null;
        _repoMock.Setup(x => x.SaveChanges(It.IsAny<ReturBeliModel>()))
            .Callback<ReturBeliModel>(m => saved = m);

        var handler = new ReturBeliUpdateDraftHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _clockMock.Object);

        var cmd = new ReturBeliUpdateDraftCommand(
            ReturBeliId: existing.ReturBeliId,
            SupplierId: SupplierId,
            GudangId: GudangId,
            AlasanRetur: "Alasan diperbarui",
            Kompensasi: KompensasiReturEnum.TukarBarang,
            UserId: "USR02",
            Items: [new ReturBeliItemCommand(BrgId, "TAB", 5m, 5000m)],
            DoReffId: "DM0000002A",
            Pembulatan: 500m);

        var res = await handler.Handle(cmd, CancellationToken.None);

        res.Status.Should().Be("Draft");
        saved.Should().NotBeNull();
        saved!.AlasanRetur.Should().Be("Alasan diperbarui");
        saved.Kompensasi.Should().Be(KompensasiReturEnum.TukarBarang);
        saved.ListItem.Should().HaveCount(1);
        saved.ListItem.First().QtyDasar.Should().Be(5m);
        saved.GrandTotal.Should().Be(25500m);
        saved.AuditTrail.Modified.UserId.Should().Be("USR02");
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Once);
    }

    [Fact]
    public async Task UpdateDraft_ConfirmedDocument_ThrowsAndDoesNotSave()
    {
        var existing = CreateDraftModel();
        existing.Confirm(UserId, _now);
        _repoMock.Setup(x => x.LoadEntity(It.IsAny<IReturBeliKey>()))
            .Returns(MayBe<ReturBeliModel>.Some(existing));

        var handler = new ReturBeliUpdateDraftHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _clockMock.Object);

        var cmd = new ReturBeliUpdateDraftCommand(
            existing.ReturBeliId, SupplierId, GudangId, "Update", KompensasiReturEnum.PotongHutang, UserId,
            [new ReturBeliItemCommand(BrgId, "TAB", 1m, 5000m)]);

        var act = async () => await handler.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Confirmed*");
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }

    [Fact]
    public async Task UpdateDraft_EmptyDoReffId_ThrowsArgumentExceptionAndDoesNotSave()
    {
        var existing = CreateDraftModel();
        _repoMock.Setup(x => x.LoadEntity(It.IsAny<IReturBeliKey>()))
            .Returns(MayBe<ReturBeliModel>.Some(existing));

        var handler = new ReturBeliUpdateDraftHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _clockMock.Object);

        var cmd = new ReturBeliUpdateDraftCommand(
            existing.ReturBeliId, SupplierId, GudangId, "Update", KompensasiReturEnum.PotongHutang, UserId,
            [new ReturBeliItemCommand(BrgId, "TAB", 1m, 5000m)],
            DoReffId: string.Empty);

        var act = async () => await handler.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*Referensi DO wajib*");
        _queryDalMock.Verify(x => x.GetConfirmedDoReference(It.IsAny<string>()), Times.Never);
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }

    [Fact]
    public async Task UpdateDraft_DoNotFoundOrNotConfirmedOrVoid_ThrowsInvalidOperationAndDoesNotSave()
    {
        var existing = CreateDraftModel();
        _repoMock.Setup(x => x.LoadEntity(It.IsAny<IReturBeliKey>()))
            .Returns(MayBe<ReturBeliModel>.Some(existing));
        _queryDalMock
            .Setup(x => x.GetConfirmedDoReference("DM9999999A"))
            .Returns((ReturBeliConfirmedDoReferenceDto?)null);

        var handler = new ReturBeliUpdateDraftHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _clockMock.Object);

        var cmd = new ReturBeliUpdateDraftCommand(
            existing.ReturBeliId, SupplierId, GudangId, "Update", KompensasiReturEnum.PotongHutang, UserId,
            [new ReturBeliItemCommand(BrgId, "TAB", 1m, 5000m)],
            DoReffId: "DM9999999A");

        var act = async () => await handler.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*DM9999999A*Confirmed*");
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }

    [Fact]
    public async Task UpdateDraft_DoDifferentSupplier_ThrowsInvalidOperationAndDoesNotSave()
    {
        var existing = CreateDraftModel();
        _repoMock.Setup(x => x.LoadEntity(It.IsAny<IReturBeliKey>()))
            .Returns(MayBe<ReturBeliModel>.Some(existing));
        _queryDalMock
            .Setup(x => x.GetConfirmedDoReference("DM0000009A"))
            .Returns(new ReturBeliConfirmedDoReferenceDto
            {
                DoId = "DM0000009A",
                SupplierId = "SUP999"
            });

        var handler = new ReturBeliUpdateDraftHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _clockMock.Object);

        var cmd = new ReturBeliUpdateDraftCommand(
            existing.ReturBeliId, SupplierId, GudangId, "Update", KompensasiReturEnum.PotongHutang, UserId,
            [new ReturBeliItemCommand(BrgId, "TAB", 1m, 5000m)],
            DoReffId: "DM0000009A");

        var act = async () => await handler.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*SUP999*");
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }

    [Fact]
    public async Task VoidDraft_DraftDocument_TransitionsToVoided()
    {
        var existing = CreateDraftModel();
        _repoMock.Setup(x => x.LoadEntity(It.IsAny<IReturBeliKey>()))
            .Returns(MayBe<ReturBeliModel>.Some(existing));

        var handler = new ReturBeliVoidDraftHandler(_repoMock.Object, _clockMock.Object);

        var res = await handler.Handle(
            new ReturBeliVoidDraftCommand(existing.ReturBeliId, UserId, "Salah input"),
            CancellationToken.None);

        res.Status.Should().Be("Voided");
        existing.Status.Should().Be(ReturBeliStatusEnum.Voided);
        existing.VoidReason.Should().Be("Salah input");
        _repoMock.Verify(x => x.SaveChanges(existing), Times.Once);
    }

    [Fact]
    public async Task VoidDraft_HistoricalDraftWithEmptyDoReffId_TransitionsToVoided()
    {
        var existing = CreateDraftModel(doReffId: string.Empty);
        _repoMock.Setup(x => x.LoadEntity(It.IsAny<IReturBeliKey>()))
            .Returns(MayBe<ReturBeliModel>.Some(existing));

        var handler = new ReturBeliVoidDraftHandler(_repoMock.Object, _clockMock.Object);

        var res = await handler.Handle(
            new ReturBeliVoidDraftCommand(existing.ReturBeliId, UserId, "Batal draf historis"),
            CancellationToken.None);

        res.Status.Should().Be("Voided");
        existing.Status.Should().Be(ReturBeliStatusEnum.Voided);
        existing.DoReffId.Should().BeEmpty();
        existing.VoidReason.Should().Be("Batal draf historis");
        _repoMock.Verify(x => x.SaveChanges(existing), Times.Once);
    }

    [Fact]
    public async Task Confirm_ValidDraft_PostsStockConsequenceAndSavesConfirmed()
    {
        var existing = CreateDraftModel();
        _repoMock.Setup(x => x.LoadEntity(It.IsAny<IReturBeliKey>()))
            .Returns(MayBe<ReturBeliModel>.Some(existing));

        PostPurchaseReturnConsequenceCommand? sentCmd = null;
        _mediatorMock
            .Setup(m => m.Send(It.IsAny<PostPurchaseReturnConsequenceCommand>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<PostPurchaseReturnConsequenceResult>, CancellationToken>((c, _) =>
                sentCmd = (PostPurchaseReturnConsequenceCommand)c)
            .ReturnsAsync(new PostPurchaseReturnConsequenceResult(
                PostPurchaseReturnOutcomeEnum.Success, [], 0m, string.Empty, string.Empty, string.Empty));

        var handler = new ReturBeliConfirmHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _mediatorMock.Object, _clockMock.Object);

        var res = await handler.Handle(new ReturBeliConfirmCommand(existing.ReturBeliId, "SPV01"), CancellationToken.None);

        res.Status.Should().Be("Confirmed");
        existing.Status.Should().Be(ReturBeliStatusEnum.Confirmed);
        existing.Confirmed.UserId.Should().Be("SPV01");
        sentCmd.Should().NotBeNull();
        sentCmd!.TrsReffId.Should().Be(existing.ReturBeliId);
        sentCmd.LayananId.Should().Be(GudangId);
        sentCmd.PreferredDoReffId.Should().Be("DM0000001A");
        sentCmd.Items.Should().ContainSingle(i => i.BrgId == BrgId && i.QtyDasar == 20m);
        _repoMock.Verify(x => x.SaveChanges(existing), Times.Once);
    }

    [Fact]
    public async Task Confirm_InsufficientStock_ThrowsAndDoesNotSaveConfirmed()
    {
        var existing = CreateDraftModel();
        _repoMock.Setup(x => x.LoadEntity(It.IsAny<IReturBeliKey>()))
            .Returns(MayBe<ReturBeliModel>.Some(existing));

        _mediatorMock
            .Setup(m => m.Send(It.IsAny<PostPurchaseReturnConsequenceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PostPurchaseReturnConsequenceResult(
                PostPurchaseReturnOutcomeEnum.InsufficientStock, [], 5m, string.Empty, BrgId, string.Empty));

        var handler = new ReturBeliConfirmHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _mediatorMock.Object, _clockMock.Object);

        var act = async () => await handler.Handle(
            new ReturBeliConfirmCommand(existing.ReturBeliId, "SPV01"),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Stok tidak mencukupi*");
        existing.Status.Should().Be(ReturBeliStatusEnum.Draft);
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }

    [Fact]
    public async Task Confirm_AlreadyConfirmed_ThrowsAndDoesNotCallMediatorOrSave()
    {
        var existing = CreateDraftModel();
        existing.Confirm(UserId, _now);
        _repoMock.Setup(x => x.LoadEntity(It.IsAny<IReturBeliKey>()))
            .Returns(MayBe<ReturBeliModel>.Some(existing));

        var handler = new ReturBeliConfirmHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _mediatorMock.Object, _clockMock.Object);

        var act = async () => await handler.Handle(
            new ReturBeliConfirmCommand(existing.ReturBeliId, "SPV01"),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Confirmed*");
        _mediatorMock.Verify(m => m.Send(It.IsAny<PostPurchaseReturnConsequenceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }

    [Fact]
    public async Task Confirm_HistoricalDraftWithEmptyDoReffId_ThrowsArgumentAndDoesNotCallMediatorOrSave()
    {
        var existing = CreateDraftModel(doReffId: string.Empty);
        _repoMock.Setup(x => x.LoadEntity(It.IsAny<IReturBeliKey>()))
            .Returns(MayBe<ReturBeliModel>.Some(existing));

        var handler = new ReturBeliConfirmHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _mediatorMock.Object, _clockMock.Object);

        var act = async () => await handler.Handle(
            new ReturBeliConfirmCommand(existing.ReturBeliId, "SPV01"),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*Referensi DO wajib diisi*");
        _queryDalMock.Verify(x => x.GetConfirmedDoReference(It.IsAny<string>()), Times.Never);
        _mediatorMock.Verify(m => m.Send(It.IsAny<PostPurchaseReturnConsequenceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }

    [Fact]
    public async Task Confirm_SavedDoNotFoundOrNotConfirmedOrVoid_ThrowsInvalidOperationAndDoesNotCallMediatorOrSave()
    {
        var existing = CreateDraftModel(doReffId: "DM9999999A");
        _repoMock.Setup(x => x.LoadEntity(It.IsAny<IReturBeliKey>()))
            .Returns(MayBe<ReturBeliModel>.Some(existing));
        _queryDalMock
            .Setup(x => x.GetConfirmedDoReference("DM9999999A"))
            .Returns((ReturBeliConfirmedDoReferenceDto?)null);

        var handler = new ReturBeliConfirmHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _mediatorMock.Object, _clockMock.Object);

        var act = async () => await handler.Handle(
            new ReturBeliConfirmCommand(existing.ReturBeliId, "SPV01"),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*DM9999999A*Confirmed*");
        _mediatorMock.Verify(m => m.Send(It.IsAny<PostPurchaseReturnConsequenceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }

    [Fact]
    public async Task Confirm_SavedDoDifferentSupplier_ThrowsInvalidOperationAndDoesNotCallMediatorOrSave()
    {
        var existing = CreateDraftModel(doReffId: "DM0000009A");
        _repoMock.Setup(x => x.LoadEntity(It.IsAny<IReturBeliKey>()))
            .Returns(MayBe<ReturBeliModel>.Some(existing));
        _queryDalMock
            .Setup(x => x.GetConfirmedDoReference("DM0000009A"))
            .Returns(new ReturBeliConfirmedDoReferenceDto
            {
                DoId = "DM0000009A",
                SupplierId = "SUP999"
            });

        var handler = new ReturBeliConfirmHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _mediatorMock.Object, _clockMock.Object);

        var act = async () => await handler.Handle(
            new ReturBeliConfirmCommand(existing.ReturBeliId, "SPV01"),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*SUP999*");
        _mediatorMock.Verify(m => m.Send(It.IsAny<PostPurchaseReturnConsequenceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }

    [Fact]
    public async Task DirectConfirm_ValidRequest_PostsStockAndSavesConfirmed()
    {
        ReturBeliModel? saved = null;
        _repoMock.Setup(x => x.SaveChanges(It.IsAny<ReturBeliModel>()))
            .Callback<ReturBeliModel>(m => saved = m);

        _mediatorMock
            .Setup(m => m.Send(It.IsAny<PostPurchaseReturnConsequenceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PostPurchaseReturnConsequenceResult(
                PostPurchaseReturnOutcomeEnum.Success, [], 0m, string.Empty, string.Empty, string.Empty));

        var handler = new ReturBeliDirectConfirmHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _mediatorMock.Object, _clockMock.Object);

        var cmd = new ReturBeliDirectConfirmCommand(
            SupplierId, GudangId, "Retur langsung", KompensasiReturEnum.PengembalianTunai, "SPV01",
            [new ReturBeliItemCommand(BrgId, "TAB", 3m, 5000m)],
            DoReffId: "DM0000001A");

        var res = await handler.Handle(cmd, CancellationToken.None);

        res.Status.Should().Be("Confirmed");
        saved.Should().NotBeNull();
        saved!.Status.Should().Be(ReturBeliStatusEnum.Confirmed);
        saved.GrandTotal.Should().Be(15000m);
        _mediatorMock.Verify(m => m.Send(It.IsAny<PostPurchaseReturnConsequenceCommand>(), It.IsAny<CancellationToken>()), Times.Once);
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Once);
    }

    [Fact]
    public async Task DirectConfirm_InsufficientStock_ThrowsAndDoesNotSave()
    {
        _mediatorMock
            .Setup(m => m.Send(It.IsAny<PostPurchaseReturnConsequenceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PostPurchaseReturnConsequenceResult(
                PostPurchaseReturnOutcomeEnum.InsufficientStock, [], 2m, string.Empty, BrgId, string.Empty));

        var handler = new ReturBeliDirectConfirmHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _mediatorMock.Object, _clockMock.Object);

        var cmd = new ReturBeliDirectConfirmCommand(
            SupplierId, GudangId, "Retur langsung", KompensasiReturEnum.PotongHutang, "SPV01",
            [new ReturBeliItemCommand(BrgId, "TAB", 3m, 5000m)],
            DoReffId: "DM0000001A");

        var act = async () => await handler.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Stok tidak mencukupi*");
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task DirectConfirm_EmptyDoReffId_ThrowsArgumentAndDoesNotCallMediatorOrSave(string? doReffId)
    {
        var handler = new ReturBeliDirectConfirmHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _mediatorMock.Object, _clockMock.Object);

        var cmd = new ReturBeliDirectConfirmCommand(
            SupplierId, GudangId, "Retur langsung", KompensasiReturEnum.PotongHutang, "SPV01",
            [new ReturBeliItemCommand(BrgId, "TAB", 3m, 5000m)],
            DoReffId: doReffId);

        var act = async () => await handler.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*Referensi DO wajib diisi*");
        _queryDalMock.Verify(x => x.GetConfirmedDoReference(It.IsAny<string>()), Times.Never);
        _mediatorMock.Verify(m => m.Send(It.IsAny<PostPurchaseReturnConsequenceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }

    [Fact]
    public async Task DirectConfirm_DoNotFoundOrNotConfirmedOrVoid_ThrowsInvalidOperationAndDoesNotCallMediatorOrSave()
    {
        _queryDalMock
            .Setup(x => x.GetConfirmedDoReference("DM9999999A"))
            .Returns((ReturBeliConfirmedDoReferenceDto?)null);

        var handler = new ReturBeliDirectConfirmHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _mediatorMock.Object, _clockMock.Object);

        var cmd = new ReturBeliDirectConfirmCommand(
            SupplierId, GudangId, "Retur langsung", KompensasiReturEnum.PotongHutang, "SPV01",
            [new ReturBeliItemCommand(BrgId, "TAB", 3m, 5000m)],
            DoReffId: "DM9999999A");

        var act = async () => await handler.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*DM9999999A*Confirmed*");
        _mediatorMock.Verify(m => m.Send(It.IsAny<PostPurchaseReturnConsequenceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }

    [Fact]
    public async Task DirectConfirm_DoDifferentSupplier_ThrowsInvalidOperationAndDoesNotCallMediatorOrSave()
    {
        _queryDalMock
            .Setup(x => x.GetConfirmedDoReference("DM0000009A"))
            .Returns(new ReturBeliConfirmedDoReferenceDto
            {
                DoId = "DM0000009A",
                SupplierId = "SUP999"
            });

        var handler = new ReturBeliDirectConfirmHandler(
            _repoMock.Object, _partnerRepoMock.Object, _layananRepoMock.Object, _brgRepoMock.Object, _queryDalMock.Object, _mediatorMock.Object, _clockMock.Object);

        var cmd = new ReturBeliDirectConfirmCommand(
            SupplierId, GudangId, "Retur langsung", KompensasiReturEnum.PotongHutang, "SPV01",
            [new ReturBeliItemCommand(BrgId, "TAB", 3m, 5000m)],
            DoReffId: "DM0000009A");

        var act = async () => await handler.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*SUP999*");
        _mediatorMock.Verify(m => m.Send(It.IsAny<PostPurchaseReturnConsequenceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }

    [Fact]
    public async Task VoidConfirmed_ValidConfirmed_PostsVoidConsequenceAndSavesVoided()
    {
        var existing = CreateDraftModel();
        existing.Confirm(UserId, _now);
        _repoMock.Setup(x => x.LoadEntity(It.IsAny<IReturBeliKey>()))
            .Returns(MayBe<ReturBeliModel>.Some(existing));

        PostPurchaseReturnVoidConsequenceCommand? sentVoidCmd = null;
        _mediatorMock
            .Setup(m => m.Send(It.IsAny<PostPurchaseReturnVoidConsequenceCommand>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<PostPurchaseReturnVoidConsequenceResult>, CancellationToken>((c, _) =>
                sentVoidCmd = (PostPurchaseReturnVoidConsequenceCommand)c)
            .ReturnsAsync(new PostPurchaseReturnVoidConsequenceResult(
                PostPurchaseReturnVoidOutcomeEnum.Success, [], string.Empty, string.Empty, string.Empty));

        var handler = new ReturBeliVoidConfirmedHandler(_repoMock.Object, _mediatorMock.Object, _clockMock.Object);

        var res = await handler.Handle(
            new ReturBeliVoidConfirmedCommand(existing.ReturBeliId, "SPV01", "Batal kirim ke supplier"),
            CancellationToken.None);

        res.Status.Should().Be("Voided");
        existing.Status.Should().Be(ReturBeliStatusEnum.Voided);
        existing.VoidReason.Should().Be("Batal kirim ke supplier");
        sentVoidCmd.Should().NotBeNull();
        sentVoidCmd!.OriginalTrsReffId.Should().Be(existing.ReturBeliId);
        sentVoidCmd.VoidTrsReffId.Should().Be(existing.ReturBeliId);
        _repoMock.Verify(x => x.SaveChanges(existing), Times.Once);
    }

    [Fact]
    public async Task VoidConfirmed_EmptyVoidReason_ThrowsAndDoesNotCallMediator()
    {
        var handler = new ReturBeliVoidConfirmedHandler(_repoMock.Object, _mediatorMock.Object, _clockMock.Object);

        var act = async () => await handler.Handle(
            new ReturBeliVoidConfirmedCommand("RB0000001A", "SPV01", "   "),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*VoidReason*");
        _mediatorMock.Verify(m => m.Send(It.IsAny<PostPurchaseReturnVoidConsequenceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }

    [Fact]
    public async Task VoidConfirmed_StockReversalInconsistent_ThrowsAndDoesNotSave()
    {
        var existing = CreateDraftModel();
        existing.Confirm(UserId, _now);
        _repoMock.Setup(x => x.LoadEntity(It.IsAny<IReturBeliKey>()))
            .Returns(MayBe<ReturBeliModel>.Some(existing));

        _mediatorMock
            .Setup(m => m.Send(It.IsAny<PostPurchaseReturnVoidConsequenceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PostPurchaseReturnVoidConsequenceResult(
                PostPurchaseReturnVoidOutcomeEnum.AbortedInconsistent, [], "Jurnal asal korup", BrgId, string.Empty));

        var handler = new ReturBeliVoidConfirmedHandler(_repoMock.Object, _mediatorMock.Object, _clockMock.Object);

        var act = async () => await handler.Handle(
            new ReturBeliVoidConfirmedCommand(existing.ReturBeliId, "SPV01", "Batal"),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Jurnal asal korup*");
        existing.Status.Should().Be(ReturBeliStatusEnum.Confirmed);
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<ReturBeliModel>()), Times.Never);
    }
}
