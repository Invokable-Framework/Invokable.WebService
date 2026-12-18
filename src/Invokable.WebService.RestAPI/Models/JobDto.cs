using Invokable;
using Invokable.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Invokable.WebService.RestAPI.Models;

/// <summary>Describes a registered job in the REST API.</summary>
public sealed class JobDto
{
    /// <summary>Gets the stable identifier of the job.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Gets the display name of the job.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets the name of the type declaring the target method.</summary>
    public string? TargetType { get; init; }

    /// <summary>Gets the name of the target method.</summary>
    public string TargetMethod { get; init; } = string.Empty;

    /// <summary>Gets the lifetime used when Invokable.Core creates the target object.</summary>
    public TargetObjectLifetime TargetObjectLifetime { get; init; }

    /// <summary>Gets the maximum number of parallel executions; <see langword="null"/> means unlimited.</summary>
    public int? MaxConcurrency { get; init; }

    /// <summary>Gets the maximum number of waiting executions; <see langword="null"/> means no queue.</summary>
    public int? MaxQueueDepth { get; init; }

    /// <summary>Gets the maximum duration of an execution; <see langword="null"/> means unlimited.</summary>
    public TimeSpan? Timeout { get; init; }
    /// <summary>Gets a value indicating whether the job accepts executions; a disabled job skips every execution.</summary>
    public bool Enabled { get; init; }

    /// <summary>Gets the names of the default arguments of the job.</summary>
    public IReadOnlyCollection<string> DefaultArgumentNames { get; init; } = Array.Empty<string>();

    /// <summary>Creates a DTO from a registered job.</summary>
    /// <param name="job">The registered job.</param>
    public static JobDto FromJob(IJob job)
    {
        ArgumentNullException.ThrowIfNull(job);

        return new JobDto
        {
            Id = job.Id,
            Name = job.Name,
            TargetType = job.TargetMethod.DeclaringType?.Name,
            TargetMethod = job.TargetMethod.Name,
            TargetObjectLifetime = job.TargetObjectLifetime,
            MaxConcurrency = job.MaxConcurrency,
            MaxQueueDepth = job.MaxQueueDepth,
            Timeout = job.Timeout,
            Enabled = job.Enabled,
            DefaultArgumentNames = job.DefaultArguments.Keys.ToArray()
        };
    }
}
