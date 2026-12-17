using Microsoft.AspNetCore.Authentication;
using System.Collections.Generic;

namespace Invokable.WebService.Abstractions.Authentication;

/// <summary>Options for the API key authentication scheme.</summary>
public sealed class ApiKeyOptions : AuthenticationSchemeOptions
{
    /// <summary>Gets or sets the name of the header that carries the API key; the default is "X-API-Key".</summary>
    public string HeaderName { get; set; } = "X-API-Key";

    /// <summary>Gets the valid API keys; every key in this list authenticates the request.</summary>
    public IList<string> Keys { get; } = new List<string>();
}
