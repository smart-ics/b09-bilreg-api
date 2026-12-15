using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Bilreg.Api.Authorization;
using Bilreg.Api.Configurations;
using Bilreg.Api.Controllers.PurchaseContext.ReturBeliFeature;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Application.InventoryContext.StockLedgerFeature.UseCases;
using Bilreg.Application.PurchaseContext.PurchaseOrderFeature;
using Bilreg.Application.PurchaseContext.ReturBeliFeature;
using Bilreg.Application.PurchaseContext.ReturBeliFeature.UseCases;
using Bilreg.Application.Shared;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.BrgContext.KlasifikasiFeature;
using Bilreg.Domain.PurchaseContext.PurchaseOrderFeature;
using Bilreg.Domain.PurchaseContext.ReturBeliFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Infrastructure.InventoryContext.StockLedgerFeature;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Nuna.Lib.ActionResultHelper;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.PurchaseContext.ReturBeliFeature;

public class ReturBeliControllerTest
{
    private const string ActorUserId = "USR-SPV-01";
    private const string SupplierId = "SUP001";
    private const string GudangId = "GDFAR";
    private const string BrgId = "BRG001";

    private readonly Mock<IMediator> _mediatorMock = new();
    private readonly Mock<ICurrentUserContext> _userContextMock = new();
    private readonly ReturBeliController _sut;

    public ReturBeliControllerTest()
    {
        _userContextMock.Setup(x => x.GetActorUserId()).Returns(ActorUserId);
        _sut = new ReturBeliController(_mediatorMock.Object, _userContextMock.Object);
    }

    #region Attributes & Authorization Policy

    [Fact]
    public void Controller_HasExpectedAttributes()
    {
        typeof(ReturBeliController).Should().BeDecoratedWith<ApiControllerAttribute>();
        typeof(ReturBeliController).Should().BeDecoratedWith<AuthorizeAttribute>();
        typeof(ReturBeliController).Should().BeDecoratedWith<RouteAttribute>(a => a.Template == "api/purchase/retur-beli");
    }

    [Theory]
    [InlineData(nameof(ReturBeliController.Confirm))]
    [InlineData(nameof(ReturBeliController.DirectConfirm))]
    [InlineData(nameof(ReturBeliController.VoidConfirmed))]
    public void SupervisorEndpoints_HaveReturBeliSupervisorPolicy(string methodName)
    {
        var method = typeof(ReturBeliController).GetMethod(methodName);
        method.Should().NotBeNull();

        var attr = method!.GetCustomAttribute<AuthorizeAttribute>();
        attr.Should().NotBeNull();
        attr!.Policy.Should().Be(ReturBeliSupervisorPolicies.PolicyName);
    }

    [Theory]
    [InlineData(nameof(ReturBeliController.CreateDraft))]
    [InlineData(nameof(ReturBeliController.UpdateDraft))]
    [InlineData(nameof(ReturBeliController.VoidDraft))]
    [InlineData(nameof(ReturBeliController.Get))]
    [InlineData(nameof(ReturBeliController.ListByPeriode))]
    [InlineData(nameof(ReturBeliController.ListStokKandidat))]
    [InlineData(nameof(ReturBeliController.ListConfirmedDo))]
    public void StandardEndpoints_DoNotRequireSupervisorPolicy(string methodName)
    {
        var method = typeof(ReturBeliController).GetMethod(methodName);
        method.Should().NotBeNull();

        var attr = method!.GetCustomAttribute<AuthorizeAttribute>();
        attr.Should().BeNull();
    }

    [Fact]
    public void PresentationService_RegistersReturBeliSupervisorPolicyWithCaseInsensitiveRoles()
    {
        ReturBeliSupervisorPolicies.PolicyName.Should().Be("ReturBeliSupervisor");
        ReturBeliSupervisorPolicies.AllowedRoles.Should().BeEquivalentTo(
            ["GF-SPV", "admin", "administrator", "celestial"]);

        var services = new ServiceCollection();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = "test-issuer",
                ["Jwt:Audience"] = "test-audience",
                ["Jwt:Key"] = "super-secret-test-key-minimum-32-chars!"
            })
            .Build();

        services.AddLogging();
        services.AddPresentation(config);

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<AuthorizationOptions>>().Value;
        var policy = options.GetPolicy(ReturBeliSupervisorPolicies.PolicyName);

        policy.Should().NotBeNull();
        var roleReq = policy!.Requirements.OfType<CaseInsensitiveRoleRequirement>().SingleOrDefault();
        roleReq.Should().NotBeNull();
        roleReq!.AllowedRoles.Should().BeEquivalentTo(
            ["GF-SPV", "admin", "administrator", "celestial"]);
    }

    [Theory]
    [InlineData("GF-SPV", true)]
    [InlineData("gf-spv", true)]
    [InlineData("admin", true)]
    [InlineData("ADMIN", true)]
    [InlineData("administrator", true)]
    [InlineData("celestial", true)]
    [InlineData("CELESTIAL", true)]
    [InlineData("GF-USER", false)]
    [InlineData("KASIR", false)]
    public async Task ReturBeliSupervisorPolicy_EvaluatesRoleCaseInsensitively(string role, bool expectedAuthorized)
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "TestAuth");
        var principal = new ClaimsPrincipal(identity);
        var context = new AuthorizationHandlerContext(
            [new CaseInsensitiveRoleRequirement(ReturBeliSupervisorPolicies.AllowedRoles)],
            principal,
            null);
        var handler = new CaseInsensitiveRoleAuthorizationHandler();

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().Be(expectedAuthorized);
    }

    #endregion

    #region Controller Endpoints

    [Fact]
    public async Task CreateDraft_StampsActorUserIdAndReturnsJSendOk()
    {
        var cmd = new ReturBeliCreateDraftCommand(
            SupplierId, GudangId, "Rusak", KompensasiReturEnum.PotongHutang, string.Empty,
            [new ReturBeliItemCommand(BrgId, "BOX", 1m, 10000m, 11m, "B1")]);
        var expected = new ReturBeliCreateDraftResponse("RB0000001A");

        _mediatorMock
            .Setup(x => x.Send(
                It.Is<ReturBeliCreateDraftCommand>(c => c.UserId == ActorUserId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _sut.CreateDraft(cmd);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<JSendOk>().Which.data.Should().Be(expected);
        _mediatorMock.Verify(
            x => x.Send(It.Is<ReturBeliCreateDraftCommand>(c => c.UserId == ActorUserId), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task UpdateDraft_StampsRouteIdAndActorUserIdAndReturnsJSendOk()
    {
        const string id = "RB0000001A";
        var request = new ReturBeliUpdateDraftRequest(
            SupplierId, GudangId, "Rusak", KompensasiReturEnum.PotongHutang,
            [new ReturBeliItemCommand(BrgId, "BOX", 2m, 10000m, 11m, "B1")]);
        var expected = new ReturBeliUpdateDraftResponse(id);

        _mediatorMock
            .Setup(x => x.Send(
                It.Is<ReturBeliUpdateDraftCommand>(c => c.ReturBeliId == id && c.UserId == ActorUserId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _sut.UpdateDraft(id, request);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<JSendOk>().Which.data.Should().Be(expected);
        _mediatorMock.Verify(
            x => x.Send(
                It.Is<ReturBeliUpdateDraftCommand>(c => c.ReturBeliId == id && c.UserId == ActorUserId),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    #region UpdateDraft Binding Contract (I0314 P1-S02)

    // Memakai opsi JSON default web ASP.NET Core (JsonSerializerDefaults.Web +
    // JsonStringEnumConverter yang ditambahkan setup SystemTextJsonOptions ASP.NET Core),
    // sama seperti yang dipakai AddControllers() tanpa kustomisasi di PresentationService.
    private static readonly JsonSerializerOptions WebJsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private static ReturBeliUpdateDraftRequest DeserializeUpdateDraft(string json) =>
        JsonSerializer.Deserialize<ReturBeliUpdateDraftRequest>(json, WebJsonOptions)
        ?? throw new InvalidOperationException("Deserialisasi ReturBeliUpdateDraftRequest menghasilkan null.");

    [Fact]
    public async Task UpdateDraft_Binding_JsonWithoutReturBeliIdAndUserId_SendsRouteIdAndActorAndReturnsJSendOk()
    {
        const string id = "RB0000001A";
        // (a) Payload kontrak TC-RB-04: tanpa returBeliId dan tanpa userId di body.
        const string json = """
            {
              "supplierId": "SUP001",
              "gudangId": "GDFAR",
              "alasanRetur": "Rusak",
              "kompensasi": "PotongHutang",
              "items": [
                { "brgId": "BRG001", "satuanId": "BOX", "qty": 2, "hargaRetur": 10000, "taxPercentage": 11, "noBatch": "B1" }
              ],
              "pembulatan": 250,
              "returBeliDate": "2026-12-11T00:00:00"
            }
            """;

        // DTO tidak memuat field identitas sama sekali (sumbernya route & konteks aktor).
        typeof(ReturBeliUpdateDraftRequest).GetProperty("ReturBeliId").Should().BeNull();
        typeof(ReturBeliUpdateDraftRequest).GetProperty("UserId").Should().BeNull();

        var request = DeserializeUpdateDraft(json);
        var expected = new ReturBeliUpdateDraftResponse(id);
        ReturBeliUpdateDraftCommand? captured = null;

        _mediatorMock
            .Setup(x => x.Send(It.IsAny<ReturBeliUpdateDraftCommand>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<ReturBeliUpdateDraftResponse>, CancellationToken>(
                (c, _) => captured = (ReturBeliUpdateDraftCommand)c)
            .ReturnsAsync(expected);

        var result = await _sut.UpdateDraft(id, request);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<JSendOk>().Which.data.Should().Be(expected);
        captured.Should().NotBeNull();
        captured!.ReturBeliId.Should().Be(id);
        captured.UserId.Should().Be(ActorUserId);
        captured.SupplierId.Should().Be(SupplierId);
        captured.GudangId.Should().Be(GudangId);
        captured.AlasanRetur.Should().Be("Rusak");
        captured.Kompensasi.Should().Be(KompensasiReturEnum.PotongHutang);
        captured.Pembulatan.Should().Be(250m);
        captured.Items.Should().ContainSingle().Which.BrgId.Should().Be(BrgId);
        _mediatorMock.Verify(
            x => x.Send(It.IsAny<ReturBeliUpdateDraftCommand>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task UpdateDraft_Binding_JsonWithDifferentReturBeliIdAndUserId_RouteAndActorWin()
    {
        const string id = "RB0000001A";
        // (b) Klien lama: body tetap memuat returBeliId/userId, termasuk nilai berbeda dari URL/aktor.
        const string json = """
            {
              "returBeliId": "RB-BODY-LAIN",
              "userId": "USR-BODY-LAIN",
              "supplierId": "SUP001",
              "gudangId": "GDFAR",
              "alasanRetur": "Rusak",
              "kompensasi": "PotongHutang",
              "items": [
                { "brgId": "BRG001", "satuanId": "BOX", "qty": 2, "hargaRetur": 10000, "taxPercentage": 11, "noBatch": "B1" }
              ],
              "pembulatan": 250,
              "returBeliDate": "2026-12-11T00:00:00"
            }
            """;

        var request = DeserializeUpdateDraft(json);
        var expected = new ReturBeliUpdateDraftResponse(id);
        ReturBeliUpdateDraftCommand? captured = null;

        _mediatorMock
            .Setup(x => x.Send(It.IsAny<ReturBeliUpdateDraftCommand>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<ReturBeliUpdateDraftResponse>, CancellationToken>(
                (c, _) => captured = (ReturBeliUpdateDraftCommand)c)
            .ReturnsAsync(expected);

        var result = await _sut.UpdateDraft(id, request);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<JSendOk>().Which.data.Should().Be(expected);
        captured.Should().NotBeNull();
        captured!.ReturBeliId.Should().Be(id, because: "URL selalu menang atas returBeliId di body");
        captured.UserId.Should().Be(ActorUserId, because: "aktor dari konteks selalu menang atas userId di body");
        captured.ReturBeliId.Should().NotBe("RB-BODY-LAIN");
        captured.UserId.Should().NotBe("USR-BODY-LAIN");
    }

    [Fact]
    public async Task UpdateDraft_Binding_JsonWithoutSupplierId_StillFailsInHandler()
    {
        // (c1) Field wajib klien yang hilang tetap gagal sebagaimana perilaku saat ini:
        // binding menghasilkan SupplierId kosong/null dan handler menolaknya
        // (Guard NullOrWhiteSpace) — fail-closed, dokumen tidak berubah.
        const string json = """
            {
              "gudangId": "GDFAR",
              "alasanRetur": "Rusak",
              "kompensasi": "PotongHutang",
              "items": [
                { "brgId": "BRG001", "satuanId": "BOX", "qty": 2, "hargaRetur": 10000, "taxPercentage": 11, "noBatch": "B1" }
              ]
            }
            """;

        var request = DeserializeUpdateDraft(json);
        request.SupplierId.Should().BeNullOrWhiteSpace();

        var env = CreateE2EEnvironment();
        var createRes = await env.Controller.CreateDraft(new ReturBeliCreateDraftCommand(
            SupplierId, GudangId, "Barang rusak", KompensasiReturEnum.PotongHutang, string.Empty,
            [new ReturBeliItemCommand(BrgId, "BOX", 1m, 10000m, 11m, "B1")],
            DoReffId: "DM0000001A"));
        var rbId = ((ReturBeliCreateDraftResponse)((JSendOk)((OkObjectResult)createRes).Value!).data!).ReturBeliId;

        var act = () => env.Controller.UpdateDraft(rbId, request);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task UpdateDraft_Binding_JsonWithEmptyItems_StillFailsInHandler()
    {
        // (c2) items kosong tetap gagal sebagaimana perilaku saat ini:
        // binding berhasil, handler menolak daftar item kosong.
        const string json = """
            {
              "supplierId": "SUP001",
              "gudangId": "GDFAR",
              "alasanRetur": "Rusak",
              "kompensasi": "PotongHutang",
              "items": []
            }
            """;

        var request = DeserializeUpdateDraft(json);
        request.Items.Should().BeEmpty();

        var env = CreateE2EEnvironment();
        var createRes = await env.Controller.CreateDraft(new ReturBeliCreateDraftCommand(
            SupplierId, GudangId, "Barang rusak", KompensasiReturEnum.PotongHutang, string.Empty,
            [new ReturBeliItemCommand(BrgId, "BOX", 1m, 10000m, 11m, "B1")],
            DoReffId: "DM0000001A"));
        var rbId = ((ReturBeliCreateDraftResponse)((JSendOk)((OkObjectResult)createRes).Value!).data!).ReturBeliId;

        var act = () => env.Controller.UpdateDraft(rbId, request);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*item*tidak boleh kosong*");
    }

    #endregion

    [Fact]
    public async Task VoidDraft_StampsActorUserIdAndReturnsJSendOk()
    {
        var cmd = new ReturBeliVoidDraftCommand("RB0000001A", string.Empty, "Batal");
        var expected = new ReturBeliVoidDraftResponse("RB0000001A", "Voided");

        _mediatorMock
            .Setup(x => x.Send(
                It.Is<ReturBeliVoidDraftCommand>(c => c.UserId == ActorUserId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _sut.VoidDraft(cmd);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<JSendOk>().Which.data.Should().Be(expected);
    }

    [Fact]
    public async Task Confirm_StampsActorUserIdAndReturnsJSendOk()
    {
        var cmd = new ReturBeliConfirmCommand("RB0000001A", string.Empty);
        var expected = new ReturBeliConfirmResponse("RB0000001A", "Confirmed");

        _mediatorMock
            .Setup(x => x.Send(
                It.Is<ReturBeliConfirmCommand>(c => c.UserId == ActorUserId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _sut.Confirm(cmd);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<JSendOk>().Which.data.Should().Be(expected);
    }

    [Fact]
    public async Task DirectConfirm_StampsActorUserIdAndReturnsJSendOk()
    {
        var cmd = new ReturBeliDirectConfirmCommand(
            SupplierId, GudangId, "ED Dekat", KompensasiReturEnum.TukarBarang, string.Empty,
            [new ReturBeliItemCommand(BrgId, "BOX", 1m, 10000m, 11m, "B1")]);
        var expected = new ReturBeliDirectConfirmResponse("RB0000002A", "Confirmed");

        _mediatorMock
            .Setup(x => x.Send(
                It.Is<ReturBeliDirectConfirmCommand>(c => c.UserId == ActorUserId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _sut.DirectConfirm(cmd);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<JSendOk>().Which.data.Should().Be(expected);
    }

    [Fact]
    public async Task VoidConfirmed_StampsActorUserIdAndReturnsJSendOk()
    {
        var cmd = new ReturBeliVoidConfirmedCommand("RB0000001A", string.Empty, "Salah input");
        var expected = new ReturBeliVoidConfirmedResponse("RB0000001A", "Voided");

        _mediatorMock
            .Setup(x => x.Send(
                It.Is<ReturBeliVoidConfirmedCommand>(c => c.UserId == ActorUserId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _sut.VoidConfirmed(cmd);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<JSendOk>().Which.data.Should().Be(expected);
    }

    [Fact]
    public async Task Get_SendsQueryAndReturnsJSendOk()
    {
        const string id = "RB0000001A";
        var expected = new ReturBeliGetResponse(
            id, "2026-12-11", new PartnerReff(SupplierId, "PT Farmasi"), new LayananReff(GudangId, "Gudang"),
            "DM0000001A", "Rusak", "PotongHutang", "Draft", 10000m, 1100m, 0m, 11100m,
            new ReturBeliGetAuditResponse(ActorUserId, "Supervisor", "2026-12-11 09:00:00"),
            new ReturBeliGetAuditResponse(string.Empty, string.Empty, string.Empty),
            new ReturBeliGetAuditResponse(string.Empty, string.Empty, string.Empty),
            new ReturBeliGetAuditResponse(string.Empty, string.Empty, string.Empty),
            string.Empty,
            []);

        _mediatorMock
            .Setup(x => x.Send(new ReturBeliGetQuery(id), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _sut.Get(id);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<JSendOk>().Which.data.Should().Be(expected);
    }

    [Fact]
    public async Task ListByPeriode_SendsQueryAndReturnsJSendOk()
    {
        var expected = Array.Empty<ReturBeliListByPeriodeResponse>();
        _mediatorMock
            .Setup(x => x.Send(new ReturBeliListByPeriodeQuery("2026-12-01", "2026-12-11"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _sut.ListByPeriode("2026-12-01", "2026-12-11");

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<JSendOk>().Which.data.Should().BeSameAs(expected);
    }

    [Fact]
    public async Task ListStokKandidat_SendsQueryAndReturnsJSendOk()
    {
        var expected = Array.Empty<ReturBeliListStokKandidatResponse>();
        _mediatorMock
            .Setup(x => x.Send(new ReturBeliListStokKandidatQuery(GudangId, "para", 50), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _sut.ListStokKandidat(GudangId, "para", 50);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<JSendOk>().Which.data.Should().BeSameAs(expected);
    }

    [Fact]
    public async Task ListConfirmedDo_SendsQueryAndReturnsJSendOk()
    {
        var expected = Array.Empty<ReturBeliConfirmedDoResponse>();
        _mediatorMock
            .Setup(x => x.Send(
                new ReturBeliListConfirmedDoQuery(SupplierId, GudangId, "SJ", "2026-12-01", "2026-12-11", 25),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _sut.ListConfirmedDo(SupplierId, GudangId, "SJ", "2026-12-01", "2026-12-11", 25);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<JSendOk>().Which.data.Should().BeSameAs(expected);
    }

    #endregion

    #region End-to-End Integration Tests (PurchaseContext <-> StockLedgerFeature)

    [Fact]
    public async Task E2E_CreateDraftThenConfirm_DepletesLegacyStokAndWritesRbJournal()
    {
        var env = CreateE2EEnvironment();
        var tglEd = new DateTime(2027, 6, 30);
        env.LegacyStock.SeedStok(new LegacyStockBalanceReadModel(
            "STK-001", BrgId, "DM0000001A", GudangId, tglEd, "BATCH-01",
            30m, 5000m, new DateTime(2026, 11, 1), "PO0000001A", "TAB"));

        var createRes = await env.Controller.CreateDraft(new ReturBeliCreateDraftCommand(
            SupplierId, GudangId, "Barang rusak", KompensasiReturEnum.PotongHutang, string.Empty,
            [new ReturBeliItemCommand(BrgId, "BOX", 2m, 50000m, 11m, "BATCH-01", tglEd)],
            DoReffId: "DM0000001A"));

        var rbId = ((ReturBeliCreateDraftResponse)((JSendOk)((OkObjectResult)createRes).Value!).data!).ReturBeliId;

        var confirmRes = await env.Controller.Confirm(new ReturBeliConfirmCommand(rbId, string.Empty));
        var confirmData = (ReturBeliConfirmResponse)((JSendOk)((OkObjectResult)confirmRes).Value!).data!;

        confirmData.ReturBeliId.Should().Be(rbId);
        confirmData.Status.Should().Be("Confirmed");

        var saved = env.ReturRepo.LoadEntity(ReturBeliModel.Key(rbId)).Value;
        saved.Status.Should().Be(ReturBeliStatusEnum.Confirmed);
        saved.Confirmed.UserId.Should().Be(ActorUserId);

        var balances = env.LegacyStock.ListBalances(BrgId, "DM0000001A");
        balances.Should().ContainSingle();
        balances[0].QtySisa.Should().Be(10m); // 30 - (2 * 10)

        var journals = env.LegacyStock.ListJournalsBySource(rbId, BrgId, GudangId, "RB");
        journals.Should().ContainSingle();
        journals[0].QtyOut.Should().Be(20m);
        journals[0].Hpp.Should().Be(5000m);
        journals[0].BrgMasukReffId.Should().Be("DM0000001A");
    }

    [Fact]
    public async Task E2E_DirectConfirm_ThenVoidConfirmed_ReversesRbWithRbvAndRestoresDeletedStok()
    {
        var env = CreateE2EEnvironment();
        var tglEd = new DateTime(2027, 8, 15);
        env.LegacyStock.SeedStok(new LegacyStockBalanceReadModel(
            "STK-002", BrgId, "DM0000002A", GudangId, tglEd, "BATCH-02",
            20m, 4500m, new DateTime(2026, 11, 5), "PO0000002A", "TAB"));

        var directRes = await env.Controller.DirectConfirm(new ReturBeliDirectConfirmCommand(
            SupplierId, GudangId, "Retur langsung", KompensasiReturEnum.PengembalianTunai, string.Empty,
            [new ReturBeliItemCommand(BrgId, "BOX", 2m, 45000m, 0m, "BATCH-02", tglEd)],
            DoReffId: "DM0000002A"));

        var rbId = ((ReturBeliDirectConfirmResponse)((JSendOk)((OkObjectResult)directRes).Value!).data!).ReturBeliId;

        // Simulasikan perilaku legacy tb_stok yang menghapus baris saat fn_qty == 0
        env.LegacyStock.ListBalances(BrgId, "DM0000002A").Should().BeEmpty();

        var voidRes = await env.Controller.VoidConfirmed(new ReturBeliVoidConfirmedCommand(
            rbId, string.Empty, "Batal retur oleh pemasok"));
        var voidData = (ReturBeliVoidConfirmedResponse)((JSendOk)((OkObjectResult)voidRes).Value!).data!;

        voidData.Status.Should().Be("Voided");

        var saved = env.ReturRepo.LoadEntity(ReturBeliModel.Key(rbId)).Value;
        saved.Status.Should().Be(ReturBeliStatusEnum.Voided);
        saved.VoidReason.Should().Be("Batal retur oleh pemasok");
        saved.AuditTrail.Modified.UserId.Should().Be(ActorUserId);

        var restoredBalances = env.LegacyStock.ListBalances(BrgId, "DM0000002A");
        restoredBalances.Should().ContainSingle();
        restoredBalances[0].QtySisa.Should().Be(20m);
        restoredBalances[0].Hpp.Should().Be(4500m);

        var journals = env.LegacyStock.ListJournalsBySource(rbId, BrgId, GudangId);
        journals.Should().HaveCount(2);
        journals.Should().ContainSingle(j => j.MovementKindString == "RB" && j.QtyOut == 20m);
        journals.Should().ContainSingle(j => j.MovementKindString == "RB_V" && j.QtyIn == 20m);
    }

    [Fact]
    public async Task E2E_DirectConfirm_WhenInsufficientStock_ThrowsAndLeavesRepoAndLegacyUntouched()
    {
        var env = CreateE2EEnvironment();
        env.LegacyStock.SeedStok(new LegacyStockBalanceReadModel(
            "STK-003", BrgId, "DM0000003A", GudangId, new DateTime(2027, 9, 1), "BATCH-03",
            5m, 4500m, new DateTime(2026, 11, 5), "PO0000003A", "TAB"));

        var act = () => env.Controller.DirectConfirm(new ReturBeliDirectConfirmCommand(
            SupplierId, GudangId, "Melebihi stok", KompensasiReturEnum.PotongHutang, string.Empty,
            [new ReturBeliItemCommand(BrgId, "BOX", 1m, 45000m, 0m, "BATCH-03")], // 10 TAB > 5 TAB
            DoReffId: "DM0000003A"));

        await act.Should().ThrowAsync<InvalidOperationException>();

        env.ReturRepo.Count.Should().Be(0);
        env.LegacyStock.ListBalances(BrgId, "DM0000003A").Single().QtySisa.Should().Be(5m);
        env.LegacyStock.JournalCount.Should().Be(0);
    }

    [Fact]
    public async Task E2E_Confirm_WhenDoStockExhausted_FallsBackToOtherDoAtSameGudang()
    {
        var env = CreateE2EEnvironment();
        var tglEd = new DateTime(2027, 9, 15);
        // Stok untuk DM0000001A habis/tidak ada, tetapi stok gudang asal tersedia dari DM0000002A
        env.LegacyStock.SeedStok(new LegacyStockBalanceReadModel(
            "STK-004", BrgId, "DM0000002A", GudangId, tglEd, "BATCH-04",
            25m, 4800m, new DateTime(2026, 11, 10), "PO0000004A", "TAB"));

        var createRes = await env.Controller.CreateDraft(new ReturBeliCreateDraftCommand(
            SupplierId, GudangId, "Fallback ke stok DO lain", KompensasiReturEnum.PotongHutang, string.Empty,
            [new ReturBeliItemCommand(BrgId, "BOX", 1m, 48000m, 0m, "BATCH-04", tglEd)],
            DoReffId: "DM0000001A"));
        var rbId = ((ReturBeliCreateDraftResponse)((JSendOk)((OkObjectResult)createRes).Value!).data!).ReturBeliId;

        var confirmRes = await env.Controller.Confirm(new ReturBeliConfirmCommand(rbId, string.Empty));
        var confirmData = (ReturBeliConfirmResponse)((JSendOk)((OkObjectResult)confirmRes).Value!).data!;

        confirmData.Status.Should().Be("Confirmed");
        env.LegacyStock.ListBalances(BrgId, "DM0000002A").Single().QtySisa.Should().Be(15m);
        var journals = env.LegacyStock.ListJournalsBySource(rbId, BrgId, GudangId, "RB");
        journals.Should().ContainSingle();
        journals[0].BrgMasukReffId.Should().Be("DM0000002A");
        journals[0].QtyOut.Should().Be(10m);
    }

    [Fact]
    public async Task E2E_HistoricalDraftWithEmptyDoReffId_CanBeLoadedAndVoided_ButRejectedOnConfirm()
    {
        var env = CreateE2EEnvironment();
        var historicalDraft = new ReturBeliModel(
            returBeliId: "RB0000901A",
            returBeliDate: new DateTime(2026, 11, 1),
            supplier: new PartnerReff(SupplierId, "PT Farmasi Jaya"),
            gudang: new LayananReff(GudangId, "Gudang Farmasi"),
            doReffId: string.Empty,
            alasanRetur: "Draf historis sebelum OQ-004",
            kompensasi: KompensasiReturEnum.PotongHutang,
            status: ReturBeliStatusEnum.Draft,
            subTotal: 50000m,
            taxTotal: 0m,
            pembulatan: 0m,
            grandTotal: 50000m,
            confirmed: AuditInfoType.Default,
            auditTrail: AuditTrailType.Create(ActorUserId, new DateTime(2026, 11, 1)),
            voidReason: string.Empty,
            items: []);
        historicalDraft.AddItem(
            new BrgReff(BrgId, "Paracetamol 500mg"),
            new SatuanType("BOX", "Box"),
            10,
            1m,
            "BATCH-HIST",
            new DateTime(2027, 5, 1),
            50000m,
            0m);
        env.ReturRepo.SaveChanges(historicalDraft);

        var getRes = await env.Controller.Get(historicalDraft.ReturBeliId);
        var getData = (ReturBeliGetResponse)((JSendOk)((OkObjectResult)getRes).Value!).data!;
        getData.ReturBeliId.Should().Be("RB0000901A");
        getData.DoReffId.Should().BeEmpty();
        getData.Status.Should().Be("Draft");

        var confirmAct = () => env.Controller.Confirm(new ReturBeliConfirmCommand(historicalDraft.ReturBeliId, string.Empty));
        await confirmAct.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*Referensi DO wajib diisi*");
        env.LegacyStock.JournalCount.Should().Be(0);

        var voidRes = await env.Controller.VoidDraft(new ReturBeliVoidDraftCommand(
            historicalDraft.ReturBeliId, string.Empty, "Dibatalkan karena draf lama"));
        var voidData = (ReturBeliVoidDraftResponse)((JSendOk)((OkObjectResult)voidRes).Value!).data!;
        voidData.Status.Should().Be("Voided");
        env.ReturRepo.LoadEntity(ReturBeliModel.Key(historicalDraft.ReturBeliId)).Value.Status
            .Should().Be(ReturBeliStatusEnum.Voided);
    }

    [Fact]
    public async Task ErrorHandlerMiddleware_WhenReturBeliDoValidationFails_Returns400JSend()
    {
        var env = CreateE2EEnvironment();

        // 1. ArgumentException (DoReffId kosong) -> HTTP 400 JSend AQ_INVALID_REQUEST
        var argCtx = new DefaultHttpContext();
        argCtx.Response.Body = new MemoryStream();
        var argMiddleware = new ErrorHandlerMiddleware(
            async _ =>
            {
                await env.Controller.CreateDraft(new ReturBeliCreateDraftCommand(
                    SupplierId, GudangId, "Barang rusak", KompensasiReturEnum.PotongHutang, string.Empty,
                    [new ReturBeliItemCommand(BrgId, "BOX", 1m, 10000m)],
                    DoReffId: string.Empty));
            },
            NullLogger<ErrorHandlerMiddleware>.Instance);

        await argMiddleware.Invoke(argCtx);

        argCtx.Response.StatusCode.Should().Be((int)HttpStatusCode.BadRequest);
        argCtx.Response.Body.Seek(0, SeekOrigin.Begin);
        using (var argReader = new StreamReader(argCtx.Response.Body))
        using (var argJson = JsonDocument.Parse(await argReader.ReadToEndAsync()))
        {
            argJson.RootElement.GetProperty("code").GetString().Should().Be("400");
            argJson.RootElement.GetProperty("status").GetString().Should().Be("AQ_INVALID_REQUEST");
        }

        // 2. InvalidOperationException (DO tidak ditemukan/belum Confirmed/Void) -> HTTP 400 JSend AQ_OPERATION_NOT_ALLOWED
        var invCtx = new DefaultHttpContext();
        invCtx.Response.Body = new MemoryStream();
        var invMiddleware = new ErrorHandlerMiddleware(
            async _ =>
            {
                await env.Controller.DirectConfirm(new ReturBeliDirectConfirmCommand(
                    SupplierId, GudangId, "Barang rusak", KompensasiReturEnum.PotongHutang, string.Empty,
                    [new ReturBeliItemCommand(BrgId, "BOX", 1m, 10000m)],
                    DoReffId: "DM9999999A"));
            },
            NullLogger<ErrorHandlerMiddleware>.Instance);

        await invMiddleware.Invoke(invCtx);

        invCtx.Response.StatusCode.Should().Be((int)HttpStatusCode.BadRequest);
        invCtx.Response.Body.Seek(0, SeekOrigin.Begin);
        using (var invReader = new StreamReader(invCtx.Response.Body))
        using (var invJson = JsonDocument.Parse(await invReader.ReadToEndAsync()))
        {
            invJson.RootElement.GetProperty("code").GetString().Should().Be("400");
            invJson.RootElement.GetProperty("status").GetString().Should().Be("AQ_OPERATION_NOT_ALLOWED");
        }
    }

    [Fact]
    public void ArchitectureBoundary_ReturBeliFeatureAndStockHandlers_HaveZeroAccessToLegacyRbeliOrBilrgStok()
    {
        var returBeliAppAsm = typeof(ReturBeliConfirmHandler).Assembly;
        var stokConsequenceType = typeof(StockConsequenceUnitOfWork);

        // StockConsequenceUnitOfWork hanya bergantung pada ILegacyStockWriterPort (bukan IStockBatchRepo/IStockMutasiRepo)
        var ctorParams = stokConsequenceType.GetConstructors()
            .SelectMany(c => c.GetParameters())
            .Select(p => p.ParameterType.Name)
            .ToList();
        ctorParams.Should().Equal(nameof(ILegacyStockWriterPort));

        // Pastikan handler ReturBeliFeature tidak mereferensikan repository StockLedger V2
        var returBeliHandlerTypes = returBeliAppAsm.GetTypes()
            .Where(t => t.Namespace == typeof(ReturBeliConfirmHandler).Namespace);
        foreach (var type in returBeliHandlerTypes)
        {
            var paramNames = type.GetConstructors()
                .SelectMany(c => c.GetParameters())
                .Select(p => p.ParameterType.Name);
            paramNames.Should().NotContain(["IStockBatchRepo", "IStockMutasiRepo", "IStockLegacyBindingRepo", "IStockLegacyScopeRepo"]);
        }

        // Pastikan file sumber ReturBeliFeature di Api/Application/Infrastructure tidak menyebut TB_TRS_RBELI* atau BILRG_Stok*
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        var featureDirs = new[]
        {
            Path.Combine(repoRoot, "Bilreg.Api", "Controllers", "PurchaseContext", "ReturBeliFeature"),
            Path.Combine(repoRoot, "Bilreg.Application", "PurchaseContext", "ReturBeliFeature"),
            Path.Combine(repoRoot, "Bilreg.Infrastructure", "PurchaseContext", "ReturBeliFeature")
        };

        foreach (var dir in featureDirs.Where(Directory.Exists))
        {
            foreach (var file in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                var content = File.ReadAllText(file);
                content.Should().NotContain("TB_TRS_RBELI", because: $"{file} must not access legacy TB_TRS_RBELI*");
                content.Should().NotContain("BILRG_Stok", because: $"{file} must not access BILRG_Stok*");
            }
        }
    }

    #endregion

    #region E2E Test Harness

    private sealed record E2EEnvironment(
        ReturBeliController Controller,
        InMemoryReturBeliRepo ReturRepo,
        InMemoryLegacyStockPort LegacyStock,
        InMemoryReturBeliQueryDal QueryDal);

    private static E2EEnvironment CreateE2EEnvironment()
    {
        var returRepo = new InMemoryReturBeliRepo();
        var legacyStock = new InMemoryLegacyStockPort();
        var queryDal = new InMemoryReturBeliQueryDal();
        queryDal.SeedConfirmedDo("DM0000001A", SupplierId);
        queryDal.SeedConfirmedDo("DM0000002A", SupplierId);
        queryDal.SeedConfirmedDo("DM0000003A", SupplierId);

        var partnerRepo = new Mock<IPartnerRepo>();
        partnerRepo
            .Setup(x => x.LoadEntity(It.IsAny<IPartnerKey>()))
            .Returns(MayBe<PartnerType>.Some(new PartnerType(SupplierId, "PT Farmasi Jaya")));

        var layananRepo = new Mock<ILayananRepo>();
        layananRepo
            .Setup(x => x.LoadEntity(It.IsAny<ILayananKey>()))
            .Returns(MayBe<LayananType>.Some(LayananType.Default with
            {
                LayananId = GudangId,
                LayananName = "Gudang Farmasi"
            }));

        var brgRepo = new Mock<IBrgRepo>();
        brgRepo
            .Setup(x => x.LoadEntity(It.IsAny<IBrgKey>()))
            .Returns(MayBe<IBrg>.Some(BarangModel.Create(
                BrgId, "Paracetamol 500mg", true, "Obat",
                GroupRekType.Default.ToReff(), GroupRekDkType.Default,
                new PabrikReff("PAB01", "Pabrik A"),
                new SatuanType("TAB", "Tablet"),
                new SatuanType("BOX", "Box"),
                10)));

        var clock = new Mock<ITglJamProvider>();
        clock.Setup(x => x.Now).Returns(new DateTime(2026, 12, 11, 10, 0, 0));

        var userCtx = new Mock<ICurrentUserContext>();
        userCtx.Setup(x => x.GetActorUserId()).Returns(ActorUserId);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IReturBeliRepo>(returRepo);
        services.AddSingleton<IReturBeliQueryDal>(queryDal);
        services.AddSingleton(partnerRepo.Object);
        services.AddSingleton(layananRepo.Object);
        services.AddSingleton(brgRepo.Object);
        services.AddSingleton(clock.Object);
        services.AddSingleton<ILegacyStockReadPort>(legacyStock);
        services.AddSingleton<ILegacyStockWriterPort>(legacyStock);
        services.AddSingleton<IStockConsequenceUnitOfWork, StockConsequenceUnitOfWork>();
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssemblyContaining<ReturBeliConfirmHandler>();
            cfg.RegisterServicesFromAssemblyContaining<PostPurchaseReturnConsequenceHandler>();
        });

        var provider = services.BuildServiceProvider();
        var mediator = provider.GetRequiredService<IMediator>();
        var controller = new ReturBeliController(mediator, userCtx.Object);
        return new E2EEnvironment(controller, returRepo, legacyStock, queryDal);
    }

    private sealed class InMemoryReturBeliQueryDal : IReturBeliQueryDal
    {
        private readonly Dictionary<string, ReturBeliConfirmedDoReferenceDto> _confirmedDos =
            new(StringComparer.OrdinalIgnoreCase);

        public void SeedConfirmedDo(string doId, string supplierId) =>
            _confirmedDos[doId] = new ReturBeliConfirmedDoReferenceDto
            {
                DoId = doId,
                SupplierId = supplierId
            };

        public ReturBeliConfirmedDoReferenceDto? GetConfirmedDoReference(string doReffId) =>
            string.IsNullOrWhiteSpace(doReffId)
                ? null
                : _confirmedDos.GetValueOrDefault(doReffId.Trim());

        public IEnumerable<ReturBeliStokKandidatDto> ListStokKandidat(string layananId, string? search = null, int limit = 100) => [];

        public IEnumerable<ReturBeliConfirmedDoItemDto> ListConfirmedDo(
            string? supplierId = null, string? layananId = null, string? search = null, string? tglAwal = null, string? tglAkhir = null, int limit = 50) => [];
    }

    private sealed class InMemoryReturBeliRepo : IReturBeliRepo
    {
        private readonly Dictionary<string, ReturBeliModel> _store = new(StringComparer.OrdinalIgnoreCase);

        public int Count => _store.Count;

        public void SaveChanges(ReturBeliModel model) => _store[model.ReturBeliId] = model;

        public MayBe<ReturBeliModel> LoadEntity(IReturBeliKey key) =>
            _store.TryGetValue(key.ReturBeliId, out var model)
                ? MayBe<ReturBeliModel>.Some(model)
                : MayBe<ReturBeliModel>.None;

        public MayBe<IEnumerable<ReturBeliView>> ListData(Periode filter) =>
            MayBe<IEnumerable<ReturBeliView>>.Some([]);
    }

    private sealed class InMemoryLegacyStockPort : ILegacyStockReadPort, ILegacyStockWriterPort
    {
        private readonly List<LegacyStockBalanceReadModel> _stok = [];
        private readonly List<LegacyStockJournalReadModel> _buku = [];
        private int _seq;

        public int JournalCount => _buku.Count;

        public void SeedStok(LegacyStockBalanceReadModel row) => _stok.Add(row);

        public IReadOnlyList<LegacyStockJournalReadModel> ListJournals(string brgId, string brgMasukReffId) =>
            _buku.Where(j => j.BrgId == brgId && j.BrgMasukReffId == brgMasukReffId).ToList();

        public IReadOnlyList<LegacyStockBalanceReadModel> ListBalances(string brgId, string brgMasukReffId) =>
            _stok.Where(s => s.BrgId == brgId && s.BrgMasukReffId == brgMasukReffId).ToList();

        public IReadOnlyList<string> ListActiveDoIdsAtLocation(string brgId, string layananId) =>
            _stok.Where(s => s.BrgId == brgId && s.LayananId == layananId && s.QtySisa > 0m)
                .Select(s => s.BrgMasukReffId).Distinct().ToList();

        public IReadOnlyList<LegacyStockBalanceReadModel> ListBalancesAtLocation(string brgId, string layananId) =>
            _stok.Where(s => s.BrgId == brgId && s.LayananId == layananId && s.QtySisa > 0m).ToList();

        public IReadOnlyList<LegacyStockJournalReadModel> ListJournalsBySource(
            string trsReffId, string? brgId = null, string? layananId = null, string? movementKindString = null) =>
            _buku.Where(j =>
                j.TrsReffId == trsReffId &&
                (brgId == null || j.BrgId == brgId) &&
                (layananId == null || j.LayananId == layananId) &&
                (movementKindString == null || j.MovementKindString == movementKindString))
                .ToList();

        public IReadOnlyList<LegacyLocationStockItemReadModel> ListLocationStockItems(string layananId) => [];

        public IReadOnlyList<LegacyCrossUnitStockSummaryReadModel> ListCrossUnitStockSummary(
            IReadOnlyList<string> brgIds, string? excludeLayananId = null) => [];

        public LegacyInboundWriteResult InsertInbound(LegacyInboundWriteRequest request) =>
            throw new NotImplementedException();

        public LegacyOutboundWriteResult InsertOutboundBuku(LegacyOutboundBukuWriteRequest request)
        {
            var bukuId = request.LegacyBukuId ?? $"BK{++_seq:D8}";
            _buku.Add(new LegacyStockJournalReadModel(
                bukuId, request.BrgId, request.BrgMasukReffId, request.LayananId,
                request.PoReffId ?? string.Empty, request.NoBatch ?? string.Empty,
                0m, request.QtyOut, request.Hpp, request.MovementKindString, request.TrsReffId,
                request.TglMutasi, request.TglEd, request.SatuanId ?? string.Empty));
            return new LegacyOutboundWriteResult(bukuId);
        }

        public void DepleteStok(LegacyStokDepleteRequest request)
        {
            var idx = _stok.FindIndex(s => s.LegacyStokId == request.LegacyStokId);
            if (idx < 0) return;

            var cur = _stok[idx];
            var nextQty = cur.QtySisa - request.QtyOut;
            if (nextQty <= 0m)
                _stok.RemoveAt(idx);
            else
                _stok[idx] = cur with { QtySisa = nextQty };
        }

        public LegacyReverseWriteResult InsertReverseBuku(LegacyReverseBukuWriteRequest request)
        {
            var bukuId = request.LegacyBukuId ?? $"BK{++_seq:D8}";
            _buku.Add(new LegacyStockJournalReadModel(
                bukuId, request.BrgId, request.BrgMasukReffId, request.LayananId,
                request.PoReffId ?? string.Empty, request.NoBatch ?? string.Empty,
                request.QtyIn, request.QtyOut, request.Hpp, request.MovementKindString, request.TrsReffId,
                request.TglMutasi, request.TglEd, request.SatuanId ?? string.Empty));
            return new LegacyReverseWriteResult(bukuId);
        }

        public LegacyStokRestoreResult RestoreStok(LegacyStokRestoreRequest request)
        {
            var idx = _stok.FindIndex(s => s.LegacyStokId == request.PreferredLegacyStokId);
            if (idx >= 0)
            {
                var cur = _stok[idx];
                _stok[idx] = cur with { QtySisa = cur.QtySisa + request.QtyIn };
                return new LegacyStokRestoreResult(cur.LegacyStokId, WasRecreated: false);
            }

            var stokId = request.LegacyStokIdIfRecreate ?? $"ST{++_seq:D8}";
            _stok.Add(new LegacyStockBalanceReadModel(
                stokId, request.BrgId, request.BrgMasukReffId, request.LayananId,
                request.TglEd, request.NoBatch ?? string.Empty, request.QtyIn,
                request.Hpp, request.TglMasuk, request.PoReffId ?? string.Empty,
                request.SatuanId ?? string.Empty));
            return new LegacyStokRestoreResult(stokId, WasRecreated: true);
        }
    }

    #endregion
}
