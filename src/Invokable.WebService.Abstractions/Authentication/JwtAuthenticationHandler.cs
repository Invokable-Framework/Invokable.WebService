using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Threading.Tasks;

namespace Invokable.WebService.Abstractions.Authentication;

/// <summary>Authenticates requests with a bearer token validated through the configured token validator.</summary>
public sealed class JwtAuthenticationHandler : AuthenticationHandler<JwtOptions>
{
    /// <summary>Creates the handler.</summary>
    /// <param name="options">The options monitor of the scheme.</param>
    /// <param name="logger">The logger factory of the scheme.</param>
    /// <param name="encoder">The URL encoder of the scheme.</param>
    public JwtAuthenticationHandler(IOptionsMonitor<JwtOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    /// <inheritdoc />
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var authorization = Request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(authorization) || !authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.NoResult();
        }

        if (Options.TokenValidator is null)
        {
            Logger.LogWarning("A bearer token was supplied but no token validator is configured.");
            return AuthenticateResult.Fail("No token validator is configured.");
        }

        var token = authorization["Bearer ".Length..].Trim();
        var principal = await Options.TokenValidator.ValidateTokenAsync(token, Context.RequestAborted);
        if (principal is null)
        {
            Logger.LogWarning("An invalid bearer token was supplied for {Path}.", Request.Path);
            return AuthenticateResult.Fail("The bearer token is invalid.");
        }

        var ticket = new AuthenticationTicket(principal, Scheme.Name);
        return AuthenticateResult.Success(ticket);
    }

    /// <inheritdoc />
    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.WWWAuthenticate = "Bearer";
        return base.HandleChallengeAsync(properties);
    }
}
