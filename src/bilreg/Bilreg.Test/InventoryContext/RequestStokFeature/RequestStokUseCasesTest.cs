using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.InventoryContext.MutasiFeature;
using Bilreg.Application.InventoryContext.RequestStokFeature;
using Bilreg.Application.InventoryContext.RequestStokFeature.UseCases;
using Bilreg.Application.Shared.AuditLogFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext.RequestStokFeature;
using Bilreg.Domain.Shared.AuditLogFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.InventoryContext.RequestStokFeature;

public class RequestStokUseCasesTest
{
    private readonly Mock<IRequestStokRepo> _repoMock = new();
    private readonly Mock<ILayananRepo> _layananRepoMock = new();
    private readonly Mock<IBrgRepo> _brgRepoMock = new();
    private readonly Mock<ISatuanRepo> _satuanRepoMock = new();
    private readonly Mock<ISqlDatabase> _sqlDatabaseMock = new();
    private readonly Mock<ITglJamProvider> _tglJamMock = new();
    private readonly Mock<IRequestStokRefreshNotifier> _notifierMock = new();
    private readonly Mock<IAuditRepo> _auditRepoMock = new();
    private readonly DateTime _fixedNow = new(2026, 12, 3, 10, 15, 0);

    public RequestStokUseCasesTest()
    {
        _tglJamMock.Setup(x => x.Now).Returns(_fixedNow);

        _sqlDatabaseMock
            .Setup(x => x.ExecuteTransaction(It.IsAny<Action<SqlConnection, SqlTransaction>>()))
            .Callback<Action<SqlConnection, SqlTransaction>>(action => action(null!, null!));

        SetupLayanan("LY01", "Poli Anak");
        SetupSatuan("TAB", "Tablet");
        SetupBrg("BRG01", "Paracetamol", true, "OBT");
    }

    private RequestStokSubmitBatchHandler CreateSubmitHandler() => new(
        _repoMock.Object,
        _layananRepoMock.Object,
        _brgRepoMock.Object,
        _satuanRepoMock.Object,
        _sqlDatabaseMock.Object,
        _tglJamMock.Object,
        _notifierMock.Object);

    private RequestStokCloseHandler CreateCloseHandler() => new(
        _repoMock.Object,
        _sqlDatabaseMock.Object,
        _tglJamMock.Object,
        _notifierMock.Object,
        _auditRepoMock.Object);

    private void SetupLayanan(string id, string name)
    {
        var layanan = LayananType.Default with { LayananId = id, LayananName = name };
        _layananRepoMock
            .Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == id)))
            .Returns(MayBe.From(layanan));
    }

    private void SetupSatuan(string id, string name)
    {
        var satuan = new SatuanType(id, name);
        _satuanRepoMock
            .Setup(x => x.LoadEntity(It.Is<ISatuanKey>(k => k.SatuanId == id)))
            .Returns(MayBe.From(satuan));
    }

    private void SetupBrg(string id, string name, bool isAktif, string groupRekDkId)
    {
        var mock = new Mock<IBrg>();
        mock.Setup(x => x.BrgId).Returns(id);
        mock.Setup(x => x.BrgName).Returns(name);
        mock.Setup(x => x.IsAktif).Returns(isAktif);
        mock.Setup(x => x.GroupRekDk).Returns(new GroupRekDkType(groupRekDkId, groupRekDkId));
        mock.Setup(x => x.ToReff()).Returns(new BrgReff(id, name));

        _brgRepoMock
            .Setup(x => x.LoadEntity(It.Is<IBrgKey>(k => k.BrgId == id)))
            .Returns(MayBe.From(mock.Object));
    }

    [Fact]
    public async Task SubmitBatch_NewItem_CreatesModelSavesInTransactionAndNotifiesPostCommit()
    {
        _repoMock
            .Setup(x => x.LoadByLayananBrgForUpdate("LY01", "BRG01", It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()))
            .Returns(MayBe<RequestStokModel>.None);

        RequestStokModel? saved = null;
        _repoMock
            .Setup(x => x.SaveChanges(It.IsAny<RequestStokModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()))
            .Callback<RequestStokModel, IDbConnection, IDbTransaction>((m, _, _) => saved = m);

        var sut = CreateSubmitHandler();
        var result = await sut.Handle(
            new RequestStokSubmitBatchCommand("LY01", "USER01", [new RequestStokSubmitItemRequest("BRG01", 10m, "TAB")]),
            CancellationToken.None);

        saved.Should().NotBeNull();
        saved!.Layanan.LayananId.Should().Be("LY01");
        saved.Brg.BrgId.Should().Be("BRG01");
        saved.RequestQty.Should().Be(10m);
        saved.ReceivedQty.Should().Be(0m);
        saved.OutstandingQty.Should().Be(10m);
        saved.IsClosed.Should().BeFalse();
        saved.LastRequestDate.Should().Be(_fixedNow);
        saved.Priority.Should().Be(RequestStokPriorityEnum.Cito);

        result.LayananId.Should().Be("LY01");
        result.RequestStokIds.Should().ContainSingle().Which.Should().Be(saved.RequestStokId);

        _sqlDatabaseMock.Verify(x => x.ExecuteTransaction(It.IsAny<Action<SqlConnection, SqlTransaction>>()), Times.Once);
        _notifierMock.Verify(x => x.NotifyRefreshAsync("LY01", "SubmitBatch", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SubmitBatch_ExistingOpenItem_AccumulatesRequestQty()
    {
        var existing = new RequestStokModel(
            "REQ01",
            new BrgReff("BRG01", "Paracetamol"),
            new LayananReff("LY01", "Poli Anak"),
            15m,
            5m,
            false,
            new SatuanReff("TAB", "Tablet"),
            new GroupRekDkType("OBT", "OBT"),
            _fixedNow.AddDays(-1),
            AuditTrailType.Create("USER00", _fixedNow.AddDays(-1)));

        _repoMock
            .Setup(x => x.LoadByLayananBrgForUpdate("LY01", "BRG01", It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(existing));

        var sut = CreateSubmitHandler();
        await sut.Handle(
            new RequestStokSubmitBatchCommand("LY01", "USER01", [new RequestStokSubmitItemRequest("BRG01", 7m, "TAB")]),
            CancellationToken.None);

        existing.RequestQty.Should().Be(22m);
        existing.ReceivedQty.Should().Be(5m);
        existing.OutstandingQty.Should().Be(17m);
        existing.IsClosed.Should().BeFalse();
        existing.LastRequestDate.Should().Be(_fixedNow);

        _repoMock.Verify(x => x.SaveChanges(existing, It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Once);
        _notifierMock.Verify(x => x.NotifyRefreshAsync("LY01", "SubmitBatch", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SubmitBatch_ExistingClosedItem_ReopensAndResetsCycle()
    {
        var existing = new RequestStokModel(
            "REQ01",
            new BrgReff("BRG01", "Paracetamol"),
            new LayananReff("LY01", "Poli Anak"),
            15m,
            15m,
            true,
            new SatuanReff("TAB", "Tablet"),
            new GroupRekDkType("OBT", "OBT"),
            _fixedNow.AddDays(-1),
            AuditTrailType.Create("USER00", _fixedNow.AddDays(-1)));

        _repoMock
            .Setup(x => x.LoadByLayananBrgForUpdate("LY01", "BRG01", It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(existing));

        var sut = CreateSubmitHandler();
        await sut.Handle(
            new RequestStokSubmitBatchCommand("LY01", "USER01", [new RequestStokSubmitItemRequest("BRG01", 8m, "TAB")]),
            CancellationToken.None);

        existing.RequestQty.Should().Be(8m);
        existing.ReceivedQty.Should().Be(0m);
        existing.IsClosed.Should().BeFalse();
    }

    [Fact]
    public async Task SubmitBatch_WhenBarangNonAktif_ThrowsInvalidOperationAndDoesNotSaveOrNotify()
    {
        SetupBrg("BRG_INACTIVE", "Obat Lama", false, "OBT");

        var sut = CreateSubmitHandler();
        var act = () => sut.Handle(
            new RequestStokSubmitBatchCommand("LY01", "USER01", [new RequestStokSubmitItemRequest("BRG_INACTIVE", 5m, "TAB")]),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Non-Aktif*");
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<RequestStokModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Never);
        _notifierMock.Verify(x => x.NotifyRefreshAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public async Task SubmitBatch_WhenQtyZeroOrNegative_ThrowsArgumentExceptionAndDoesNotSaveOrNotify(decimal qty)
    {
        var sut = CreateSubmitHandler();
        var act = () => sut.Handle(
            new RequestStokSubmitBatchCommand("LY01", "USER01", [new RequestStokSubmitItemRequest("BRG01", qty, "TAB")]),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*lebih dari 0*");
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<RequestStokModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Never);
        _notifierMock.Verify(x => x.NotifyRefreshAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SubmitBatch_WhenNotifierThrows_SwallowsAndReturnsSuccess()
    {
        _repoMock
            .Setup(x => x.LoadByLayananBrgForUpdate("LY01", "BRG01", It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()))
            .Returns(MayBe<RequestStokModel>.None);

        _notifierMock
            .Setup(x => x.NotifyRefreshAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Hub down"));

        var sut = CreateSubmitHandler();
        var result = await sut.Handle(
            new RequestStokSubmitBatchCommand("LY01", "USER01", [new RequestStokSubmitItemRequest("BRG01", 5m, "TAB")]),
            CancellationToken.None);

        result.RequestStokIds.Should().ContainSingle();
    }

    [Fact]
    public async Task Close_ExistingModel_ClosesSavesAuditsAndNotifiesPostCommit()
    {
        var model = new RequestStokModel(
            "REQ01",
            new BrgReff("BRG01", "Paracetamol"),
            new LayananReff("LY01", "Poli Anak"),
            10m,
            4m,
            false,
            new SatuanReff("TAB", "Tablet"),
            new GroupRekDkType("OBT", "OBT"),
            _fixedNow.AddHours(-2),
            AuditTrailType.Create("USER00", _fixedNow.AddHours(-2)));

        _repoMock
            .Setup(x => x.LoadEntityForUpdate(It.Is<IRequestStokKey>(k => k.RequestStokId == "REQ01"), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(model));
        _repoMock
            .Setup(x => x.ListInFlightBlockers("LY01", "BRG01", It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()))
            .Returns(new RequestStokInFlightBlocker([], []));

        AuditLog? savedAudit = null;
        _auditRepoMock
            .Setup(x => x.SaveChanges(It.IsAny<AuditLog>()))
            .Callback<AuditLog>(a => savedAudit = a);

        var sut = CreateCloseHandler();
        var result = await sut.Handle(
            new RequestStokCloseCommand("REQ01", "USER02", "  Kebutuhan terpenuhi di unit lain  "),
            CancellationToken.None);

        result.RequestStokId.Should().Be("REQ01");
        result.LayananId.Should().Be("LY01");
        result.IsClosed.Should().BeTrue();
        model.IsClosed.Should().BeTrue();

        _repoMock.Verify(x => x.SaveChanges(model, It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Once);
        _notifierMock.Verify(x => x.NotifyRefreshAsync("LY01", "Close", It.IsAny<CancellationToken>()), Times.Once);

        savedAudit.Should().NotBeNull();
        savedAudit!.ActionType.Should().Be("CLOSE_REQUEST_STOK");
        savedAudit.EntityName.Should().Be(nameof(RequestStokModel));
        savedAudit.EntityId.Should().Be("REQ01");
        savedAudit.UserId.Should().Be("USER02");
        savedAudit.Reason.Should().Be("Kebutuhan terpenuhi di unit lain");
        savedAudit.CorrelationId.Should().Be("LY01:BRG01");
        savedAudit.OriginalDataJson.Should().NotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("")]
    [InlineData("    ")]
    [InlineData("abcd")]
    [InlineData("  ab  ")]
    public async Task Close_WhenReasonInvalidOrTooShort_ThrowsArgumentException(string reason)
    {
        var sut = CreateCloseHandler();
        var act = () => sut.Handle(new RequestStokCloseCommand("REQ01", "USER02", reason), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<RequestStokModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Never);
        _auditRepoMock.Verify(x => x.SaveChanges(It.IsAny<AuditLog>()), Times.Never);
    }

    [Fact]
    public async Task Close_WhenAlreadyClosed_ThrowsInvalidOperationException()
    {
        var model = new RequestStokModel(
            "REQ01",
            new BrgReff("BRG01", "Paracetamol"),
            new LayananReff("LY01", "Poli Anak"),
            10m,
            4m,
            true,
            new SatuanReff("TAB", "Tablet"),
            new GroupRekDkType("OBT", "OBT"),
            _fixedNow.AddHours(-2),
            AuditTrailType.Create("USER00", _fixedNow.AddHours(-2)));

        _repoMock
            .Setup(x => x.LoadEntityForUpdate(It.Is<IRequestStokKey>(k => k.RequestStokId == "REQ01"), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(model));

        var sut = CreateCloseHandler();
        var act = () => sut.Handle(
            new RequestStokCloseCommand("REQ01", "USER02", "Alasan penutupan valid"),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*sudah ditutup*");
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<RequestStokModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Never);
        _auditRepoMock.Verify(x => x.SaveChanges(It.IsAny<AuditLog>()), Times.Never);
    }

    [Fact]
    public async Task Close_WhenInTransitMutasiOrActiveOrderExists_ThrowsInvalidOperationAndDoesNotSave()
    {
        var model = new RequestStokModel(
            "REQ01",
            new BrgReff("BRG01", "Paracetamol"),
            new LayananReff("LY01", "Poli Anak"),
            10m,
            4m,
            false,
            new SatuanReff("TAB", "Tablet"),
            new GroupRekDkType("OBT", "OBT"),
            _fixedNow.AddHours(-2),
            AuditTrailType.Create("USER00", _fixedNow.AddHours(-2)));

        _repoMock
            .Setup(x => x.LoadEntityForUpdate(It.Is<IRequestStokKey>(k => k.RequestStokId == "REQ01"), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(model));
        _repoMock
            .Setup(x => x.ListInFlightBlockers("LY01", "BRG01", It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()))
            .Returns(new RequestStokInFlightBlocker(["MB001"], ["OM002"]));

        var sut = CreateCloseHandler();
        var act = () => sut.Handle(
            new RequestStokCloseCommand("REQ01", "USER02", "Alasan penutupan valid"),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*MB001*OM002*");
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<RequestStokModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Never);
        _auditRepoMock.Verify(x => x.SaveChanges(It.IsAny<AuditLog>()), Times.Never);
        _notifierMock.Verify(x => x.NotifyRefreshAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ListByLayanan_MapsOutstandingAndInFlightQuantitiesWhenOpenOnlyTrue()
    {
        var model = new RequestStokModel(
            "REQ01",
            new BrgReff("BRG01", "Paracetamol"),
            new LayananReff("LY01", "Poli Anak"),
            20m,
            6m,
            false,
            new SatuanReff("TAB", "Tablet"),
            new GroupRekDkType("OBT", "OBT"),
            _fixedNow,
            AuditTrailType.Create("USER01", _fixedNow));

        _repoMock.Setup(x => x.ListByLayanan("LY01", true)).Returns([model]);
        _repoMock
            .Setup(x => x.ListInFlightSummary(It.IsAny<IEnumerable<(string LayananId, string BrgId)>>()))
            .Returns(new Dictionary<(string, string), RequestStokInFlightSummary>
            {
                [("LY01", "BRG01")] = new RequestStokInFlightSummary("LY01", "BRG01", 3m, 4m)
            });

        var sut = new RequestStokListByLayananHandler(_repoMock.Object);
        var list = (await sut.Handle(new RequestStokListByLayananQuery("LY01", true), CancellationToken.None)).ToList();

        list.Should().ContainSingle();
        list[0].RequestQty.Should().Be(20m);
        list[0].ReceivedQty.Should().Be(6m);
        list[0].OutstandingQty.Should().Be(14m);
        list[0].InTransitQty.Should().Be(3m);
        list[0].ActiveOrderQty.Should().Be(4m);
        list[0].UncommittedQty.Should().Be(7m);
        list[0].IsClosed.Should().BeFalse();
        list[0].Priority.Should().Be("Cito");
    }

    [Fact]
    public async Task ListByLayanan_WhenOpenOnlyFalse_DoesNotQueryInFlightSummary()
    {
        var model = new RequestStokModel(
            "REQ01",
            new BrgReff("BRG01", "Paracetamol"),
            new LayananReff("LY01", "Poli Anak"),
            20m,
            20m,
            true,
            new SatuanReff("TAB", "Tablet"),
            new GroupRekDkType("OBT", "OBT"),
            _fixedNow,
            AuditTrailType.Create("USER01", _fixedNow));

        _repoMock.Setup(x => x.ListByLayanan("LY01", false)).Returns([model]);

        var sut = new RequestStokListByLayananHandler(_repoMock.Object);
        var list = (await sut.Handle(new RequestStokListByLayananQuery("LY01", false), CancellationToken.None)).ToList();

        list.Should().ContainSingle();
        list[0].InTransitQty.Should().Be(0m);
        list[0].ActiveOrderQty.Should().Be(0m);
        list[0].UncommittedQty.Should().Be(0m);
        _repoMock.Verify(x => x.ListInFlightSummary(It.IsAny<IEnumerable<(string, string)>>()), Times.Never);
    }

    [Fact]
    public async Task ListOpen_ReturnsAllOpenItemsWithClampedUncommittedQty()
    {
        var model = new RequestStokModel(
            "REQ02",
            new BrgReff("BRG01", "Paracetamol"),
            new LayananReff("LY02", "IGD"),
            10m,
            0m,
            false,
            new SatuanReff("TAB", "Tablet"),
            new GroupRekDkType("OBT", "OBT"),
            _fixedNow,
            AuditTrailType.Create("USER01", _fixedNow),
            RequestStokPriorityEnum.Rutin);

        _repoMock.Setup(x => x.ListOpen()).Returns([model]);
        _repoMock
            .Setup(x => x.ListInFlightSummary(It.IsAny<IEnumerable<(string LayananId, string BrgId)>>()))
            .Returns(new Dictionary<(string, string), RequestStokInFlightSummary>
            {
                [("LY02", "BRG01")] = new RequestStokInFlightSummary("LY02", "BRG01", 6m, 7m)
            });

        var sut = new RequestStokListOpenHandler(_repoMock.Object);
        var list = (await sut.Handle(new RequestStokListOpenQuery(), CancellationToken.None)).ToList();

        list.Should().ContainSingle();
        list[0].RequestStokId.Should().Be("REQ02");
        list[0].LayananId.Should().Be("LY02");
        list[0].Priority.Should().Be("Rutin");
        list[0].InTransitQty.Should().Be(6m);
        list[0].ActiveOrderQty.Should().Be(7m);
        list[0].UncommittedQty.Should().Be(0m);
    }

    [Theory]
    [InlineData("Rutin", RequestStokPriorityEnum.Rutin)]
    [InlineData("rutin", RequestStokPriorityEnum.Rutin)]
    [InlineData("cito", RequestStokPriorityEnum.Cito)]
    [InlineData("  CITO ", RequestStokPriorityEnum.Cito)]
    [InlineData(null, RequestStokPriorityEnum.Cito)]
    [InlineData("", RequestStokPriorityEnum.Cito)]
    public async Task SubmitBatch_WithPriority_ParsesCaseInsensitivelyAndDefaultsToCito(
        string? rawPriority,
        RequestStokPriorityEnum expectedPriority)
    {
        _repoMock
            .Setup(x => x.LoadByLayananBrgForUpdate("LY01", "BRG01", It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()))
            .Returns(MayBe<RequestStokModel>.None);

        RequestStokModel? saved = null;
        _repoMock
            .Setup(x => x.SaveChanges(It.IsAny<RequestStokModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()))
            .Callback<RequestStokModel, IDbConnection, IDbTransaction>((m, _, _) => saved = m);

        var sut = CreateSubmitHandler();
        await sut.Handle(
            new RequestStokSubmitBatchCommand("LY01", "USER01", [new RequestStokSubmitItemRequest("BRG01", 5m, "TAB")], rawPriority),
            CancellationToken.None);

        saved.Should().NotBeNull();
        saved!.Priority.Should().Be(expectedPriority);
    }

    [Theory]
    [InlineData("Urgent")]
    [InlineData("Normal")]
    [InlineData("1")]
    public async Task SubmitBatch_WithInvalidPriority_ThrowsArgumentExceptionAndDoesNotSaveOrNotify(string invalidPriority)
    {
        var sut = CreateSubmitHandler();
        var act = () => sut.Handle(
            new RequestStokSubmitBatchCommand("LY01", "USER01", [new RequestStokSubmitItemRequest("BRG01", 5m, "TAB")], invalidPriority),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*Priority*");
        _repoMock.Verify(x => x.SaveChanges(It.IsAny<RequestStokModel>(), It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()), Times.Never);
        _notifierMock.Verify(x => x.NotifyRefreshAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SubmitBatch_ExistingOpenRutin_WhenSubmittedWithCito_EscalatesToStickyCito()
    {
        var existing = new RequestStokModel(
            "REQ01",
            new BrgReff("BRG01", "Paracetamol"),
            new LayananReff("LY01", "Poli Anak"),
            10m,
            0m,
            false,
            new SatuanReff("TAB", "Tablet"),
            new GroupRekDkType("OBT", "OBT"),
            _fixedNow.AddDays(-1),
            AuditTrailType.Create("USER00", _fixedNow.AddDays(-1)),
            RequestStokPriorityEnum.Rutin);

        _repoMock
            .Setup(x => x.LoadByLayananBrgForUpdate("LY01", "BRG01", It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(existing));

        var sut = CreateSubmitHandler();
        await sut.Handle(
            new RequestStokSubmitBatchCommand("LY01", "USER01", [new RequestStokSubmitItemRequest("BRG01", 4m, "TAB")], "Cito"),
            CancellationToken.None);

        existing.Priority.Should().Be(RequestStokPriorityEnum.Cito);
        existing.RequestQty.Should().Be(14m);
    }

    [Fact]
    public async Task SubmitBatch_ExistingOpenCito_WhenSubmittedWithRutin_KeepsStickyCito()
    {
        var existing = new RequestStokModel(
            "REQ01",
            new BrgReff("BRG01", "Paracetamol"),
            new LayananReff("LY01", "Poli Anak"),
            10m,
            0m,
            false,
            new SatuanReff("TAB", "Tablet"),
            new GroupRekDkType("OBT", "OBT"),
            _fixedNow.AddDays(-1),
            AuditTrailType.Create("USER00", _fixedNow.AddDays(-1)),
            RequestStokPriorityEnum.Cito);

        _repoMock
            .Setup(x => x.LoadByLayananBrgForUpdate("LY01", "BRG01", It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(existing));

        var sut = CreateSubmitHandler();
        await sut.Handle(
            new RequestStokSubmitBatchCommand("LY01", "USER01", [new RequestStokSubmitItemRequest("BRG01", 4m, "TAB")], "Rutin"),
            CancellationToken.None);

        existing.Priority.Should().Be(RequestStokPriorityEnum.Cito);
        existing.RequestQty.Should().Be(14m);
    }

    [Fact]
    public async Task SubmitBatch_ExistingClosedCito_WhenSubmittedWithRutin_ResetsPriorityToRutin()
    {
        var existing = new RequestStokModel(
            "REQ01",
            new BrgReff("BRG01", "Paracetamol"),
            new LayananReff("LY01", "Poli Anak"),
            10m,
            10m,
            true,
            new SatuanReff("TAB", "Tablet"),
            new GroupRekDkType("OBT", "OBT"),
            _fixedNow.AddDays(-1),
            AuditTrailType.Create("USER00", _fixedNow.AddDays(-1)),
            RequestStokPriorityEnum.Cito);

        _repoMock
            .Setup(x => x.LoadByLayananBrgForUpdate("LY01", "BRG01", It.IsAny<IDbConnection>(), It.IsAny<IDbTransaction>()))
            .Returns(MayBe.From(existing));

        var sut = CreateSubmitHandler();
        await sut.Handle(
            new RequestStokSubmitBatchCommand("LY01", "USER01", [new RequestStokSubmitItemRequest("BRG01", 4m, "TAB")], "Rutin"),
            CancellationToken.None);

        existing.IsClosed.Should().BeFalse();
        existing.Priority.Should().Be(RequestStokPriorityEnum.Rutin);
        existing.RequestQty.Should().Be(4m);
    }
}
