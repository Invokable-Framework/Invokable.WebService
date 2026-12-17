using Invokable.Pipeline;
using System;

namespace Invokable.WebService.RestAPI.Models;

/// <summary>Describes a registered execution middleware in the REST API.</summary>
public sealed class ExecutionMiddlewareDto
{
    /// <summary>Gets the full name of the middleware type.</summary>
    public string Type { get; init; } = string.Empty;

    /// <summary>Creates a DTO from a middleware type.</summary>
    /// <param name="middlewareType">The middleware type in pipeline order.</param>
    public static ExecutionMiddlewareDto FromType(Type middlewareType)
    {
        ArgumentNullException.ThrowIfNull(middlewareType);

        return new ExecutionMiddlewareDto
        {
            Type = middlewareType.FullName ?? middlewareType.Name
        };
    }
}
