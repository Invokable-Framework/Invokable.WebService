using Invokable.Pipeline;
using Invokable.WebService.RestAPI.Models;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Linq;

namespace Invokable.WebService.RestAPI.Controllers;

/// <summary>Reads the registered execution pipeline.</summary>
[ApiController]
[Route("api/pipeline")]
public sealed class PipelineController : ControllerBase
{
    private readonly IExecutionPipelineCatalog pipelineCatalog;

    /// <summary>Creates the controller.</summary>
    /// <param name="pipelineCatalog">The execution pipeline catalog of the host application.</param>
    public PipelineController(IExecutionPipelineCatalog pipelineCatalog)
    {
        this.pipelineCatalog = pipelineCatalog ?? throw new ArgumentNullException(nameof(pipelineCatalog));
    }

    /// <summary>Reads the registered middleware types in pipeline order.</summary>
    /// <returns>The middleware types in the order in which the pipeline invokes them.</returns>
    [HttpGet("middleware")]
    public ActionResult<IReadOnlyCollection<ExecutionMiddlewareDto>> ReadMiddleware()
    {
        var middleware = pipelineCatalog.MiddlewareTypes.Select(ExecutionMiddlewareDto.FromType).ToArray();

        return Ok(middleware);
    }
}
