using Invokable;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Invokable.WebService.Dashboard.Models;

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

    /// <summary>Creates a DTO from a registered job.</summary>
    /// <param name="job">The registered job.</param>
    /// <param name="recordedTasks">The recorded job tasks of the job, used to count running and queued executions.</param>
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
            PendingTasks = recordedTasks.Count(task => task.Status.Status == JobTaskStatusEnum.Pending)
        };
    }
}
