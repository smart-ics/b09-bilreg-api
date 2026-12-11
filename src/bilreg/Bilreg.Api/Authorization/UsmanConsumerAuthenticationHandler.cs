using System.Security.Claims;
using System.Text.Encodings.Web;
using Bilreg.Application.Shared.User;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Bilreg.Api.Authorization;

public class UsmanConsumerAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private readonly IUsmanConsumerValidator _validator;

    public UsmanConsumerAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IUsmanConsumerValidator validator)
        : base(options, logger, encoder)
    {
        _validator = validator;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var hasConsId = Request.Headers.TryGetValue(UsmanConsumerAuthDefaults.ConsIdHeaderName, out var consIdValues);
        var hasSecretKey = Request.Headers.TryGetValue(UsmanConsumerAuthDefaults.SecretKeyHeaderName, out var secretKeyValues);

        if (!hasConsId && !hasSecretKey)
            return AuthenticateResult.NoResult();

        var consId = consIdValues.ToString().Trim();
        var secretKey = secretKeyValues.ToString();

        if (string.IsNullOrWhiteSpace(consId) || string.IsNullOrWhiteSpace(secretKey))
            return AuthenticateResult.Fail("Missing ConsId or SecretKey header.");

        var isValid = await _validator.ValidateAsync(consId, secretKey, Context.RequestAborted);
        if (!isValid)
        {
            Logger.LogWarning("UsmanConsumer authentication failed for ConsId {ConsId}", consId);
            return AuthenticateResult.Fail("Invalid consumer credentials.");
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.Name, consId),
            new Claim("auth_scheme", UsmanConsumerAuthDefaults.AuthenticationScheme)
        };
        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme.Name);

        return AuthenticateResult.Success(ticket);
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        if (Response.HasStarted)
            return Task.CompletedTask;

        return base.HandleChallengeAsync(properties);
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        if (Response.HasStarted)
            return Task.CompletedTask;

        return base.HandleForbiddenAsync(properties);
    }
}
