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
using Moq;
using Nuna.Lib.ActionResultHelper;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.ApotekContext.ConfigFeature;

public class PharmacyConfigTests
{
    private readonly Mock<IAptConfigRepo> _repo = new();
    private readonly Mock<ILayananRepo> _layananRepo = new();

    [Fact]
    public async Task GetLayananApotek_ShouldReturnConfiguredOptions()
    {
        var expected = new List<LayananApotekOption>
        {
            new("LYAPT", "Apotek Rawat Jalan"),
            new("LYIGD", "Apotek IGD")
        };
        _repo.Setup(x => x.ListLayananApotek()).Returns(expected);

        var sut = new GetLayananApotekHandler(_repo.Object);
        var result = await sut.Handle(new GetLayananApotekQry(), CancellationToken.None);

        result.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public async Task GetAptConfig_ShouldNormalizeKeyAndReturnValues()
    {
        _repo.Setup(x => x.ListByKey("LAYANAN_APOTEK"))
            .Returns([
                new AptConfigModel("LAYANAN_APOTEK", "LYAPT", "SYS", DateTime.Today, "", new DateTime(3000, 1, 1)),
                new AptConfigModel("LAYANAN_APOTEK", "LYIGD", "SYS", DateTime.Today, "", new DateTime(3000, 1, 1))
            ]);

        var sut = new GetAptConfigHandler(_repo.Object);
        var result = await sut.Handle(new GetAptConfigQry(" layanan_apotek "), CancellationToken.None);

        result.ConfigKey.Should().Be("LAYANAN_APOTEK");
        result.Values.Should().Equal("LYAPT", "LYIGD");
    }

    [Fact]
    public async Task ReplaceAptConfig_WhenLayananApotekValid_ShouldValidateAgainstTaLayananAndSave()
    {
        _layananRepo.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "LYAPT")))
            .Returns(MayBe.From(LayananType.Default with { LayananId = "LYAPT", LayananName = "Apotek" }));
        _layananRepo.Setup(x => x.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == "LYIGD")))
            .Returns(MayBe.From(LayananType.Default with { LayananId = "LYIGD", LayananName = "Apotek IGD" }));

        var sut = new ReplaceAptConfigHandler(_repo.Object, _layananRepo.Object);
        var result = await sut.Handle(
            new ReplaceAptConfigCmd("layanan_apotek", [" LYAPT ", "LYIGD", "LYAPT"], "ADMIN1"),
            CancellationToken.None);

        result.ConfigKey.Should().Be("LAYANAN_APOTEK");
        result.Values.Should().Equal("LYAPT", "LYIGD");
        _repo.Verify(x => x.ReplaceByKey(
            "LAYANAN_APOTEK",
            It.Is<IReadOnlyList<string>>(v => v.SequenceEqual(new[] { "LYAPT", "LYIGD" })),
            "ADMIN1",
            It.IsAny<DateTime>()), Times.Once);
    }

    [Fact]
    public async Task ReplaceAptConfig_WhenUnknownLayanan_ShouldThrowArgumentException()
    {
        _layananRepo.Setup(x => x.LoadEntity(It.IsAny<ILayananKey>()))
            .Returns(MayBe<LayananType>.None);

        var sut = new ReplaceAptConfigHandler(_repo.Object, _layananRepo.Object);
        var act = () => sut.Handle(
            new ReplaceAptConfigCmd(AptConfigKeys.LayananApotek, ["NOPE1"], "ADMIN1"),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*NOPE1*ta_layanan*");
        _repo.Verify(x => x.ReplaceByKey(It.IsAny<string>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task ReplaceAptConfig_WhenLayananIdExceeds5Chars_ShouldThrowArgumentException()
    {
        var sut = new ReplaceAptConfigHandler(_repo.Object, _layananRepo.Object);
        var act = () => sut.Handle(
            new ReplaceAptConfigCmd(AptConfigKeys.LayananApotek, ["TOO_LONG_ID"], "ADMIN1"),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*5 karakter*");
    }

    [Fact]
    public async Task PharmacyConfigController_ShouldExposeExpectedEndpointsAndAuth()
    {
        var mediator = new Mock<IMediator>();
        var user = new Mock<ICurrentUserContext>();
        user.Setup(x => x.GetActorUserId()).Returns("ADMIN_01");

        mediator.Setup(x => x.Send(It.IsAny<GetLayananApotekQry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new LayananApotekOption("LYAPT", "Apotek")]);
        mediator.Setup(x => x.Send(It.IsAny<GetAptConfigQry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AptConfigResponse("LAYANAN_APOTEK", ["LYAPT"]));
        mediator.Setup(x => x.Send(It.IsAny<ReplaceAptConfigCmd>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AptConfigResponse("LAYANAN_APOTEK", ["LYAPT"]));

        var controller = new PharmacyConfigController(mediator.Object, user.Object);

        var res1 = await controller.GetLayananApotek() as OkObjectResult;
        res1.Should().NotBeNull();
        res1!.Value.Should().BeOfType<JSendOk>();

        var res2 = await controller.GetByKey("LAYANAN_APOTEK") as OkObjectResult;
        res2.Should().NotBeNull();
        res2!.Value.Should().BeOfType<JSendOk>();

        var res3 = await controller.ReplaceByKey("LAYANAN_APOTEK", new ReplaceAptConfigRequest(["LYAPT"])) as OkObjectResult;
        res3.Should().NotBeNull();
        res3!.Value.Should().BeOfType<JSendOk>();

        var putMethod = typeof(PharmacyConfigController).GetMethod(nameof(PharmacyConfigController.ReplaceByKey));
        var authAttr = putMethod!.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: false).Cast<AuthorizeAttribute>().Single();
        authAttr.Policy.Should().Be(Bilreg.Api.Authorization.ApotekConfigPolicies.PolicyName);
    }

    [Theory]
    [InlineData("11", "11")]
    [InlineData("11.5", "11.5")]
    [InlineData("0", "0")]
    [InlineData("100", "100")]
    public async Task ReplaceAptConfig_WhenTaxPenjualanValid_ShouldNormalizeAndSave(string input, string expectedNormalized)
    {
        var sut = new ReplaceAptConfigHandler(_repo.Object, _layananRepo.Object);
        var result = await sut.Handle(
            new ReplaceAptConfigCmd("tax_penjualan", [input], "ADMIN1"),
            CancellationToken.None);

        result.ConfigKey.Should().Be(AptConfigKeys.TaxPenjualan);
        result.Values.Should().Equal(expectedNormalized);
        _repo.Verify(x => x.ReplaceByKey(
            AptConfigKeys.TaxPenjualan,
            It.Is<IReadOnlyList<string>>(v => v.SequenceEqual(new[] { expectedNormalized })),
            "ADMIN1",
            It.IsAny<DateTime>()), Times.Once);
    }

    [Fact]
    public async Task ReplaceAptConfig_WhenTaxPenjualanEmptyOrMultiple_ShouldThrowArgumentException()
    {
        var sut = new ReplaceAptConfigHandler(_repo.Object, _layananRepo.Object);

        var actEmpty = () => sut.Handle(
            new ReplaceAptConfigCmd(AptConfigKeys.TaxPenjualan, [], "ADMIN1"),
            CancellationToken.None);
        await actEmpty.Should().ThrowAsync<ArgumentException>();

        var actMulti = () => sut.Handle(
            new ReplaceAptConfigCmd(AptConfigKeys.TaxPenjualan, ["11", "12"], "ADMIN1"),
            CancellationToken.None);
        await actMulti.Should().ThrowAsync<ArgumentException>();

        _repo.Verify(x => x.ReplaceByKey(It.IsAny<string>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("-1")]
    [InlineData("100.01")]
    public async Task ReplaceAptConfig_WhenTaxPenjualanInvalid_ShouldThrowArgumentException(string invalidValue)
    {
        var sut = new ReplaceAptConfigHandler(_repo.Object, _layananRepo.Object);
        var act = () => sut.Handle(
            new ReplaceAptConfigCmd(AptConfigKeys.TaxPenjualan, [invalidValue], "ADMIN1"),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
        _repo.Verify(x => x.ReplaceByKey(It.IsAny<string>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>(), It.IsAny<DateTime>()), Times.Never);
    }
}
