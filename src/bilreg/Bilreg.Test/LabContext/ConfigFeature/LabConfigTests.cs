using Bilreg.Api.Authorization;
using Bilreg.Api.Controllers.LabContext.ConfigFeature;
using Bilreg.Application.LabContext.ConfigFeature;
using Bilreg.Application.Shared;
using Bilreg.Domain.LabContext.ConfigFeature;
using Bilreg.Test.Shared;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Nuna.Lib.ActionResultHelper;
using Xunit;

namespace Bilreg.Test.LabContext.ConfigFeature;

public class LabConfigTests
{
    private readonly Mock<ILabConfigRepo> _repo = new();

    [Fact]
    public async Task GetLabConfig_ShouldNormalizeKeyAndReturnValues()
    {
        var now = TestTglJamProvider.Instance.Now;
        _repo.Setup(x => x.ListByKey(LabConfigKeys.PrintHeaderImageUrl))
            .Returns([
                new LabConfigModel(
                    LabConfigKeys.PrintHeaderImageUrl,
                    "https://cdn.example.com/rs/lab-header.png",
                    "SYS",
                    now,
                    "SYS",
                    now)
            ]);

        var sut = new GetLabConfigHandler(_repo.Object);
        var result = await sut.Handle(new GetLabConfigQry(" print_header_image_url "), CancellationToken.None);

        result.ConfigKey.Should().Be(LabConfigKeys.PrintHeaderImageUrl);
        result.Values.Should().Equal("https://cdn.example.com/rs/lab-header.png");
    }

    [Fact]
    public async Task GetLabConfig_WhenConfigKeyEmpty_ShouldThrowArgumentException()
    {
        var sut = new GetLabConfigHandler(_repo.Object);
        var act = () => sut.Handle(new GetLabConfigQry("   "), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*ConfigKey*");
    }

    [Fact]
    public async Task ReplaceLabConfig_WhenValid_ShouldNormalizeDedupAndSaveWithProviderTime()
    {
        var fixedNow = new DateTime(2026, 12, 12, 10, 0, 0);
        var tglJam = new TestTglJamProvider(fixedNow);

        var sut = new ReplaceLabConfigHandler(_repo.Object, tglJam);
        var result = await sut.Handle(
            new ReplaceLabConfigCmd(
                " print_header_image_url ",
                [" https://cdn.example.com/rs/header.png ", "https://cdn.example.com/rs/header.png"],
                "ADMIN_LAB"),
            CancellationToken.None);

        result.ConfigKey.Should().Be(LabConfigKeys.PrintHeaderImageUrl);
        result.Values.Should().Equal("https://cdn.example.com/rs/header.png");
        _repo.Verify(x => x.ReplaceByKey(
            LabConfigKeys.PrintHeaderImageUrl,
            It.Is<IReadOnlyList<string>>(v => v.SequenceEqual(new[] { "https://cdn.example.com/rs/header.png" })),
            "ADMIN_LAB",
            fixedNow), Times.Once);
    }

    [Fact]
    public async Task ReplaceLabConfig_WhenValuesEmpty_ShouldAllowClearingConfig()
    {
        var fixedNow = new DateTime(2026, 12, 12, 10, 5, 0);
        var tglJam = new TestTglJamProvider(fixedNow);

        var sut = new ReplaceLabConfigHandler(_repo.Object, tglJam);
        var result = await sut.Handle(
            new ReplaceLabConfigCmd(LabConfigKeys.PrintFooterImageUrl, [], "ADMIN_LAB"),
            CancellationToken.None);

        result.ConfigKey.Should().Be(LabConfigKeys.PrintFooterImageUrl);
        result.Values.Should().BeEmpty();
        _repo.Verify(x => x.ReplaceByKey(
            LabConfigKeys.PrintFooterImageUrl,
            It.Is<IReadOnlyList<string>>(v => v.Count == 0),
            "ADMIN_LAB",
            fixedNow), Times.Once);
    }

    [Fact]
    public async Task ReplaceLabConfig_WhenValueEmptyItem_ShouldThrowArgumentException()
    {
        var sut = new ReplaceLabConfigHandler(_repo.Object, TestTglJamProvider.Instance);
        var act = () => sut.Handle(
            new ReplaceLabConfigCmd(LabConfigKeys.PrintHeaderImageUrl, ["   "], "ADMIN_LAB"),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*ConfigValue tidak boleh kosong*");
        _repo.Verify(
            x => x.ReplaceByKey(It.IsAny<string>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>(), It.IsAny<DateTime>()),
            Times.Never);
    }

    [Fact]
    public async Task ReplaceLabConfig_WhenValueExceeds500Chars_ShouldThrowArgumentException()
    {
        var longUrl = "https://cdn.example.com/" + new string('a', 500);
        var sut = new ReplaceLabConfigHandler(_repo.Object, TestTglJamProvider.Instance);
        var act = () => sut.Handle(
            new ReplaceLabConfigCmd(LabConfigKeys.PrintHeaderImageUrl, [longUrl], "ADMIN_LAB"),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*500 karakter*");
        _repo.Verify(
            x => x.ReplaceByKey(It.IsAny<string>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>(), It.IsAny<DateTime>()),
            Times.Never);
    }

    [Fact]
    public async Task LabConfigController_ShouldExposeExpectedEndpointsAndAuth()
    {
        var mediator = new Mock<IMediator>();
        var user = new Mock<ICurrentUserContext>();
        user.Setup(x => x.GetActorUserId()).Returns("ADMIN_01");

        mediator.Setup(x => x.Send(It.IsAny<GetLabConfigQry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LabConfigResponse(LabConfigKeys.PrintHeaderImageUrl, ["https://cdn.example.com/header.png"]));
        mediator.Setup(x => x.Send(It.IsAny<ReplaceLabConfigCmd>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LabConfigResponse(LabConfigKeys.PrintHeaderImageUrl, ["https://cdn.example.com/header.png"]));

        var controller = new LabConfigController(mediator.Object, user.Object);

        var res1 = await controller.GetByKey(LabConfigKeys.PrintHeaderImageUrl) as OkObjectResult;
        res1.Should().NotBeNull();
        res1!.Value.Should().BeOfType<JSendOk>();

        var res2 = await controller.ReplaceByKey(
            LabConfigKeys.PrintHeaderImageUrl,
            new ReplaceLabConfigRequest(["https://cdn.example.com/header.png"])) as OkObjectResult;
        res2.Should().NotBeNull();
        res2!.Value.Should().BeOfType<JSendOk>();

        var routeAttr = typeof(LabConfigController)
            .GetCustomAttributes(typeof(RouteAttribute), inherit: false)
            .Cast<RouteAttribute>()
            .Single();
        routeAttr.Template.Should().Be("api/v1/lab-config");

        var putMethod = typeof(LabConfigController).GetMethod(nameof(LabConfigController.ReplaceByKey));
        var authAttr = putMethod!.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: false)
            .Cast<AuthorizeAttribute>()
            .Single();
        authAttr.Policy.Should().Be(LabConfigPolicies.PolicyName);
    }

    [Fact]
    public async Task SigneeConfigKeys_ShouldHaveExpectedConstantsAndWorkWithHandlers()
    {
        LabConfigKeys.PrintSigneeType.Should().Be("PRINT_SIGNEE_TYPE");
        LabConfigKeys.PrintDefaultDokterLab.Should().Be("PRINT_DEFAULT_DOKTER_LAB");

        var now = TestTglJamProvider.Instance.Now;
        _repo.Setup(x => x.ListByKey(LabConfigKeys.PrintSigneeType))
            .Returns([new LabConfigModel(LabConfigKeys.PrintSigneeType, "petugas-entry", "SYS", now, "SYS", now)]);
        _repo.Setup(x => x.ListByKey(LabConfigKeys.PrintDefaultDokterLab))
            .Returns([new LabConfigModel(LabConfigKeys.PrintDefaultDokterLab, "dr. Budi Sp.PK", "SYS", now, "SYS", now)]);

        var getHandler = new GetLabConfigHandler(_repo.Object);
        var signeeRes = await getHandler.Handle(new GetLabConfigQry(" print_signee_type "), CancellationToken.None);
        var dokterRes = await getHandler.Handle(new GetLabConfigQry(" print_default_dokter_lab "), CancellationToken.None);

        signeeRes.ConfigKey.Should().Be(LabConfigKeys.PrintSigneeType);
        signeeRes.Values.Should().Equal("petugas-entry");
        dokterRes.ConfigKey.Should().Be(LabConfigKeys.PrintDefaultDokterLab);
        dokterRes.Values.Should().Equal("dr. Budi Sp.PK");
    }
}
