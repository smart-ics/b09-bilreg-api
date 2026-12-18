using Bilreg.Api.Authorization;
using Bilreg.Api.Controllers.ApotekContext;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.ApotekContext.ConfigFeature;
using Bilreg.Application.Shared;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.ApotekContext.ConfigFeature;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using Nuna.Lib.ActionResultHelper;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.ApotekContext.ConfigFeature;

public class PharmacyConfigLocalTests
{
    private readonly Mock<IAptConfigLocalRepo> _repo = new();
    private readonly Mock<ILayananRepo> _layananRepo = new();

    [Fact]
    public async Task GetAptConfigLocal_ShouldNormalizeKeyAndReturnValues()
    {
        _repo.Setup(x => x.ListByKeyWorkstation("DEFAULT_LAYANAN_ID", "WS-APT-01"))
            .Returns([
                new AptConfigLocalModel(
                    "DEFAULT_LAYANAN_ID",
                    "WS-APT-01",
                    "LYAPT",
                    "APT01",
                    DateTime.Today,
                    "APT01",
                    DateTime.Today)
            ]);

        var sut = new GetAptConfigLocalHandler(_repo.Object);
        var result = await sut.Handle(
            new GetAptConfigLocalQry(" default_layanan_id ", " WS-APT-01 "),
            CancellationToken.None);

        result.ConfigKey.Should().Be("DEFAULT_LAYANAN_ID");
        result.WorkstationId.Should().Be("WS-APT-01");
        result.Values.Should().Equal("LYAPT");
    }

    [Fact]
    public async Task GetAptConfigLocal_WhenWorkstationIdEmpty_ShouldThrowArgumentException()
    {
        var sut = new GetAptConfigLocalHandler(_repo.Object);
        var act = () => sut.Handle(new GetAptConfigLocalQry("DEFAULT_LAYANAN_ID", " "), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithParameterName("WorkstationId");
    }

    [Fact]
    public async Task ReplaceAptConfigLocal_WhenDefaultLayananIdValid_ShouldValidateAgainstTaLayananAndSave()
    {
        _layananRepo.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "LYAPT")))
            .Returns(MayBe.From(LayananType.Default with { LayananId = "LYAPT", LayananName = "Apotek" }));

        var sut = new ReplaceAptConfigLocalHandler(_repo.Object, _layananRepo.Object);
        var result = await sut.Handle(
            new ReplaceAptConfigLocalCmd("default_layanan_id", " WS-APT-01 ", [" LYAPT "], "APT01"),
            CancellationToken.None);

        result.ConfigKey.Should().Be("DEFAULT_LAYANAN_ID");
        result.WorkstationId.Should().Be("WS-APT-01");
        result.Values.Should().Equal("LYAPT");
        _repo.Verify(x => x.ReplaceByKeyWorkstation(
            "DEFAULT_LAYANAN_ID",
            "WS-APT-01",
            It.Is<IReadOnlyList<string>>(v => v.SequenceEqual(new[] { "LYAPT" })),
            "APT01",
            It.IsAny<DateTime>()), Times.Once);
    }

    [Fact]
    public async Task ReplaceAptConfigLocal_WhenUnknownLayanan_ShouldThrowKeyNotFoundException()
    {
        _layananRepo.Setup(x => x.LoadEntity(It.IsAny<ILayananKey>()))
            .Returns(MayBe<LayananType>.None);

        var sut = new ReplaceAptConfigLocalHandler(_repo.Object, _layananRepo.Object);
        var act = () => sut.Handle(
            new ReplaceAptConfigLocalCmd(AptConfigKeys.DefaultLayananId, "WS-APT-01", ["NOPE1"], "APT01"),
            CancellationToken.None);

        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("*NOPE1*ta_layanan*");
        _repo.Verify(
            x => x.ReplaceByKeyWorkstation(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<IReadOnlyList<string>>(),
                It.IsAny<string>(),
                It.IsAny<DateTime>()),
            Times.Never);
    }

    [Fact]
    public async Task ReplaceAptConfigLocal_WhenLayananIdExceeds5Chars_ShouldThrowArgumentException()
    {
        var sut = new ReplaceAptConfigLocalHandler(_repo.Object, _layananRepo.Object);
        var act = () => sut.Handle(
            new ReplaceAptConfigLocalCmd(AptConfigKeys.DefaultLayananId, "WS-APT-01", ["TOO_LONG_ID"], "APT01"),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*5 karakter*");
    }

    [Fact]
    public async Task ReplaceAptConfigLocal_WhenDefaultLayananIdHasMultipleValues_ShouldThrowArgumentException()
    {
        var sut = new ReplaceAptConfigLocalHandler(_repo.Object, _layananRepo.Object);
        var act = () => sut.Handle(
            new ReplaceAptConfigLocalCmd(AptConfigKeys.DefaultLayananId, "WS-APT-01", ["LYAPT", "LYIGD"], "APT01"),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*maksimal 1 nilai*");
    }

    [Fact]
    public async Task ReplaceAptConfigLocal_WhenGenericKey_ShouldSaveMultipleTrimmedDeduplicatedValues()
    {
        var sut = new ReplaceAptConfigLocalHandler(_repo.Object, _layananRepo.Object);
        var result = await sut.Handle(
            new ReplaceAptConfigLocalCmd("served_jaminan", "WS-APT-01", [" JMN1 ", "JMN2", "jmn1"], "APT01"),
            CancellationToken.None);

        result.ConfigKey.Should().Be("SERVED_JAMINAN");
        result.Values.Should().Equal("JMN1", "JMN2");
        _repo.Verify(x => x.ReplaceByKeyWorkstation(
            "SERVED_JAMINAN",
            "WS-APT-01",
            It.Is<IReadOnlyList<string>>(v => v.SequenceEqual(new[] { "JMN1", "JMN2" })),
            "APT01",
            It.IsAny<DateTime>()), Times.Once);
    }

    [Theory]
    [InlineData(AptConfigKeys.PrinterProxyPort, "9100")]
    [InlineData(AptConfigKeys.AudioEnabled, "true")]
    [InlineData(AptConfigKeys.PollIntervalMs, "15000")]
    [InlineData(AptConfigKeys.LocationName, "Apotek Rawat Jalan")]
    public async Task ReplaceAptConfigLocal_WhenPredefinedDeviceKeyValid_ShouldSave(string key, string value)
    {
        var sut = new ReplaceAptConfigLocalHandler(_repo.Object, _layananRepo.Object);
        var result = await sut.Handle(
            new ReplaceAptConfigLocalCmd(key, "WS-APT-01", [value], "APT01"),
            CancellationToken.None);

        result.ConfigKey.Should().Be(key);
        result.Values.Should().Equal(value);
    }

    [Theory]
    [InlineData("LOKET_LOCATION", "Loket 1")]
    [InlineData(AptConfigKeys.PrinterProxyPort, "70000")]
    [InlineData(AptConfigKeys.PrinterProxyPort, "abc")]
    [InlineData(AptConfigKeys.AudioEnabled, "yes")]
    [InlineData(AptConfigKeys.PollIntervalMs, "500")]
    public async Task ReplaceAptConfigLocal_WhenPredefinedDeviceKeyInvalid_ShouldThrowArgumentException(string key, string value)
    {
        var sut = new ReplaceAptConfigLocalHandler(_repo.Object, _layananRepo.Object);
        var act = () => sut.Handle(
            new ReplaceAptConfigLocalCmd(key, "WS-APT-01", [value], "APT01"),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task PharmacyConfigLocalController_ShouldExposeExpectedEndpointsAndAuth()
    {
        var mediator = new Mock<IMediator>();
        var user = new Mock<ICurrentUserContext>();
        var logger = new Mock<ILogger<PharmacyConfigLocalController>>();
        user.Setup(x => x.GetActorUserId()).Returns("APT_01");

        mediator.Setup(x => x.Send(It.IsAny<GetAptConfigLocalQry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AptConfigLocalResponse("DEFAULT_LAYANAN_ID", "WS-APT-01", ["LYAPT"]));
        mediator.Setup(x => x.Send(It.IsAny<ReplaceAptConfigLocalCmd>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AptConfigLocalResponse("DEFAULT_LAYANAN_ID", "WS-APT-01", ["LYAPT"]));

        var controller = new PharmacyConfigLocalController(mediator.Object, user.Object, logger.Object);

        var res1 = await controller.GetByKeyWorkstation("DEFAULT_LAYANAN_ID", "WS-APT-01") as OkObjectResult;
        res1.Should().NotBeNull();
        res1!.Value.Should().BeOfType<JSendOk>();

        var res2 = await controller.ReplaceByKeyWorkstation(
            "DEFAULT_LAYANAN_ID",
            "WS-APT-01",
            new ReplaceAptConfigLocalRequest(["LYAPT"])) as OkObjectResult;
        res2.Should().NotBeNull();
        res2!.Value.Should().BeOfType<JSendOk>();

        var getMethod = typeof(PharmacyConfigLocalController)
            .GetMethod(nameof(PharmacyConfigLocalController.GetByKeyWorkstation));
        var getAuthAttr = getMethod!.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: false)
            .Cast<AuthorizeAttribute>()
            .Single();
        getAuthAttr.Policy.Should().Be(ApotekConfigLocalPolicies.PolicyName);

        var putMethod = typeof(PharmacyConfigLocalController)
            .GetMethod(nameof(PharmacyConfigLocalController.ReplaceByKeyWorkstation));
        var putAuthAttr = putMethod!.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: false)
            .Cast<AuthorizeAttribute>()
            .Single();
        putAuthAttr.Policy.Should().Be(ApotekConfigLocalPolicies.PolicyName);
    }
}
