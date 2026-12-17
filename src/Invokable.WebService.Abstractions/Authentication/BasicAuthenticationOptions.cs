using Microsoft.AspNetCore.Authentication;

namespace Invokable.WebService.Abstractions.Authentication;

/// <summary>Options for the basic authentication scheme of the dashboard.</summary>
public sealed class BasicAuthenticationOptions : AuthenticationSchemeOptions
{
    /// <summary>Gets or sets the realm reported to the browser; the default is "Invokable.WebService.Dashboard".</summary>
    public string Realm { get; set; } = "Invokable.WebService.Dashboard";

    /// <summary>Gets or sets the validator that validates user name and password; the host application supplies the implementation.</summary>
    public IDashboardCredentialValidator? Validator { get; set; }
}
