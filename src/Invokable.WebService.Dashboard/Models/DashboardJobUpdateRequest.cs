namespace Invokable.WebService.Dashboard.Models;

/// <summary>Requests a partial update of a registered job; <see langword="null"/> leaves a field unchanged.</summary>
public sealed class DashboardJobUpdateRequest
{
    /// <summary>Gets or sets the new display name of the job, or <see langword="null"/> to keep the current name.</summary>
    public string? Name { get; set; }

    /// <summary>Gets or sets whether the job accepts executions, or <see langword="null"/> to keep the current state.</summary>
    public bool? Enabled { get; set; }
}
