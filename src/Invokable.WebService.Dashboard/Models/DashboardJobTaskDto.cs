using Invokable;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Invokable.WebService.Dashboard.Models;

/// <summary>Describes a job task journal entry in the dashboard data API.</summary>
public sealed class DashboardJournalEntryDto
{
    /// <summary>Gets the UTC time at which the entry was recorded.</summary>
    public DateTime Timestamp { get; init; }

    /// <summary>Gets the log level of the entry.</summary>
    public LogLevel Level { get; init; }

    /// <summary>Gets the formatted message of the entry.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Gets the full representation of the logged exception, if the entry carries one.</summary>
    public string? StackTrace { get; init; }

    /// <summary>Creates a DTO from a journal entry.</summary>
    /// <param name="entry">The journal entry.</param>
    public static DashboardJournalEntryDto FromEntry(JobTaskJournalEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        return new DashboardJournalEntryDto
        {
            Timestamp = entry.Timestamp,
            Level = entry.Level,
            Message = entry.Message,
            StackTrace = entry.StackTrace
        };
    }
}

/// <summary>Describes one execution of a job in the dashboard data API.</summary>
public sealed class DashboardJobTaskDto
{
    /// <summary>Gets the unique identifier of the job task.</summary>
    public Guid JobTaskId { get; init; }

    /// <summary>Gets the current or final status of the execution.</summary>
    public JobTaskStatusEnum Status { get; init; }

    /// <summary>Gets the UTC time at which the execution was requested.</summary>
    public DateTime SignalDate { get; init; }

    /// <summary>Gets the UTC time at which the execution began, if it started.</summary>
    public DateTime? StartDate { get; init; }

    /// <summary>Gets the UTC time at which the execution ended, if it finished.</summary>
    public DateTime? EndDate { get; init; }

    /// <summary>Gets the time spent after execution started, when both timestamps are available.</summary>
    public TimeSpan? ExecutionDuration { get; init; }

    /// <summary>Gets the total time from the execution signal until completion, when available.</summary>
    public TimeSpan? TotalDuration { get; init; }

    /// <summary>Gets the state of the running execution, if the target method set one.</summary>
    public string? State { get; init; }

    /// <summary>Gets the status message of the execution, for example the failure reason.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Gets the value returned by the target method, if it returned a value.</summary>
    public object? Result { get; init; }

    /// <summary>Gets the journal of the execution.</summary>
    public IReadOnlyList<DashboardJournalEntryDto> Journal { get; init; } = Array.Empty<DashboardJournalEntryDto>();

    /// <summary>Creates a DTO from a job task.</summary>
    /// <param name="jobTask">The job task.</param>
    /// <param name="journal">The journal entries of the job task, read from the journal service.</param>
    public static DashboardJobTaskDto FromJobTask(IJobTask jobTask, IReadOnlyList<JobTaskJournalEntry> journal)
    {
        ArgumentNullException.ThrowIfNull(jobTask);
        ArgumentNullException.ThrowIfNull(journal);

        return new DashboardJobTaskDto
        {
            JobTaskId = jobTask.JobTaskId,
            Status = jobTask.Status.Status,
            SignalDate = jobTask.SignalDate,
            StartDate = jobTask.StartDate,
            EndDate = jobTask.EndDate,
            ExecutionDuration = jobTask.ExecutionDuration,
            TotalDuration = jobTask.TotalDuration,
            State = jobTask.State,
            Message = jobTask.Status.Message,
            Result = jobTask.Result,
            Journal = journal.Select(DashboardJournalEntryDto.FromEntry).ToArray()
        };
    }
}
