using System.Security.Claims;
using Bilreg.Api.Authorization;
using Microsoft.AspNetCore.Authorization;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.Authorization;

public class CaseInsensitiveRoleAuthorizationHandlerTests
{
    private static AuthorizationHandlerContext CreateContext(params string[] roleClaimValues)
    {
        var identity = new ClaimsIdentity(roleClaimValues.Select(r => new Claim(ClaimTypes.Role, r)).ToList(), "Test");
        var principal = new ClaimsPrincipal(identity);
        return new AuthorizationHandlerContext(
            [new CaseInsensitiveRoleRequirement(["Administrator", "ApotekerSupervisor", "Celestial"])],
            principal,
            null);
    }

    [Theory]
    [InlineData("CELESTIAL")]
    [InlineData("celestial")]
    [InlineData("Celestial")]
    [InlineData("ADMINISTRATOR")]
    [InlineData("APT-SPV")]
    public async Task Should_Succeed_When_Any_Allowed_Role_Present_Any_Case(string roleValue)
    {
        var context = CreateContext(roleValue);
        var handler = new CaseInsensitiveRoleAuthorizationHandler();

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeTrue();
    }

    [Fact]
    public async Task Should_Fail_When_Only_Unauthorized_Role_Present()
    {
        var context = CreateContext("APT-USER");
        var handler = new CaseInsensitiveRoleAuthorizationHandler();

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task Should_Fail_When_No_Roles_And_Unauthenticated()
    {
        var identity = new ClaimsIdentity(new List<Claim>(), "Test");
        var context = new AuthorizationHandlerContext(
            [new CaseInsensitiveRoleRequirement(["Celestial"])],
            new ClaimsPrincipal(identity),
            null);
        var handler = new CaseInsensitiveRoleAuthorizationHandler();

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }
}
