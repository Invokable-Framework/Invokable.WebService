namespace Invokable.WebService.Abstractions.Authentication;

/// <summary>Lists the authorization policy names of the web service.</summary>
public static class WebServicePolicies
{
    /// <summary>Requires an authenticated request for the REST API endpoints.</summary>
    public const string RestApi = "Invokable.WebService.RestApi";

    /// <summary>Requires an authenticated request for the dashboard endpoints.</summary>
    public const string Dashboard = "Invokable.WebService.Dashboard";
}
