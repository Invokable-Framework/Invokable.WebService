using Invokable;
using Invokable.Service;
using Invokable.WebService.Abstractions;
using Invokable.WebService.RestAPI.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Invokable.WebService.RestAPI.Controllers;

/// <summary>Reads registered jobs and triggers their execution.</summary>
[ApiController]
[Route("api/jobs")]
public sealed class JobsController : ControllerBase
{
    private readonly IJobService jobService;
    private readonly IJobTaskService jobTaskService;
    private readonly IJobTaskJournalService journalService;

    /// <summary>Creates the controller.</summary>
    /// <param name="jobService">The job service of the host application.</param>
    /// <param name="jobTaskService">The job task service of the host application.</param>
    /// <param name="journalService">The journal service owning the journal of every job task.</param>
    public JobsController(IJobService jobService, IJobTaskService jobTaskService, IJobTaskJournalService journalService)
    {
        this.jobService = jobService ?? throw new ArgumentNullException(nameof(jobService));
        this.jobTaskService = jobTaskService ?? throw new ArgumentNullException(nameof(jobTaskService));
        this.journalService = journalService ?? throw new ArgumentNullException(nameof(journalService));
    }

    /// <summary>Reads all registered jobs.</summary>
    /// <returns>All registered jobs.</returns>
    [HttpGet]
    public ActionResult<IReadOnlyCollection<JobDto>> ReadAll()
    {
        var jobs = jobService.ReadAll().Select(JobDto.FromJob).ToArray();

        return Ok(jobs);
    }

    /// <summary>Reads a registered job by its identifier.</summary>
    /// <param name="jobId">The stable identifier of the job.</param>
    /// <returns>The registered job.</returns>
    [HttpGet("{jobId}")]
    public ActionResult<JobDto> Read(string jobId)
    {
        var job = jobService.Find(jobId);
        if (job is null)
        {
            return NotFound();
        }

        return Ok(JobDto.FromJob(job));
    }

    /// <summary>Reads the recorded job tasks of a job, newest first.</summary>
    /// <param name="jobId">The stable identifier of the job.</param>
    /// <param name="limit">The maximum number of returned job tasks; the default is 10.</param>
    /// <returns>The recorded job tasks of the job, newest first.</returns>
    [HttpGet("{jobId}/tasks")]
    public async Task<ActionResult<IReadOnlyCollection<JobTaskDto>>> ReadTasks(string jobId, [FromQuery] int limit = 10)
    {
        var job = jobService.Find(jobId);
        if (job is null)
        {
            return NotFound();
        }

        var recordedTasks = (await jobTaskService.ReadTasksAsync(job))
            .OrderByDescending(task => task.SignalDate)
            .Take(limit < 1 ? 1 : limit)
            .ToArray();

        var jobTasks = new List<JobTaskDto>(recordedTasks.Length);
        foreach (var task in recordedTasks)
        {
            jobTasks.Add(JobTaskDto.FromJobTask(task, await journalService.ReadEntriesAsync(task.JobTaskId)));
        }

        return Ok(jobTasks);
    }

    /// <summary>Executes a registered job.</summary>
    /// <param name="jobId">The stable identifier of the job.</param>
    /// <param name="request">Optional argument values for target-method parameters.</param>
    /// <param name="wait">When <see langword="false"/>, the execution continues in the background and the response is returned immediately.</param>
    /// <param name="cancellationToken">The cancellation token of the request; it is ignored for fire-and-forget executions.</param>
    /// <returns>The completed execution, or an accepted execution that can be polled on the tasks endpoint.</returns>
    [HttpPost("{jobId}/execute")]
    public async Task<IActionResult> Execute(string jobId, [FromBody] ExecuteRequest? request, [FromQuery] bool wait = true, CancellationToken cancellationToken = default)
    {
        var job = jobService.Find(jobId);
        if (job is null)
        {
            return NotFound();
        }

        var arguments = JsonArgumentConverter.ToArguments(request?.Arguments);

        if (!wait)
        {
            // Fire-and-forget: the execution is decoupled from the HTTP request lifetime.
            var acceptedTask = await jobService.ExecuteAsync(job, CancellationToken.None, arguments);

            return Accepted(JobTaskDto.FromJobTask(acceptedTask, await journalService.ReadEntriesAsync(acceptedTask.JobTaskId)));
        }

        var jobTask = jobService.Execute(job, arguments);

        return jobTask.Status.Status == JobTaskStatusEnum.Failed
            ? StatusCode(StatusCodes.Status500InternalServerError, JobTaskDto.FromJobTask(jobTask, await journalService.ReadEntriesAsync(jobTask.JobTaskId)))
            : Ok(JobTaskDto.FromJobTask(jobTask, await journalService.ReadEntriesAsync(jobTask.JobTaskId)));
    }

    /// <summary>Enables a registered job; executions are admitted again.</summary>
    /// <param name="jobId">The stable identifier of the job.</param>
    /// <returns>The updated job.</returns>
    [HttpPost("{jobId}/enable")]
    public IActionResult Enable(string jobId)
    {
        return SetEnabled(jobId, true);
    }

    /// <summary>Disables a registered job; every execution is skipped until the job is enabled again.</summary>
    /// <param name="jobId">The stable identifier of the job.</param>
    /// <returns>The updated job.</returns>
    [HttpPost("{jobId}/disable")]
    public IActionResult Disable(string jobId)
    {
        return SetEnabled(jobId, false);
    }

    /// <summary>Sets the enabled state of a registered job.</summary>
    /// <param name="jobId">The stable identifier of the job.</param>
    /// <param name="enabled">Whether the job accepts executions.</param>
    /// <returns>The updated job, or not found when the job is not registered.</returns>
    private IActionResult SetEnabled(string jobId, bool enabled)
    {
        var job = jobService.SetEnabled(jobId, enabled);
        return job is null ? NotFound() : Ok(JobDto.FromJob(job));
    }

    /// <summary>Updates a registered job; only the supplied fields are changed.</summary>
    /// <param name="jobId">The stable identifier of the job.</param>
    /// <param name="request">The fields to update; <see langword="null"/> fields keep their current value.</param>
    /// <returns>The updated job.</returns>
    [HttpPatch("{jobId}")]
    public IActionResult Update(string jobId, [FromBody] UpdateJobRequest? request)
    {
        if (jobService.Find(jobId) is null)
        {
            return NotFound();
        }

        if (request is null || (request.Name is null && request.Enabled is null))
        {
            return BadRequest(new { error = "Specify at least one of 'name' or 'enabled'." });
        }

        if (request.Name is not null && string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest(new { error = "The name must not be empty." });
        }

        if (request.Name is not null && jobService.Rename(jobId, request.Name) is null)
        {
            return NotFound();
        }

        if (request.Enabled is not null && jobService.SetEnabled(jobId, request.Enabled.Value) is null)
        {
            return NotFound();
        }

        return Ok(JobDto.FromJob(jobService.Find(jobId)!));
    }
}
