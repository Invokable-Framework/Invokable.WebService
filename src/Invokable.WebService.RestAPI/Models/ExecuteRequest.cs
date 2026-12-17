using System.Collections.Generic;
using System.Text.Json;

namespace Invokable.WebService.RestAPI.Models;

/// <summary>The request body of the execute endpoint.</summary>
/// <param name="Arguments">Optional argument values for target-method parameters, keyed by parameter name.</param>
public sealed record ExecuteRequest(IReadOnlyDictionary<string, JsonElement>? Arguments);
