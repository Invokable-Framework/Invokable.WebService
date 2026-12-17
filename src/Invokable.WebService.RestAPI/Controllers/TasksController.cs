using Invokable;
using Invokable.Service;
using Invokable.WebService.RestAPI.Models;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Invokable.WebService.RestAPI.Controllers;

/// <summary>Reads and cancels recorded job tasks.</summary>
[ApiController]
[Route("api/tasks")]
public sealed class TasksController : ControllerBase
{
    private readonly IJobTaskService jobTaskService;

    /// <summary>Creates the controller.</summary>
    /// <param name="jobTaskService">The job task service of the host application.</param>
    public TasksController(IJobTaskService jobTaskService)
    {
        this.jobTaskService = jobTaskService ?? throw new ArgumentNullException(nameof(jobTaskService));
    }

    /// <summary>Reads a recorded job task by its identifier.</summary>
    /// <param name="jobTaskId">The unique identifier of the job task.</param>
    /// <returns>The recorded job task.</returns>
    [HttpGet("{jobTaskId:guid}")]
    public ActionResult<JobTaskDto> Read(Guid jobTaskId)
    {
        var jobTask = jobTaskService.FindTask(jobTaskId);
        if (jobTask is null)
        {
            return NotFound();
        }

        return Ok(JobTaskDto.FromJobTask(jobTask));
    }

    /// <summary>Cancels a pending or running job task and waits until it finished.</summary>
    /// <param name="jobTaskId">The unique identifier of the job task.</param>
    /// <param name="cancellationToken">A token that can cancel the wait for completion.</param>
    /// <returns>The finished job task.</returns>
    [HttpPost("{jobTaskId:guid}/cancel")]
    public async Task<ActionResult<JobTaskDto>> Cancel(Guid jobTaskId, CancellationToken cancellationToken)
    {
        var jobTask = jobTaskService.FindTask(jobTaskId);
        if (jobTask is null)
        {
            return NotFound();
        }

        if (!jobTaskService.Cancel(jobTask))
        {
            return Conflict(JobTaskDto.FromJobTask(jobTask));
        }

        var cancelledTask = await jobTaskService.CancelWait(jobTask, cancellationToken);

        return Ok(JobTaskDto.FromJobTask(cancelledTask));
    }
}
