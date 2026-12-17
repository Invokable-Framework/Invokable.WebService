using System;

namespace Invokable.WebService.Dashboard.Configuration;

/// <summary>Configures the dashboard of Invokable.WebService.</summary>
public sealed class DashboardOptions
{
    /// <summary>Gets or sets the path of the dashboard; the default is "/" (the root of the web service).</summary>
    public string Path { get; set; } = "/";

    /// <summary>Gets or sets the title displayed in the dashboard; the default is "Invokable Dashboard".</summary>
    public string Title { get; set; } = "Invokable Dashboard";
}
