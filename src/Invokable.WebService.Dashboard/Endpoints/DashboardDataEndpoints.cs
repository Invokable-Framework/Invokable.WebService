using Invokable.Conditions;
using Invokable.Pipeline;
using Invokable.Service;
using Invokable.WebService.Abstractions;
using Invokable.WebService.Abstractions.Authentication;
using Invokable.WebService.Dashboard.Events;
using Invokable.WebService.Dashboard.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace Invokable.WebService.Dashboard.Endpoints;

/// <summary>Maps the data endpoints of the dashboard below the fixed prefix "/api/dashboard".</summary>
/// <remarks>The endpoints resolve the Invokable job services from the request scope of the host application's container.</remarks>
internal static class DashboardDataEndpoints
{
    /// <summary>Maps the data endpoints of the dashboard.</summary>
    /// <param name="endpoints">The endpoint route builder of the web service pipeline.</param>
    /// <param name="authorizationPolicy">The authorization policy required by the endpoints, or <see langword="null"/> when the endpoints are open.</param>
    /// <remarks>The data endpoints live below the fixed prefix "/api/dashboard" so they never collide with the REST API of the host application.</remarks>
    public static void Map(IEndpointRouteBuilder endpoints, string? authorizationPolicy)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var jobs = endpoints.MapGet("/api/dashboard/jobs", async context =>
        {
            var jobService = context.RequestServices.GetRequiredService<IJobService>();
            var jobTaskService = context.RequestServices.GetRequiredService<IJobTaskService>();

            var jobs = new List<DashboardJobDto>();
            foreach (var job in jobService.ReadAll())
            {
                jobs.Add(DashboardJobDto.FromJob(job, await jobTaskService.ReadTasksAsync(job)));
            }

            await context.Response.WriteAsJsonAsync(jobs, WebServiceJsonOptions.SerializerOptions, context.RequestAborted);
        });

        var tasks = endpoints.MapGet("/api/dashboard/jobs/{jobId}/tasks", async context =>
        {
            var jobId = context.Request.RouteValues["jobId"] as string ?? string.Empty;
            var jobService = context.RequestServices.GetRequiredService<IJobService>();
            var jobTaskService = context.RequestServices.GetRequiredService<IJobTaskService>();
            var journalService = context.RequestServices.GetRequiredService<IJobTaskJournalService>();

            var job = jobService.Find(jobId);
            if (job is null)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            var limit = ParseLimit(context.Request.Query["limit"]);
            var recordedTasks = (await jobTaskService.ReadTasksAsync(job))
                .OrderByDescending(task => task.SignalDate)
                .Take(limit)
                .ToArray();

            var jobTasks = new List<DashboardJobTaskDto>(recordedTasks.Length);
            foreach (var task in recordedTasks)
            {
                jobTasks.Add(DashboardJobTaskDto.FromJobTask(task, await journalService.ReadEntriesAsync(task.JobTaskId)));
            }

            await context.Response.WriteAsJsonAsync(jobTasks, WebServiceJsonOptions.SerializerOptions, context.RequestAborted);
        });

        var execute = endpoints.MapPost("/api/dashboard/jobs/{jobId}/execute", async context =>
        {
            var jobId = context.Request.RouteValues["jobId"] as string ?? string.Empty;
            var jobService = context.RequestServices.GetRequiredService<IJobService>();
            var journalService = context.RequestServices.GetRequiredService<IJobTaskJournalService>();

            var job = jobService.Find(jobId);
            if (job is null)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            DashboardExecuteRequest? request = null;
            if (context.Request.ContentType is not null)
            {
                try
                {
                    request = await context.Request.ReadFromJsonAsync<DashboardExecuteRequest>(WebServiceJsonOptions.SerializerOptions, context.RequestAborted);
                }
                catch (System.Text.Json.JsonException)
                {
                    // An unreadable body provides no arguments.
                }
            }

            var arguments = JsonArgumentConverter.ToArguments(request?.Arguments);

            IJobTask jobTask;
            try
            {
                jobTask = await jobService.ExecuteAsync(job, CancellationToken.None, arguments);
            }
            catch (Invokable.Exceptions.JobArgumentMismatchException exception)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = exception.Message }, WebServiceJsonOptions.SerializerOptions, context.RequestAborted);
                return;
            }

            context.Response.StatusCode = StatusCodes.Status202Accepted;
            await context.Response.WriteAsJsonAsync(DashboardJobTaskDto.FromJobTask(jobTask, await journalService.ReadEntriesAsync(jobTask.JobTaskId)), WebServiceJsonOptions.SerializerOptions, context.RequestAborted);
        });

        var enable = endpoints.MapPost("/api/dashboard/jobs/{jobId}/enable", context => SetJobEnabledAsync(context, true));
        var disable = endpoints.MapPost("/api/dashboard/jobs/{jobId}/disable", context => SetJobEnabledAsync(context, false));

        var update = endpoints.MapPost("/api/dashboard/jobs/{jobId}/update", async context =>
        {
            var jobId = context.Request.RouteValues["jobId"] as string ?? string.Empty;
            var jobService = context.RequestServices.GetRequiredService<IJobService>();
            var jobTaskService = context.RequestServices.GetRequiredService<IJobTaskService>();

            var job = jobService.Find(jobId);
            if (job is null)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            DashboardJobUpdateRequest? request = null;
            if (context.Request.ContentType is not null)
            {
                try
                {
                    request = await context.Request.ReadFromJsonAsync<DashboardJobUpdateRequest>(WebServiceJsonOptions.SerializerOptions, context.RequestAborted);
                }
                catch (System.Text.Json.JsonException)
                {
                    // An unreadable body provides no changes.
                }
            }

            if (request is null || (request.Name is null && request.Enabled is null))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = "Specify at least one of 'name' or 'enabled'." }, WebServiceJsonOptions.SerializerOptions, context.RequestAborted);
                return;
            }

            if (request.Name is not null && string.IsNullOrWhiteSpace(request.Name))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = "The name must not be empty." }, WebServiceJsonOptions.SerializerOptions, context.RequestAborted);
                return;
            }

            if (request.Name is not null && jobService.Rename(jobId, request.Name) is null)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            if (request.Enabled is not null && jobService.SetEnabled(jobId, request.Enabled.Value) is null)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            var updated = jobService.Find(jobId);
            if (updated is null)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            await context.Response.WriteAsJsonAsync(DashboardJobDto.FromJob(updated, await jobTaskService.ReadTasksAsync(updated)), WebServiceJsonOptions.SerializerOptions, context.RequestAborted);
        });

        var cancel = endpoints.MapPost("/api/dashboard/tasks/{jobTaskId:guid}/cancel", async context =>
        {
            var jobTaskService = context.RequestServices.GetRequiredService<IJobTaskService>();
            var journalService = context.RequestServices.GetRequiredService<IJobTaskJournalService>();
            var jobTaskId = Guid.TryParse(context.Request.RouteValues["jobTaskId"] as string, out var parsed) ? parsed : Guid.Empty;

            var jobTask = jobTaskService.FindTask(jobTaskId);
            if (jobTask is null)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            if (!jobTaskService.Cancel(jobTask))
            {
                context.Response.StatusCode = StatusCodes.Status409Conflict;
                await context.Response.WriteAsJsonAsync(DashboardJobTaskDto.FromJobTask(jobTask, await journalService.ReadEntriesAsync(jobTaskId)), WebServiceJsonOptions.SerializerOptions, context.RequestAborted);
                return;
            }

            context.Response.StatusCode = StatusCodes.Status202Accepted;
            await context.Response.WriteAsJsonAsync(DashboardJobTaskDto.FromJobTask(jobTask, await journalService.ReadEntriesAsync(jobTaskId)), WebServiceJsonOptions.SerializerOptions, context.RequestAborted);
        });

        var pipeline = endpoints.MapGet("/api/dashboard/pipeline", async context =>
        {
            var pipelineCatalog = context.RequestServices.GetRequiredService<IExecutionPipelineCatalog>();
            var conditionCatalog = context.RequestServices.GetRequiredService<IExecutionConditionCatalog>();

            var payload = new
            {
                middleware = pipelineCatalog.MiddlewareTypes.Select(type => new { type = type.FullName ?? type.Name }).ToArray(),
                conditionGroups = conditionCatalog.ConditionGroups.Select(group => new
                {
                    type = group.GetType().FullName ?? group.GetType().Name,
                    conditionTypes = group is IExecutionConditionGroup<IExecutionCondition> typedGroup
                        ? typedGroup.ExecutionConditions.Select(condition => condition.GetType().FullName ?? condition.GetType().Name).ToArray()
                        : Array.Empty<string>()
                }).ToArray()
            };

            await context.Response.WriteAsJsonAsync(payload, WebServiceJsonOptions.SerializerOptions, context.RequestAborted);
        });

        if (authorizationPolicy is not null)
        {
            jobs.RequireAuthorization(authorizationPolicy);
            tasks.RequireAuthorization(authorizationPolicy);
            execute.RequireAuthorization(authorizationPolicy);
            enable.RequireAuthorization(authorizationPolicy);
            disable.RequireAuthorization(authorizationPolicy);            enable.RequireAuthorization(authorizationPolicy);
            disable.RequireAuthorization(authorizationPolicy);
            update.RequireAuthorization(authorizationPolicy);
            cancel.RequireAuthorization(authorizationPolicy);
            pipeline.RequireAuthorization(authorizationPolicy);
        }

        var events = endpoints.MapGet("/api/dashboard/events", async context =>
        {
            var eventService = context.RequestServices.GetRequiredService<DashboardEventService>();
            var subscriber = Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true });
            using var subscription = eventService.Subscribe(subscriber);

            context.Response.Headers.ContentType = "text/event-stream";
            context.Response.Headers.CacheControl = "no-cache";
            await context.Response.Body.FlushAsync(context.RequestAborted);

            try
            {
                while (true)
                {
                    bool hasFrame;
                    using (var keepAliveTimeout = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted))
                    {
                        keepAliveTimeout.CancelAfter(TimeSpan.FromSeconds(15));
                        try
                        {
                            hasFrame = await subscriber.Reader.WaitToReadAsync(keepAliveTimeout.Token);
                        }
                        catch (OperationCanceledException) when (!context.RequestAborted.IsCancellationRequested)
                        {
                            // Keep-alive: no event arrived within the interval; a comment keeps intermediaries from closing the stream.
                            await context.Response.WriteAsync(": keep-alive\n\n", context.RequestAborted);
                            await context.Response.Body.FlushAsync(context.RequestAborted);
                            continue;
                        }
                    }

                    if (!hasFrame)
                    {
                        break;
                    }

                    while (subscriber.Reader.TryRead(out var frame))
                    {
                        await context.Response.WriteAsync(frame, context.RequestAborted);
                    }

                    await context.Response.Body.FlushAsync(context.RequestAborted);
                }
            }
            catch (OperationCanceledException)
            {
                // The client disconnected; the subscription cleanup runs when the request delegate returns.
            }
        });

        if (authorizationPolicy is not null)
        {
            events.RequireAuthorization(authorizationPolicy);
        }
    }

    private static int ParseLimit(string? limit)
    {
        return int.TryParse(limit, out var parsed) && parsed > 0 ? parsed : 10;
    }

    /// <summary>Sets the enabled state of a job and responds with the updated job.</summary>
    private static async Task SetJobEnabledAsync(HttpContext context, bool enabled)
    {
        var jobId = context.Request.RouteValues["jobId"] as string ?? string.Empty;
        var jobService = context.RequestServices.GetRequiredService<IJobService>();
        var jobTaskService = context.RequestServices.GetRequiredService<IJobTaskService>();

        var job = jobService.SetEnabled(jobId, enabled);
        if (job is null)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        await context.Response.WriteAsJsonAsync(DashboardJobDto.FromJob(job, await jobTaskService.ReadTasksAsync(job)), WebServiceJsonOptions.SerializerOptions, context.RequestAborted);
    }
}
