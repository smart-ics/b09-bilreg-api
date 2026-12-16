using System.Security.Claims;
using Bilreg.Api.Authorization;
using Bilreg.Api.Controllers.InventoryContext.ConfigFeature;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.InventoryContext.ConfigFeature;
using Bilreg.Application.Shared;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.InventoryContext.ConfigFeature;
using Bilreg.Test.Shared;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Nuna.Lib.ActionResultHelper;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.InventoryContext.ConfigFeature;

public class GudangFarConfigTests
{
    private readonly Mock<IGudangFarConfigRepo> _repo = new();
    private readonly Mock<ILayananRepo> _layananRepo = new();

    [Fact]
    public async Task GetLayananGudang_ShouldReturnConfiguredOptions()
    {
        var expected = new List<LayananGudangOption>
        {
            new("LYGF1", "Gudang Farmasi Pusat"),
            new("LYGF2", "Gudang Farmasi IGD")
        };
        _repo.Setup(x => x.ListLayananGudang()).Returns(expected);

        var sut = new GetLayananGudangHandler(_repo.Object);
        var result = await sut.Handle(new GetLayananGudangQry(), CancellationToken.None);

        result.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public async Task GetGudangFarConfig_ShouldNormalizeKeyAndReturnValues()
    {
        var now = TestTglJamProvider.Instance.Now;
        _repo.Setup(x => x.ListByKey("LAYANAN_GUDANG"))
            .Returns([
                new GudangFarConfigModel("LAYANAN_GUDANG", "LYGF1", "SYS", now, "SYS", now),
                new GudangFarConfigModel("LAYANAN_GUDANG", "LYGF2", "SYS", now, "SYS", now)
            ]);

        var sut = new GetGudangFarConfigHandler(_repo.Object);
        var result = await sut.Handle(new GetGudangFarConfigQry(" layanan_gudang "), CancellationToken.None);

        result.ConfigKey.Should().Be("LAYANAN_GUDANG");
        result.Values.Should().Equal("LYGF1", "LYGF2");
    }

    [Fact]
    public async Task GetGudangFarConfig_WhenConfigKeyEmpty_ShouldThrowArgumentException()
    {
        var sut = new GetGudangFarConfigHandler(_repo.Object);
        var act = () => sut.Handle(new GetGudangFarConfigQry("   "), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*ConfigKey*");
    }

    [Fact]
    public async Task ReplaceGudangFarConfig_WhenValid_ShouldNormalizeDedupCaseInsensitiveAndSaveWithProviderTime()
    {
        var fixedNow = new DateTime(2026, 12, 8, 9, 30, 0);
        var tglJam = new TestTglJamProvider(fixedNow);

        _layananRepo.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "LYGF1")))
            .Returns(MayBe.From(LayananType.Default with { LayananId = "LYGF1", LayananName = "Gudang Farmasi 1", IsAktif = true }));
        _layananRepo.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "LYGF2")))
            .Returns(MayBe.From(LayananType.Default with { LayananId = "LYGF2", LayananName = "Gudang Farmasi 2", IsAktif = true }));

        var sut = new ReplaceGudangFarConfigHandler(_repo.Object, _layananRepo.Object, tglJam);
        var result = await sut.Handle(
            new ReplaceGudangFarConfigCmd(" layanan_gudang ", [" LYGF1 ", "LYGF2", "lygf1"], "SPV01"),
            CancellationToken.None);

        result.ConfigKey.Should().Be("LAYANAN_GUDANG");
        result.Values.Should().Equal("LYGF1", "LYGF2");
        _repo.Verify(x => x.ReplaceByKey(
            "LAYANAN_GUDANG",
            It.Is<IReadOnlyList<string>>(v => v.SequenceEqual(new[] { "LYGF1", "LYGF2" })),
            "SPV01",
            fixedNow), Times.Once);
    }

    [Fact]
    public async Task ReplaceGudangFarConfig_WhenBlankValueItem_ShouldThrowArgumentException()
    {
        var sut = new ReplaceGudangFarConfigHandler(_repo.Object, _layananRepo.Object, TestTglJamProvider.Instance);
        var act = () => sut.Handle(
            new ReplaceGudangFarConfigCmd(GudangFarConfigKeys.LayananGudang, ["LYGF1", "  "], "SPV01"),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*kosong*");
        _repo.Verify(x => x.ReplaceByKey(It.IsAny<string>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task ReplaceGudangFarConfig_WhenLayananGudangEmpty_ShouldThrowArgumentException()
    {
        var sut = new ReplaceGudangFarConfigHandler(_repo.Object, _layananRepo.Object, TestTglJamProvider.Instance);
        var act = () => sut.Handle(
            new ReplaceGudangFarConfigCmd(GudangFarConfigKeys.LayananGudang, [], "SPV01"),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*Minimal satu unit layanan gudang*");
        _repo.Verify(x => x.ReplaceByKey(It.IsAny<string>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task ReplaceGudangFarConfig_WhenLayananIdExceeds5Chars_ShouldThrowArgumentException()
    {
        var sut = new ReplaceGudangFarConfigHandler(_repo.Object, _layananRepo.Object, TestTglJamProvider.Instance);
        var act = () => sut.Handle(
            new ReplaceGudangFarConfigCmd(GudangFarConfigKeys.LayananGudang, ["TOO_LONG_ID"], "SPV01"),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*5 karakter*");
        _repo.Verify(x => x.ReplaceByKey(It.IsAny<string>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task ReplaceGudangFarConfig_WhenLayananNotFound_ShouldThrowArgumentException()
    {
        _layananRepo.Setup(x => x.LoadEntity(It.IsAny<ILayananKey>()))
            .Returns(MayBe<LayananType>.None);

        var sut = new ReplaceGudangFarConfigHandler(_repo.Object, _layananRepo.Object, TestTglJamProvider.Instance);
        var act = () => sut.Handle(
            new ReplaceGudangFarConfigCmd(GudangFarConfigKeys.LayananGudang, ["NOPE1"], "SPV01"),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*NOPE1*ta_layanan*");
        _repo.Verify(x => x.ReplaceByKey(It.IsAny<string>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task ReplaceGudangFarConfig_WhenLayananInactive_ShouldThrowArgumentException()
    {
        _layananRepo.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "LYOFF")))
            .Returns(MayBe.From(LayananType.Default with { LayananId = "LYOFF", LayananName = "Gudang Nonaktif", IsAktif = false }));

        var sut = new ReplaceGudangFarConfigHandler(_repo.Object, _layananRepo.Object, TestTglJamProvider.Instance);
        var act = () => sut.Handle(
            new ReplaceGudangFarConfigCmd(GudangFarConfigKeys.LayananGudang, ["LYOFF"], "SPV01"),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*LYOFF*tidak aktif*ta_layanan*");
        _repo.Verify(x => x.ReplaceByKey(It.IsAny<string>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task GudangFarConfigController_ShouldExposeExpectedEndpointsAndAuthAttributes()
    {
        var mediator = new Mock<IMediator>();
        var user = new Mock<ICurrentUserContext>();
        user.Setup(x => x.GetActorUserId()).Returns("GF_SPV_01");

        mediator.Setup(x => x.Send(It.IsAny<GetLayananGudangQry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new LayananGudangOption("LYGF1", "Gudang Farmasi")]);
        mediator.Setup(x => x.Send(It.IsAny<GetGudangFarConfigQry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GudangFarConfigResponse("LAYANAN_GUDANG", ["LYGF1"]));
        mediator.Setup(x => x.Send(It.IsAny<ReplaceGudangFarConfigCmd>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GudangFarConfigResponse("LAYANAN_GUDANG", ["LYGF1"]));

        var controller = new GudangFarConfigController(mediator.Object, user.Object);

        var res1 = await controller.GetLayananGudang() as OkObjectResult;
        res1.Should().NotBeNull();
        res1!.Value.Should().BeOfType<JSendOk>();

        var res2 = await controller.GetByKey("LAYANAN_GUDANG") as OkObjectResult;
        res2.Should().NotBeNull();
        res2!.Value.Should().BeOfType<JSendOk>();

        var res3 = await controller.ReplaceByKey("LAYANAN_GUDANG", new ReplaceGudangFarConfigRequest(["LYGF1"])) as OkObjectResult;
        res3.Should().NotBeNull();
        res3!.Value.Should().BeOfType<JSendOk>();
        mediator.Verify(x => x.Send(
            It.Is<ReplaceGudangFarConfigCmd>(c =>
                c.ConfigKey == "LAYANAN_GUDANG" &&
                c.UserId == "GF_SPV_01" &&
                c.Values.SequenceEqual(new[] { "LYGF1" })),
            It.IsAny<CancellationToken>()), Times.Once);

        var controllerType = typeof(GudangFarConfigController);
        var routeAttr = controllerType.GetCustomAttributes(typeof(RouteAttribute), inherit: false)
            .Cast<RouteAttribute>()
            .Single();
        routeAttr.Template.Should().Be("api/v1/gudang-far-config");

        var classAuthAttr = controllerType.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: false)
            .Cast<AuthorizeAttribute>()
            .Single();
        classAuthAttr.Policy.Should().BeNull();

        var getLayananMethod = controllerType.GetMethod(nameof(GudangFarConfigController.GetLayananGudang));
        getLayananMethod!.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: false).Should().BeEmpty();

        var getByKeyMethod = controllerType.GetMethod(nameof(GudangFarConfigController.GetByKey));
        getByKeyMethod!.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: false).Should().BeEmpty();

        var putMethod = controllerType.GetMethod(nameof(GudangFarConfigController.ReplaceByKey));
        var putAuthAttr = putMethod!.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: false)
            .Cast<AuthorizeAttribute>()
            .Single();
        putAuthAttr.Policy.Should().Be(GudangFarConfigPolicies.PolicyName);
    }

    [Theory]
    [InlineData("GF-SPV")]
    [InlineData("gf-spv")]
    [InlineData("admin")]
    [InlineData("ADMIN")]
    [InlineData("Administrator")]
    [InlineData("CELESTIAL")]
    [InlineData("celestial")]
    public async Task CaseInsensitiveRoleAuthorizationHandler_WhenAllowedRole_ShouldSucceed(string role)
    {
        var requirement = new CaseInsensitiveRoleRequirement(GudangFarConfigPolicies.AllowedRoles);
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "TestAuth");
        var principal = new ClaimsPrincipal(identity);
        var context = new AuthorizationHandlerContext([requirement], principal, resource: null);

        var handler = new CaseInsensitiveRoleAuthorizationHandler();
        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeTrue();
    }

    [Theory]
    [InlineData("GF-USER")]
    [InlineData("gf-user")]
    [InlineData("Apoteker")]
    [InlineData("Kasir")]
    public async Task CaseInsensitiveRoleAuthorizationHandler_WhenDisallowedRole_ShouldNotSucceed(string role)
    {
        var requirement = new CaseInsensitiveRoleRequirement(GudangFarConfigPolicies.AllowedRoles);
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "TestAuth");
        var principal = new ClaimsPrincipal(identity);
        var context = new AuthorizationHandlerContext([requirement], principal, resource: null);

        var handler = new CaseInsensitiveRoleAuthorizationHandler();
        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task CaseInsensitiveRoleAuthorizationHandler_WhenUnauthenticated_ShouldNotSucceed()
    {
        var requirement = new CaseInsensitiveRoleRequirement(GudangFarConfigPolicies.AllowedRoles);
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Role, "GF-SPV")]); // no authenticationType -> IsAuthenticated = false
        var principal = new ClaimsPrincipal(identity);
        var context = new AuthorizationHandlerContext([requirement], principal, resource: null);

        var handler = new CaseInsensitiveRoleAuthorizationHandler();
        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }
}
