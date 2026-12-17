using Invokable;
using Invokable.Service;
using Invokable.WebService.RestAPI.Models;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Linq;

namespace Invokable.WebService.RestAPI.Controllers;

/// <summary>Reads the journal of recorded job tasks.</summary>
[ApiController]
[Route("api/tasks/{jobTaskId:guid}/journal")]
public sealed class JournalController : ControllerBase
{
    private readonly IJobTaskService jobTaskService;

    /// <summary>Creates the controller.</summary>
    /// <param name="jobTaskService">The job task service of the host application.</param>
    public JournalController(IJobTaskService jobTaskService)
    {
        this.jobTaskService = jobTaskService ?? throw new ArgumentNullException(nameof(jobTaskService));
    }

    /// <summary>Reads all journal entries of a job task in recording order.</summary>
    /// <param name="jobTaskId">The unique identifier of the job task.</param>
    /// <returns>The journal entries of the job task.</returns>
    [HttpGet]
    public ActionResult<IReadOnlyCollection<JobTaskJournalEntryDto>> ReadAll(Guid jobTaskId)
    {
        var jobTask = jobTaskService.FindTask(jobTaskId);
        if (jobTask is null)
        {
            return NotFound();
        }

        var entries = jobTask.Journal.Select(JobTaskJournalEntryDto.FromEntry).ToArray();

        return Ok(entries);
    }
}
