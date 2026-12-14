using System.Security.Claims;
using Bilreg.Api.Authorization;
using Bilreg.Api.Controllers.BedUsageContext.KamarOperasiFeature;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;
using Bilreg.Application.BedUsageContext.WardFeature;
using Bilreg.Application.Shared;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Test.Shared;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Nuna.Lib.ActionResultHelper;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature;

public class KmoConfigAndAuthTests
{
    private readonly Mock<IKmoConfigRepo> _configRepo = new();
    private readonly Mock<IBangsalRepo> _bangsalRepo = new();
    private readonly Mock<ILayananRepo> _layananRepo = new();

    private KmoConfigResolver CreateResolver()
        => new(_configRepo.Object, _bangsalRepo.Object, _layananRepo.Object);

    [Fact]
    public async Task GetConfig_WhenConfigured_ShouldReturnConfiguredValuesAndActiveServicesOnly()
    {
        var now = TestTglJamProvider.Instance.Now;
        _configRepo.Setup(x => x.ListAll()).Returns([
            new KmoConfigRecord(KmoConfigKeys.FloorStockLayananId, "LYN-OK", "SPV", now, "SPV", now),
            new KmoConfigRecord(KmoConfigKeys.DepoFarmasiLayananId, "LYN-DEPO", "SPV", now, "SPV", now),
            new KmoConfigRecord(KmoConfigKeys.PendingMaterialSlaHours, "12", "SPV", now, "SPV", now)
        ]);
        _layananRepo.Setup(x => x.ListData()).Returns([
            LayananType.Default with { LayananId = "LYN-OK", LayananName = "Kamar Operasi", IsAktif = true },
            LayananType.Default with { LayananId = "LYN-DEPO", LayananName = "Depo Farmasi OK", IsAktif = true },
            LayananType.Default with { LayananId = "LYN-OLD", LayananName = "Non Aktif", IsAktif = false }
        ]);
        _bangsalRepo.Setup(x => x.ListData()).Returns([]);

        var sut = new GetKmoConfigHandler(CreateResolver());
        var result = await sut.Handle(new GetKmoConfigQuery(), CancellationToken.None);

        result.Entries.Should().HaveCount(3);
        result.Entries.Should().ContainSingle(e =>
            e.ConfigKey == KmoConfigKeys.FloorStockLayananId &&
            e.ConfiguredValue == "LYN-OK" &&
            e.EffectiveValue == "LYN-OK" &&
            e.Source == KmoConfigResolver.SourceConfig &&
            !e.IsFallback);
        result.Entries.Should().ContainSingle(e =>
            e.ConfigKey == KmoConfigKeys.DepoFarmasiLayananId &&
            e.EffectiveValue == "LYN-DEPO" &&
            e.Source == KmoConfigResolver.SourceConfig);
        result.Entries.Should().ContainSingle(e =>
            e.ConfigKey == KmoConfigKeys.PendingMaterialSlaHours &&
            e.EffectiveValue == "12" &&
            e.Source == KmoConfigResolver.SourceConfig);
        result.ActiveServices.Should().HaveCount(2);
        result.ActiveServices!.Select(s => s.LayananId).Should().NotContain("LYN-OLD");
        result.Fallback!.IsFallbackUsed.Should().BeFalse();
    }

    [Fact]
    public async Task GetConfig_WhenFloorStockUnconfigured_ShouldFallbackToBangsalRoomCatOkOnly_AndNotDepo()
    {
        var now = TestTglJamProvider.Instance.Now;
        _configRepo.Setup(x => x.ListAll()).Returns([
            new KmoConfigRecord(KmoConfigKeys.FloorStockLayananId, "", "SYS", now, "SYS", now),
            new KmoConfigRecord(KmoConfigKeys.DepoFarmasiLayananId, "", "SYS", now, "SYS", now)
        ]);
        _bangsalRepo.Setup(x => x.ListData()).Returns([
            new BangsalType("B-ICU", "ICU", RoomCatType.Create("ICU", "ICU"), new LayananReff("LYN-ICU", "ICU")),
            new BangsalType("B-OK1", "Kamar Operasi 1", RoomCatType.Create("OK", "OK"), new LayananReff("LYN-OK-FB", "Layanan OK"))
        ]);
        _layananRepo.Setup(x => x.ListData()).Returns([
            LayananType.Default with { LayananId = "LYN-OK-FB", LayananName = "Layanan OK", IsAktif = true }
        ]);

        var sut = new GetKmoConfigHandler(CreateResolver());
        var result = await sut.Handle(new GetKmoConfigQuery(), CancellationToken.None);

        var floor = result.Entries.Single(e => e.ConfigKey == KmoConfigKeys.FloorStockLayananId);
        floor.ConfiguredValue.Should().BeEmpty();
        floor.EffectiveValue.Should().Be("LYN-OK-FB");
        floor.Source.Should().Be(KmoConfigResolver.SourceFallbackBangsalOk);
        floor.IsFallback.Should().BeTrue();
        floor.FallbackSource.Should().Be(KmoConfigResolver.FallbackBangsalTableColumn);

        var depo = result.Entries.Single(e => e.ConfigKey == KmoConfigKeys.DepoFarmasiLayananId);
        depo.EffectiveValue.Should().BeEmpty();
        depo.Source.Should().Be(KmoConfigResolver.SourceUnconfigured);
        depo.IsFallback.Should().BeFalse();

        var sla = result.Entries.Single(e => e.ConfigKey == KmoConfigKeys.PendingMaterialSlaHours);
        sla.EffectiveValue.Should().Be("24");
        sla.Source.Should().Be(KmoConfigResolver.SourceDefault);

        result.Fallback!.IsFallbackUsed.Should().BeTrue();
        result.Fallback.RoomCategory.Should().Be("OK");
        result.Fallback.BangsalId.Should().Be("B-OK1");
        result.Fallback.LayananId.Should().Be("LYN-OK-FB");
    }

    [Fact]
    public async Task GetConfig_WhenOnlyNonOkBangsalExists_ShouldNotUseFallbackForFloorStock()
    {
        _configRepo.Setup(x => x.ListAll()).Returns([]);
        _bangsalRepo.Setup(x => x.ListData()).Returns([
            new BangsalType("B-REG", "Bangsal Mawar", RoomCatType.Create("REG", "Reguler"), new LayananReff("LYN-REG", "Mawar"))
        ]);
        _layananRepo.Setup(x => x.ListData()).Returns([]);

        var sut = new GetKmoConfigHandler(CreateResolver());
        var result = await sut.Handle(new GetKmoConfigQuery(), CancellationToken.None);

        var floor = result.Entries.Single(e => e.ConfigKey == KmoConfigKeys.FloorStockLayananId);
        floor.EffectiveValue.Should().BeEmpty();
        floor.Source.Should().Be(KmoConfigResolver.SourceUnconfigured);
        floor.IsFallback.Should().BeFalse();
        result.Fallback!.IsFallbackUsed.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateConfig_WhenValidServiceAndContext_ShouldUpsertAndWriteAudit()
    {
        var fixedNow = new DateTime(2026, 12, 11, 10, 0, 0);
        var tglJam = new TestTglJamProvider(fixedNow);

        _layananRepo.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "LYN-DEPO")))
            .Returns(MayBe.From(LayananType.Default with { LayananId = "LYN-DEPO", LayananName = "Depo OK", IsAktif = true }));
        _layananRepo.Setup(x => x.ListData()).Returns([
            LayananType.Default with { LayananId = "LYN-DEPO", LayananName = "Depo OK", IsAktif = true }
        ]);
        _configRepo.Setup(x => x.GetByKey(KmoConfigKeys.DepoFarmasiLayananId))
            .Returns(new KmoConfigRecord(KmoConfigKeys.DepoFarmasiLayananId, "", "SYS", fixedNow, "SYS", fixedNow));
        _configRepo.Setup(x => x.ListAll()).Returns([
            new KmoConfigRecord(KmoConfigKeys.DepoFarmasiLayananId, "LYN-DEPO", "SPV-1", fixedNow, "SPV-1", fixedNow)
        ]);
        _bangsalRepo.Setup(x => x.ListData()).Returns([]);

        var sut = new UpdateKmoConfigHandler(_configRepo.Object, CreateResolver(), _layananRepo.Object, tglJam);
        var cmd = new UpdateKmoConfigCommand(
            " kmo_depo_farmasi_layanan_id ",
            " LYN-DEPO ",
            new KmoCommandContext("SPV-1", "idem-cfg-1", 1, new KmoAuditContext("KonfigurasiOperasi", "Set depo", "corr-1")));

        var result = await sut.Handle(cmd, CancellationToken.None);

        result.Entries.Single(e => e.ConfigKey == KmoConfigKeys.DepoFarmasiLayananId).EffectiveValue.Should().Be("LYN-DEPO");
        _configRepo.Verify(x => x.Upsert(KmoConfigKeys.DepoFarmasiLayananId, "LYN-DEPO", "SPV-1", fixedNow), Times.Once);
        _configRepo.Verify(x => x.SaveAudit(It.Is<KmoConfigAuditRecord>(a =>
            a.OrderOpId == "KMO_CONFIG" &&
            a.Action == "KMO_CONFIG_UPDATED" &&
            a.ActorId == "SPV-1" &&
            a.OccurredAt == fixedNow &&
            a.IdempotencyKey == "idem-cfg-1" &&
            a.AggregateVersion == 1 &&
            a.PostingReference == KmoConfigKeys.DepoFarmasiLayananId)), Times.Once);
    }

    [Theory]
    [InlineData("UNKNOWN_KEY", "LYN-1", KmoErrorCodes.ConfigKeyInvalid)]
    [InlineData(KmoConfigKeys.PendingMaterialSlaHours, "0", KmoErrorCodes.ConfigValueInvalid)]
    [InlineData(KmoConfigKeys.PendingMaterialSlaHours, "-4", KmoErrorCodes.ConfigValueInvalid)]
    [InlineData(KmoConfigKeys.PendingMaterialSlaHours, "abc", KmoErrorCodes.ConfigValueInvalid)]
    [InlineData(KmoConfigKeys.FloorStockLayananId, "", KmoErrorCodes.ConfigValueInvalid)]
    public async Task UpdateConfig_WhenKeyOrValueInvalid_ShouldThrowKmoBusinessExceptionWithoutAudit(
        string key, string value, string expectedCode)
    {
        var sut = new UpdateKmoConfigHandler(_configRepo.Object, CreateResolver(), _layananRepo.Object, TestTglJamProvider.Instance);
        var cmd = new UpdateKmoConfigCommand(
            key,
            value,
            new KmoCommandContext("SPV-1", "idem-1", 0, new KmoAuditContext("KonfigurasiOperasi")));

        var act = () => sut.Handle(cmd, CancellationToken.None);

        var ex = await act.Should().ThrowAsync<KmoBusinessException>();
        ex.Which.Code.Should().Be(expectedCode);
        _configRepo.Verify(x => x.Upsert(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTime>()), Times.Never);
        _configRepo.Verify(x => x.SaveAudit(It.IsAny<KmoConfigAuditRecord>()), Times.Never);
    }

    [Fact]
    public async Task UpdateConfig_WhenServiceInactive_ShouldThrowConfigServiceInactive()
    {
        _layananRepo.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "LYN-DEAD")))
            .Returns(MayBe.From(LayananType.Default with { LayananId = "LYN-DEAD", LayananName = "Dead", IsAktif = false }));

        var sut = new UpdateKmoConfigHandler(_configRepo.Object, CreateResolver(), _layananRepo.Object, TestTglJamProvider.Instance);
        var cmd = new UpdateKmoConfigCommand(
            KmoConfigKeys.FloorStockLayananId,
            "LYN-DEAD",
            new KmoCommandContext("SPV-1", "idem-1", 0, new KmoAuditContext("KonfigurasiOperasi")));

        var act = () => sut.Handle(cmd, CancellationToken.None);
        var ex = await act.Should().ThrowAsync<KmoBusinessException>();
        ex.Which.Code.Should().Be(KmoErrorCodes.ConfigServiceInactive);
    }

    [Theory]
    [InlineData("", 0, "KonfigurasiOperasi")]
    [InlineData("SPV-1", -1, "KonfigurasiOperasi")]
    [InlineData("SPV-1", 0, "")]
    public async Task UpdateConfig_WhenActorVersionOrAuditInvalid_ShouldThrowConfigAuditInvalid(
        string actorId, long version, string auditSource)
    {
        var sut = new UpdateKmoConfigHandler(_configRepo.Object, CreateResolver(), _layananRepo.Object, TestTglJamProvider.Instance);
        var cmd = new UpdateKmoConfigCommand(
            KmoConfigKeys.PendingMaterialSlaHours,
            "24",
            new KmoCommandContext(actorId, "idem-1", version, new KmoAuditContext(auditSource)));

        var act = () => sut.Handle(cmd, CancellationToken.None);
        var ex = await act.Should().ThrowAsync<KmoBusinessException>();
        ex.Which.Code.Should().Be(KmoErrorCodes.ConfigAuditInvalid);
    }

    [Theory]
    [InlineData("KO-USER", true)]
    [InlineData("KO-SPV", true)]
    [InlineData("celestial", true)]
    [InlineData("ADM-USER", false)]
    [InlineData("BRI-USER", false)]
    public async Task OperationPolicy_ShouldEnforceExistingRoles(string role, bool expectedAllowed)
        => (await EvaluateRolePolicyAsync(KmoAuthorizationPolicies.OperationAllowedRoles, role))
            .Should().Be(expectedAllowed);

    [Theory]
    [InlineData("APT-USER", true)]
    [InlineData("GF-USER", true)]
    [InlineData("GF-SPV", true)]
    [InlineData("ApotekerSupervisor", true)]
    [InlineData("KO-SPV", true)]
    [InlineData("KO-USER", false)]
    [InlineData("BRI-USER", false)]
    public async Task MaterialPolicy_ShouldEnforceExistingRoles(string role, bool expectedAllowed)
        => (await EvaluateRolePolicyAsync(KmoAuthorizationPolicies.MaterialAllowedRoles, role))
            .Should().Be(expectedAllowed);

    [Theory]
    [InlineData("KO-USER", true)]
    [InlineData("BRI-USER", true)]
    [InlineData("KO-SPV", true)]
    [InlineData("GF-USER", false)]
    [InlineData("ADM-USER", false)]
    public async Task PacuPolicy_ShouldEnforceExistingRoles(string role, bool expectedAllowed)
        => (await EvaluateRolePolicyAsync(KmoAuthorizationPolicies.PacuAllowedRoles, role))
            .Should().Be(expectedAllowed);

    [Theory]
    [InlineData("KO-SPV", true)]
    [InlineData("APT-SPV", true)]
    [InlineData("GF-SPV", true)]
    [InlineData("Administrator", true)]
    [InlineData("KO-USER", false)]
    [InlineData("APT-USER", false)]
    [InlineData("GF-USER", false)]
    public async Task SupervisorOverridePolicy_ShouldEnforceExistingRoles(string role, bool expectedAllowed)
        => (await EvaluateRolePolicyAsync(KmoAuthorizationPolicies.SupervisorOverrideAllowedRoles, role))
            .Should().Be(expectedAllowed);

    [Theory]
    [InlineData("KO-SPV", true)]
    [InlineData("Admin", true)]
    [InlineData("CELESTIAL", true)]
    [InlineData("KO-USER", false)]
    [InlineData("APT-USER", false)]
    [InlineData("ADM-SPV", false)]
    public async Task ConfigPolicy_ShouldEnforceSupervisorRolesCaseInsensitive(string role, bool expectedAllowed)
        => (await EvaluateRolePolicyAsync(KmoAuthorizationPolicies.ConfigAllowedRoles, role))
            .Should().Be(expectedAllowed);

    [Theory]
    [InlineData("BilregApiAccessToken", "", true)]
    [InlineData("user-1", "KO-SPV", true)]
    [InlineData("user-1", "celestial", true)]
    [InlineData("user-1", "KO-USER", false)]
    [InlineData("user-1", "ADM-USER", false)]
    public async Task EmrCallbackPolicy_ShouldAllowAuthenticatedSystemTokenOrSupervisor(
        string subject, string role, bool expectedAllowed)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, subject) };
        if (!string.IsNullOrWhiteSpace(role))
            claims.Add(new Claim(ClaimTypes.Role, role));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        var req = new KmoEmrCallbackRequirement();
        var authContext = new AuthorizationHandlerContext([req], principal, resource: null);
        var handler = new KmoEmrCallbackAuthorizationHandler();

        await handler.HandleAsync(authContext);
        authContext.HasSucceeded.Should().Be(expectedAllowed);
    }

    [Fact]
    public async Task OperationController_ConfigEndpoints_ShouldHaveDistinctPoliciesAndHydrateActor()
    {
        var getAttr = typeof(OperationController)
            .GetMethod(nameof(OperationController.GetConfig))!
            .GetCustomAttributes(typeof(AuthorizeAttribute), false)
            .Cast<AuthorizeAttribute>()
            .Single();
        getAttr.Policy.Should().Be(KmoAuthorizationPolicies.OperationPolicy);

        var putAttr = typeof(OperationController)
            .GetMethod(nameof(OperationController.UpdateConfig))!
            .GetCustomAttributes(typeof(AuthorizeAttribute), false)
            .Cast<AuthorizeAttribute>()
            .Single();
        putAttr.Policy.Should().Be(KmoAuthorizationPolicies.ConfigPolicy);

        var mediator = new Mock<IMediator>();
        var userContext = new Mock<ICurrentUserContext>();
        userContext.Setup(x => x.GetActorUserId()).Returns("SPV-99");
        mediator.Setup(x => x.Send(It.IsAny<UpdateKmoConfigCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new KmoConfigResponse([]));

        var controller = new OperationController(mediator.Object, userContext.Object);
        var actionResult = await controller.UpdateConfig(new KmoConfigUpdate(
            KmoConfigKeys.PendingMaterialSlaHours,
            "12",
            new KmoCommandContext("", "idem-1", 0, new KmoAuditContext("KonfigurasiOperasi"))));

        actionResult.Should().BeOfType<OkObjectResult>()
            .Which.Value.Should().BeOfType<JSendOk>();
        mediator.Verify(x => x.Send(
            It.Is<UpdateKmoConfigCommand>(c => c.Context.ActorId == "SPV-99"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    private static async Task<bool> EvaluateRolePolicyAsync(string[] allowedRoles, string role)
    {
        var principal = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "Bearer"));
        var req = new CaseInsensitiveRoleRequirement(allowedRoles);
        var authContext = new AuthorizationHandlerContext([req], principal, resource: null);
        var handler = new CaseInsensitiveRoleAuthorizationHandler();

        await handler.HandleAsync(authContext);
        return authContext.HasSucceeded;
    }
}
