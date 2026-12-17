using Invokable;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Invokable.WebService.Dashboard.Models;

/// <summary>Describes a target-method parameter that must be supplied as an execution argument.</summary>
/// <param name="Name">The parameter name.</param>
/// <param name="Type">The display name of the parameter type.</param>
public sealed record DashboardJobParameterDto(string Name, string Type);

/// <summary>Describes a registered job in the dashboard data API.</summary>
public sealed class DashboardJobDto
{
    /// <summary>Gets the stable identifier of the job.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Gets the display name of the job.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets the name of the type declaring the target method.</summary>
    public string? TargetType { get; init; }

    /// <summary>Gets the name of the target method.</summary>
    public string TargetMethod { get; init; } = string.Empty;

    /// <summary>Gets the number of currently running executions of the job.</summary>
    public int RunningTasks { get; init; }

    /// <summary>Gets the number of currently queued executions of the job.</summary>
    public int PendingTasks { get; init; }

    /// <summary>Gets the number of failed executions of the job that are still cached.</summary>
    public int FailedTasks { get; init; }

    /// <summary>Gets the target-method parameters that must be supplied as execution arguments.</summary>
    public IReadOnlyList<DashboardJobParameterDto> Parameters { get; init; } = Array.Empty<DashboardJobParameterDto>();

    /// <summary>Creates a DTO from a registered job.</summary>
    /// <param name="job">The registered job.</param>
    /// <param name="recordedTasks">The recorded job tasks of the job, used to count running, queued, and failed executions.</param>
    public static DashboardJobDto FromJob(IJob job, IReadOnlyCollection<IJobTask> recordedTasks)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(recordedTasks);

        return new DashboardJobDto
        {
            Id = job.Id,
            Name = job.Name,
            TargetType = job.TargetMethod.DeclaringType?.Name,
            TargetMethod = job.TargetMethod.Name,
            RunningTasks = recordedTasks.Count(task => task.Status.Status == JobTaskStatusEnum.Running),
            PendingTasks = recordedTasks.Count(task => task.Status.Status == JobTaskStatusEnum.Pending),
            FailedTasks = recordedTasks.Count(task => task.Status.Status == JobTaskStatusEnum.Failed),
            Parameters = job.TargetMethod.GetParameters()
                .Where(parameter => parameter.Name is not null && !IsSuppliedByFramework(parameter))
                .Select(parameter => new DashboardJobParameterDto(parameter.Name!, parameter.ParameterType.Name))
                .ToArray()
        };
    }

    /// <summary>Gets a value indicating whether the target method receives the parameter from the execution framework instead of an explicit argument.</summary>
    /// <param name="parameter">The target-method parameter.</param>
    /// <returns><see langword="true"/> when the execution framework supplies the parameter.</returns>
    private static bool IsSuppliedByFramework(System.Reflection.ParameterInfo parameter)
    {
        var parameterType = parameter.ParameterType;
        return parameter.HasDefaultValue
            || parameterType == typeof(CancellationToken)
            || typeof(IJobExecutionContext).IsAssignableFrom(parameterType)
            || parameterType == typeof(ILogger);
    }
}
