using System.Security.Claims;
using Bilreg.Api.Authorization;
using FluentAssertions;
using Microsoft.AspNetCore.Http;

namespace Bilreg.Test.Authorization;

public class HttpCurrentUserContextTests
{
    private static HttpCurrentUserContext CreateSut(HttpContext? httpContext)
    {
        var accessor = new HttpContextAccessor { HttpContext = httpContext };
        return new HttpCurrentUserContext(accessor);
    }

    [Fact]
    public void TryGetActorUserName_WhenAuthenticatedWithNameClaim_ReturnsTrimmedUserName()
    {
        var identity = new ClaimsIdentity(
        [
            new Claim("pegId", "PEG001"),
            new Claim(ClaimTypes.Name, "  dr.budi  ")
        ], "Bearer");
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
        var sut = CreateSut(context);

        var result = sut.TryGetActorUserName();

        result.Should().Be("dr.budi");
        sut.GetActorUserId().Should().Be("PEG001");
    }

    [Fact]
    public void TryGetActorUserName_WhenNameClaimMissingButIdentityNamePresent_ReturnsIdentityName()
    {
        var identity = new ClaimsIdentity(
        [
            new Claim("custom_name", "siti.aminah")
        ], "Bearer", "custom_name", ClaimTypes.Role);
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
        var sut = CreateSut(context);

        var result = sut.TryGetActorUserName();

        result.Should().Be("siti.aminah");
    }

    [Theory]
    [InlineData("BilregApiAccessToken")]
    [InlineData("bilregapiaccesstoken")]
    public void TryGetActorUserName_WhenSystemTokenSubject_ReturnsNull(string subject)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, subject)
        ], "Bearer");
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
        var sut = CreateSut(context);

        var result = sut.TryGetActorUserName();

        result.Should().BeNull();
    }

    [Fact]
    public void TryGetActorUserName_WhenUnauthenticated_ReturnsNull()
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "dr.budi")
        ]);
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
        var sut = CreateSut(context);

        var result = sut.TryGetActorUserName();

        result.Should().BeNull();
    }

    [Fact]
    public void TryGetActorUserName_WhenHttpContextIsNull_ReturnsNull()
    {
        var sut = CreateSut(null);

        var result = sut.TryGetActorUserName();

        result.Should().BeNull();
    }
}
