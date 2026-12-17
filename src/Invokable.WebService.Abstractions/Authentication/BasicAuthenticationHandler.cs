using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Threading.Tasks;

namespace Invokable.WebService.Abstractions.Authentication;

/// <summary>Authenticates dashboard requests with Basic credentials validated through the configured credential validator.</summary>
public sealed class BasicAuthenticationHandler : AuthenticationHandler<BasicAuthenticationOptions>
{
    /// <summary>Creates the handler.</summary>
    /// <param name="options">The options monitor of the scheme.</param>
    /// <param name="logger">The logger factory of the scheme.</param>
    /// <param name="encoder">The URL encoder of the scheme.</param>
    public BasicAuthenticationHandler(IOptionsMonitor<BasicAuthenticationOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    /// <inheritdoc />
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var authorization = Request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(authorization) || !authorization.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.NoResult();
        }

        if (Options.Validator is null)
        {
            Logger.LogWarning("Basic credentials were supplied but no credential validator is configured.");
            return AuthenticateResult.Fail("No credential validator is configured.");
        }

        string userName;
        string password;
        try
        {
            var credentials = Encoding.UTF8.GetString(Convert.FromBase64String(authorization["Basic ".Length..]));
            var separator = credentials.IndexOf(':', StringComparison.Ordinal);
            if (separator < 0)
            {
                return AuthenticateResult.Fail("The Basic credentials are malformed.");
            }

            userName = credentials[..separator];
            password = credentials[(separator + 1)..];
        }
        catch (FormatException)
        {
            return AuthenticateResult.Fail("The Basic credentials are malformed.");
        }

        if (!await Options.Validator.ValidateAsync(userName, password, Context.RequestAborted))
        {
            Logger.LogWarning("Invalid dashboard credentials were supplied for {Path}.", Request.Path);
            return AuthenticateResult.Fail("The credentials are invalid.");
        }

        var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, userName) }, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme.Name);

        return AuthenticateResult.Success(ticket);
    }

    /// <inheritdoc />
    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.WWWAuthenticate = $"Basic realm=\"{Options.Realm}\", charset=\"UTF-8\"";
        return base.HandleChallengeAsync(properties);
    }
}
