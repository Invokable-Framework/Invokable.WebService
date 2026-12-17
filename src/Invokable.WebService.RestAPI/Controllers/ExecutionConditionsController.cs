using Invokable.Conditions;
using Invokable.WebService.RestAPI.Models;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Linq;

namespace Invokable.WebService.RestAPI.Controllers;

/// <summary>Reads the registered execution conditions and condition groups.</summary>
[ApiController]
[Route("api/execution-conditions")]
public sealed class ExecutionConditionsController : ControllerBase
{
    private readonly IExecutionConditionCatalog conditionCatalog;

    /// <summary>Creates the controller.</summary>
    /// <param name="conditionCatalog">The execution condition catalog of the host application.</param>
    public ExecutionConditionsController(IExecutionConditionCatalog conditionCatalog)
    {
        this.conditionCatalog = conditionCatalog ?? throw new ArgumentNullException(nameof(conditionCatalog));
    }

    /// <summary>Reads the registered condition groups with their conditions.</summary>
    /// <returns>The condition groups evaluated by the condition service.</returns>
    [HttpGet("groups")]
    public ActionResult<IReadOnlyCollection<ExecutionConditionGroupDto>> ReadGroups()
    {
        var groups = conditionCatalog.ConditionGroups.Select(ExecutionConditionGroupDto.FromGroup).ToArray();

        return Ok(groups);
    }
}
