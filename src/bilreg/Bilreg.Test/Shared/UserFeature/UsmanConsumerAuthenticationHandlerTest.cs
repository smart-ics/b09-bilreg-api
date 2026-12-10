using System.Security.Claims;
using System.Text.Encodings.Web;
using Bilreg.Api.Authorization;
using Bilreg.Application.Shared.User;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace Bilreg.Test.Shared.UserFeature;

public class UsmanConsumerAuthenticationHandlerTest
{
    private static async Task<AuthenticateResult> ExecuteHandlerAsync(
        IUsmanConsumerValidator validator,
        Action<HttpContext>? configureContext = null)
    {
        var options = new Mock<IOptionsMonitor<AuthenticationSchemeOptions>>();
        options.Setup(x => x.Get(UsmanConsumerAuthDefaults.AuthenticationScheme))
            .Returns(new AuthenticationSchemeOptions());

        var handler = new UsmanConsumerAuthenticationHandler(
            options.Object,
            NullLoggerFactory.Instance,
            UrlEncoder.Default,
            validator);

        var context = new DefaultHttpContext();
        configureContext?.Invoke(context);

        var scheme = new AuthenticationScheme(
            UsmanConsumerAuthDefaults.AuthenticationScheme,
            UsmanConsumerAuthDefaults.AuthenticationScheme,
            typeof(UsmanConsumerAuthenticationHandler));

        await handler.InitializeAsync(scheme, context);
        return await handler.AuthenticateAsync();
    }

    [Fact]
    public async Task AuthenticateAsync_NoHeaders_ReturnsNoResult()
    {
        // Arrange
        var validator = new Mock<IUsmanConsumerValidator>();

        // Act
        var result = await ExecuteHandlerAsync(validator.Object);

        // Assert
        result.None.Should().BeTrue();
        result.Succeeded.Should().BeFalse();
        validator.Verify(x => x.ValidateAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("Emr2Api", null)]
    [InlineData(null, "secret")]
    [InlineData("", "secret")]
    [InlineData("Emr2Api", "")]
    public async Task AuthenticateAsync_IncompleteHeaders_ReturnsFail(string? consId, string? secretKey)
    {
        // Arrange
        var validator = new Mock<IUsmanConsumerValidator>();

        // Act
        var result = await ExecuteHandlerAsync(validator.Object, ctx =>
        {
            if (consId is not null)
                ctx.Request.Headers[UsmanConsumerAuthDefaults.ConsIdHeaderName] = consId;
            if (secretKey is not null)
                ctx.Request.Headers[UsmanConsumerAuthDefaults.SecretKeyHeaderName] = secretKey;
        });

        // Assert
        result.Succeeded.Should().BeFalse();
        result.Failure.Should().NotBeNull();
        validator.Verify(x => x.ValidateAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AuthenticateAsync_InvalidCredentials_ReturnsFail()
    {
        // Arrange
        var validator = new Mock<IUsmanConsumerValidator>();
        validator.Setup(x => x.ValidateAsync("Emr2Api", "wrong", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // Act
        var result = await ExecuteHandlerAsync(validator.Object, ctx =>
        {
            ctx.Request.Headers["consid"] = "Emr2Api";
            ctx.Request.Headers["secretkey"] = "wrong";
        });

        // Assert
        result.Succeeded.Should().BeFalse();
        result.Failure.Should().NotBeNull();
    }

    [Fact]
    public async Task AuthenticateAsync_ValidCredentials_ReturnsSuccessWithClaims()
    {
        // Arrange
        var validator = new Mock<IUsmanConsumerValidator>();
        validator.Setup(x => x.ValidateAsync("Emr2Api", "valid-secret", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        var result = await ExecuteHandlerAsync(validator.Object, ctx =>
        {
            ctx.Request.Headers[UsmanConsumerAuthDefaults.ConsIdHeaderName] = "Emr2Api";
            ctx.Request.Headers[UsmanConsumerAuthDefaults.SecretKeyHeaderName] = "valid-secret";
        });

        // Assert
        result.Succeeded.Should().BeTrue();
        result.Principal.Should().NotBeNull();
        result.Principal!.Identity!.Name.Should().Be("Emr2Api");
        result.Principal.FindFirst(ClaimTypes.Name)?.Value.Should().Be("Emr2Api");
        result.Principal.FindFirst("auth_scheme")?.Value.Should().Be(UsmanConsumerAuthDefaults.AuthenticationScheme);
    }
}
