using System.Collections.Generic;
using System.Text.Json;

namespace Invokable.WebService.Dashboard.Models;

/// <summary>Describes the execution request of the dashboard: optional argument values keyed by parameter name.</summary>
public sealed class DashboardExecuteRequest
{
    /// <summary>Gets the argument values for the target-method parameters, keyed by parameter name.</summary>
    public IReadOnlyDictionary<string, JsonElement>? Arguments { get; init; }
}
