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
    private readonly IJobTaskJournalService journalService;

    /// <summary>Creates the controller.</summary>
    /// <param name="jobTaskService">The job task service of the host application.</param>
    /// <param name="journalService">The journal service owning the journal of every job task.</param>
    public JournalController(IJobTaskService jobTaskService, IJobTaskJournalService journalService)
    {
        this.jobTaskService = jobTaskService ?? throw new ArgumentNullException(nameof(jobTaskService));
        this.journalService = journalService ?? throw new ArgumentNullException(nameof(journalService));
    }

    /// <summary>Reads all journal entries of a job task in recording order.</summary>
    /// <param name="jobTaskId">The unique identifier of the job task.</param>
    /// <returns>The journal entries of the job task.</returns>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyCollection<JobTaskJournalEntryDto>>> ReadAll(Guid jobTaskId)
    {
        var jobTask = jobTaskService.FindTask(jobTaskId);
        if (jobTask is null)
        {
            return NotFound();
        }

        var entries = (await journalService.ReadEntriesAsync(jobTaskId)).Select(JobTaskJournalEntryDto.FromEntry).ToArray();

        return Ok(entries);
    }
}
