using Invokable.Service;
using Invokable.WebService;
using Invokable.WebService.Authentication;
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

            var jobs = jobService
                .ReadAll()
                .Select(job => DashboardJobDto.FromJob(job, jobTaskService.ReadTasks(job)))
                .ToArray();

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
            var jobTasks = jobTaskService
                .ReadTasks(job)
                .OrderByDescending(task => task.SignalDate)
                .Take(limit)
                .Select(task => DashboardJobTaskDto.FromJobTask(task, journalService.ReadEntries(task.JobTaskId)))
                .ToArray();

            await context.Response.WriteAsJsonAsync(jobTasks, WebServiceJsonOptions.SerializerOptions, context.RequestAborted);
        });

        if (authorizationPolicy is not null)
        {
            jobs.RequireAuthorization(authorizationPolicy);
            tasks.RequireAuthorization(authorizationPolicy);
        }

        var events = endpoints.MapGet("/api/dashboard/events", async context =>
        {
            var eventService = context.RequestServices.GetRequiredService<DashboardEventService>();
            var subscriber = Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true });
            using var subscription = eventService.Subscribe(subscriber);

            context.Response.Headers.ContentType = "text/event-stream";
            context.Response.Headers.CacheControl = "no-cache";
            await context.Response.Body.FlushAsync(context.RequestAborted);

            using var keepAlive = new PeriodicTimer(TimeSpan.FromSeconds(15));
            try
            {
                while (true)
                {
                    var readTask = subscriber.Reader.WaitToReadAsync(context.RequestAborted).AsTask();
                    var keepAliveTask = keepAlive.WaitForNextTickAsync(context.RequestAborted).AsTask();
                    var completed = await Task.WhenAny(readTask, keepAliveTask);

                    if (completed == readTask)
                    {
                        if (!await readTask)
                        {
                            break;
                        }

                        while (subscriber.Reader.TryRead(out var frame))
                        {
                            await context.Response.WriteAsync(frame, context.RequestAborted);
                        }
                    }
                    else
                    {
                        await context.Response.WriteAsync(": keep-alive\n\n", context.RequestAborted);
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
}
