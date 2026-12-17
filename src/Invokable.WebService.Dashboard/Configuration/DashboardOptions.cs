using System;

namespace Invokable.WebService.Dashboard;

/// <summary>Configures the dashboard of Invokable.WebService.</summary>
public sealed class DashboardOptions
{
    /// <summary>Gets or sets the path of the dashboard; the default is "/dashboard".</summary>
    public string Path { get; set; } = "/dashboard";

    /// <summary>Gets or sets the title displayed in the dashboard; the default is "Invokable Dashboard".</summary>
    public string Title { get; set; } = "Invokable Dashboard";
}
