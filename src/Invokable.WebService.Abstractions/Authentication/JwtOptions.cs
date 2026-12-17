using Microsoft.AspNetCore.Authentication;

namespace Invokable.WebService.Authentication;

/// <summary>Options for the bearer token authentication scheme.</summary>
public sealed class JwtOptions : AuthenticationSchemeOptions
{
    /// <summary>Gets or sets the validator that validates bearer tokens; the host application supplies the implementation.</summary>
    public IWebServiceTokenValidator? TokenValidator { get; set; }
}
