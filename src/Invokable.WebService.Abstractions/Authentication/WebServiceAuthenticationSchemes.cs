namespace Invokable.WebService.Abstractions.Authentication;

/// <summary>Lists the authentication scheme names of the web service.</summary>
public static class WebServiceAuthenticationSchemes
{
    /// <summary>The scheme that authenticates requests with an API key header.</summary>
    public const string ApiKey = "Invokable.ApiKey";

    /// <summary>The scheme that authenticates requests with a bearer token.</summary>
    public const string Jwt = "Invokable.Jwt";

    /// <summary>The scheme that authenticates requests with Basic credentials.</summary>
    public const string Basic = "Invokable.Basic";
}
