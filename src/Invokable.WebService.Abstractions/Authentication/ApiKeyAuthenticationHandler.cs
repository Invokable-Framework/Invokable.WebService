using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Linq;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Threading.Tasks;

namespace Invokable.WebService.Abstractions.Authentication;

/// <summary>Authenticates requests with an API key carried in a header.</summary>
public sealed class ApiKeyAuthenticationHandler : AuthenticationHandler<ApiKeyOptions>
{
    /// <summary>Creates the handler.</summary>
    /// <param name="options">The options monitor of the scheme.</param>
    /// <param name="logger">The logger factory of the scheme.</param>
    /// <param name="encoder">The URL encoder of the scheme.</param>
    public ApiKeyAuthenticationHandler(IOptionsMonitor<ApiKeyOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    /// <inheritdoc />
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var apiKey = Request.Headers[Options.HeaderName].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        if (!Options.Keys.Contains(apiKey, StringComparer.Ordinal))
        {
            Logger.LogWarning("An invalid API key was supplied for {Path}.", Request.Path);
            return Task.FromResult(AuthenticateResult.Fail("The API key is invalid."));
        }

        var identity = new ClaimsIdentity(Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme.Name);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
